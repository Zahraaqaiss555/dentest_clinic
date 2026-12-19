using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using DentistClinic.Application.DTOs;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;
using DentistClinic.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace DentistClinic.Infrastructure.Licensing;

/// <summary>
/// محرك التحقق الصامت من التراخيص (RSA-2048)، حماية الفترة التجريبية (30 يوماً)، ومنع التلاعب بالتاريخ.
/// </summary>
public sealed class ClinicLicenseService : ILicenseService
{
    private const int TrialDurationDays = 30;
    private const string RegistryPath = @"Software\DentistClinicERP";
    private const string RegKeyLicense = "LicenseToken";
    private const string RegKeyLastRun = "LastRunUtcTicks";
    private const string RegKeyTrialStart = "TrialStartUtcTicks";

    // ضعي هنا محتوى ClinicApp_PublicKey.xml المُولد من أداة KeyGen
    private readonly string _publicKeyXml;
    private readonly IHwidProvider _hwidProvider;
    private readonly ClinicDbContext? _dbContext;

    public ClinicLicenseService(
        IHwidProvider hwidProvider,
        ClinicDbContext? dbContext = null,
        string? publicKeyXmlOverride = null)
    {
        _hwidProvider = hwidProvider;
        _dbContext = dbContext;
        _publicKeyXml = string.IsNullOrWhiteSpace(publicKeyXmlOverride)
            ? "<RSAKeyValue><Modulus>REPLACE_WITH_KEYGEN_PUBLIC_KEY_MODULUS</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>"
            : publicKeyXmlOverride;
    }

    public async Task<LicenseValidationResult> ValidateStartupLicenseAsync(CancellationToken ct = default)
    {
        string currentHwid = _hwidProvider.GetMachineHwid();
        DateTime utcNow = await GetAuthoritativeUtcTimeAsync();

        // 1. فحص التلاعب بالساعة من Registry وقاعدة البيانات
        if (IsClockRollbackDetected(utcNow))
        {
            return new LicenseValidationResult
            {
                Status = LicenseValidationStatus.TamperedClockDetected,
                HardwareId = currentHwid,
                Message = "تم اكتشاف تلاعب في تاريخ أو ساعة النظام. يرجى ضبط التاريخ الصحيح أو تفعيل النسخة الدائمة."
            };
        }

        // 2. محاولة قراءة كود الترخيص المخزن
        string? storedToken = ReadRegistryString(RegKeyLicense);
        if (string.IsNullOrWhiteSpace(storedToken) && _dbContext != null)
        {
            var dbLicense = await _dbContext.SystemLicenses.AsNoTracking().FirstOrDefaultAsync(ct);
            storedToken = dbLicense?.EncryptedLicenseKey;
        }

        if (!string.IsNullOrWhiteSpace(storedToken))
        {
            var check = VerifyLicenseToken(storedToken, currentHwid, utcNow);
            if (check.Status == LicenseValidationStatus.ValidActive)
            {
                // فحص عدد المقاعد في الشبكة المحلية
                if (_dbContext != null && check.MaxAllowedSeats < 999)
                {
                    int activeSeats = await _dbContext.ConnectedWorkstations.CountAsync(w => w.IsActive, ct);
                    if (activeSeats > check.MaxAllowedSeats)
                    {
                        return new LicenseValidationResult
                        {
                            Status = LicenseValidationStatus.SeatLimitExceeded,
                            HardwareId = currentHwid,
                            MaxAllowedSeats = check.MaxAllowedSeats,
                            Message = $"تجاوزت العيادة عدد الأجهزة المرخصة ({check.MaxAllowedSeats}). يرجى ترقية الترخيص."
                        };
                    }
                }

                PersistLastRunTimestamp(utcNow);
                return check;
            }
        }

        // 3. التحقق من الفترة التجريبية (30 يوماً)
        DateTime trialStart = await GetOrInitializeTrialStartAsync(currentHwid, utcNow, ct);
        double elapsedDays = (utcNow - trialStart).TotalDays;
        int remaining = Math.Max(0, TrialDurationDays - (int)Math.Floor(elapsedDays));

        PersistLastRunTimestamp(utcNow);

        if (elapsedDays >= TrialDurationDays)
        {
            return new LicenseValidationResult
            {
                Status = LicenseValidationStatus.TrialExpired,
                RemainingTrialDays = 0,
                HardwareId = currentHwid,
                Message = "انتهت الفترة التجريبية (30 يوماً). تحول النظام لوضع القراءة فقط للحفاظ على بيانات المرضى حتى إدخال كود التفعيل."
            };
        }

        return new LicenseValidationResult
        {
            Status = LicenseValidationStatus.ValidTrial,
            RemainingTrialDays = remaining,
            HardwareId = currentHwid,
            Message = $"نسخة تجريبية نشطة — متبقي {remaining} يوماً."
        };
    }

    public LicenseValidationResult VerifyLicenseToken(string licenseKeyString, string currentHwid)
        => VerifyLicenseToken(licenseKeyString, currentHwid, DateTime.UtcNow);

    public LicenseValidationResult VerifyLicenseToken(string licenseKeyString, string currentHwid, DateTime utcNow)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(licenseKeyString) || !licenseKeyString.Contains('.'))
            {
                return new LicenseValidationResult
                {
                    Status = LicenseValidationStatus.InvalidFormat,
                    HardwareId = currentHwid,
                    Message = "صيغة مفتاح التفعيل غير صالحة."
                };
            }

            string[] parts = licenseKeyString.Trim().Split('.');
            if (parts.Length != 2)
            {
                return new LicenseValidationResult
                {
                    Status = LicenseValidationStatus.InvalidFormat,
                    HardwareId = currentHwid,
                    Message = "صيغة مفتاح التفعيل غير مكتملة."
                };
            }

            byte[] dataBytes = Convert.FromBase64String(parts[0]);
            byte[] signatureBytes = Convert.FromBase64String(parts[1]);

            using var rsa = RSA.Create(2048);
            rsa.FromXmlString(_publicKeyXml);

            bool verified = rsa.VerifyData(dataBytes, signatureBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            if (!verified)
            {
                return new LicenseValidationResult
                {
                    Status = LicenseValidationStatus.SignatureTampered,
                    HardwareId = currentHwid,
                    Message = "التوقيع الرقمي للمفتاح غير صحيح أو مزوّر."
                };
            }

            string payload = Encoding.UTF8.GetString(dataBytes);
            var map = payload.Split('|')
                .Select(seg => seg.Split('=', 2))
                .Where(kv => kv.Length == 2)
                .ToDictionary(kv => kv[0], kv => kv[1], StringComparer.OrdinalIgnoreCase);

            if (!map.TryGetValue("HWID", out string? tokenHwid) ||
                !string.Equals(tokenHwid.Trim(), currentHwid.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return new LicenseValidationResult
                {
                    Status = LicenseValidationStatus.HwidMismatch,
                    HardwareId = currentHwid,
                    Message = "هذا المفتاح مخصص لجهاز آخر ولا يطابق بصمة هذا الحاسوب."
                };
            }

            int maxSeats = map.TryGetValue("SEATS", out string? seatsStr) && int.TryParse(seatsStr, out int s) ? s : 1;

            if (map.TryGetValue("EXP", out string? expStr) &&
                !string.Equals(expStr, "LIFETIME", StringComparison.OrdinalIgnoreCase))
            {
                DateTime expiryDate = DateTime.ParseExact(expStr, "yyyy-MM-dd", null);
                if (utcNow.Date > expiryDate.Date)
                {
                    return new LicenseValidationResult
                    {
                        Status = LicenseValidationStatus.Expired,
                        HardwareId = currentHwid,
                        MaxAllowedSeats = maxSeats,
                        Message = $"انتهت صلاحية الترخيص بتاريخ {expiryDate:yyyy/MM/dd}."
                    };
                }
            }

            return new LicenseValidationResult
            {
                Status = LicenseValidationStatus.ValidActive,
                HardwareId = currentHwid,
                MaxAllowedSeats = maxSeats,
                Message = $"ترخيص نشط ومفعّل ({maxSeats} مقعد/أجهزة)."
            };
        }
        catch
        {
            return new LicenseValidationResult
            {
                Status = LicenseValidationStatus.InvalidFormat,
                HardwareId = currentHwid,
                Message = "تعذر فك تشفير كود التفعيل."
            };
        }
    }

    public async Task<LicenseValidationResult> ActivateLicenseAsync(string licenseKey, CancellationToken ct = default)
    {
        string currentHwid = _hwidProvider.GetMachineHwid();
        var check = VerifyLicenseToken(licenseKey, currentHwid);
        if (check.Status != LicenseValidationStatus.ValidActive)
            return check;

        WriteRegistryString(RegKeyLicense, licenseKey.Trim());

        if (_dbContext != null)
        {
            var lic = await _dbContext.SystemLicenses.FirstOrDefaultAsync(ct);
            if (lic == null)
            {
                lic = new SystemLicense { Id = 1, HardwareId = currentHwid };
                await _dbContext.SystemLicenses.AddAsync(lic, ct);
            }
            lic.HardwareId = currentHwid;
            lic.EncryptedLicenseKey = licenseKey.Trim();
            lic.MaxAllowedSeats = check.MaxAllowedSeats;
            lic.LicenseType = "Activated";
            lic.IsActivated = true;
            lic.IsTampered = false;
            lic.LastRunTimestamp = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(ct);
        }

        return check;
    }

    public bool IsClockRollbackDetected(DateTime currentUtc)
    {
        string? regTicks = ReadRegistryString(RegKeyLastRun);
        if (long.TryParse(regTicks, out long ticks))
        {
            var lastRun = new DateTime(ticks, DateTimeKind.Utc);
            // السماح بهامش 5 دقائق لاختلافات التوقيت الطفيفة
            if (currentUtc < lastRun.AddMinutes(-5))
                return true;
        }
        return false;
    }

    private async Task<DateTime> GetOrInitializeTrialStartAsync(string hwid, DateTime utcNow, CancellationToken ct)
    {
        string? regTicks = ReadRegistryString(RegKeyTrialStart);
        if (long.TryParse(regTicks, out long ticks))
            return new DateTime(ticks, DateTimeKind.Utc);

        DateTime start = utcNow;
        if (_dbContext != null)
        {
            var lic = await _dbContext.SystemLicenses.FirstOrDefaultAsync(ct);
            if (lic != null)
            {
                start = DateTime.SpecifyKind(lic.TrialStartDate, DateTimeKind.Utc);
            }
            else
            {
                await _dbContext.SystemLicenses.AddAsync(new SystemLicense
                {
                    Id = 1,
                    HardwareId = hwid,
                    LicenseType = "Trial_30_Days",
                    TrialStartDate = start,
                    TrialExpirationDate = start.AddDays(TrialDurationDays),
                    LastRunTimestamp = start
                }, ct);
                await _dbContext.SaveChangesAsync(ct);
            }
        }

        WriteRegistryString(RegKeyTrialStart, start.Ticks.ToString());
        return start;
    }

    private void PersistLastRunTimestamp(DateTime utcNow)
    {
        WriteRegistryString(RegKeyLastRun, utcNow.Ticks.ToString());
    }

    private static async Task<DateTime> GetAuthoritativeUtcTimeAsync()
    {
        try
        {
            const string ntpServer = "pool.ntp.org";
            byte[] ntpData = new byte[48];
            ntpData[0] = 0x1B;

            var addresses = await Dns.GetHostAddressesAsync(ntpServer);
            if (addresses.Length > 0)
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.ReceiveTimeout = 1200;
                socket.SendTimeout = 1200;
                await socket.ConnectAsync(new IPEndPoint(addresses[0], 123));
                await socket.SendAsync(ntpData, SocketFlags.None);
                await socket.ReceiveAsync(ntpData, SocketFlags.None);

                ulong intPart = BitConverter.ToUInt32(ntpData, 40);
                ulong fractPart = BitConverter.ToUInt32(ntpData, 44);
                intPart = SwapEndianness(intPart);
                fractPart = SwapEndianness(fractPart);
                ulong milliseconds = (intPart * 1000) + ((fractPart * 1000) / 0x100000000L);
                return new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds((long)milliseconds);
            }
        }
        catch
        {
            // في البيئة المغلقة بدون إنترنت نعود تلقائياً لوقت النظام المحلي المحمي بالـ Monotonic Guard
        }
        return DateTime.UtcNow;
    }

    private static uint SwapEndianness(ulong x) =>
        (uint)(((x & 0x000000ff) << 24) + ((x & 0x0000ff00) << 8) + ((x & 0x00ff0000) >> 8) + ((x & 0xff000000) >> 24));

    private static string? ReadRegistryString(string valueName)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
        return key?.GetValue(valueName)?.ToString();
    }

    private static void WriteRegistryString(string valueName, string value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RegistryPath);
        key.SetValue(valueName, value, RegistryValueKind.String);
    }
}

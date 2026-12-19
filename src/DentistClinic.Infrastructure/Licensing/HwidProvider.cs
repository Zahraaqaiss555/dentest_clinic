using System.Management;
using System.Security.Cryptography;
using System.Text;
using DentistClinic.Application.Interfaces;

namespace DentistClinic.Infrastructure.Licensing;

/// <summary>
/// استخراج بصمة عتاد ثابتة لا تتغير بعد فرمتة الويندوز اعتماداً على المعالج واللوحة الأم و BIOS UUID.
/// </summary>
public sealed class HwidProvider : IHwidProvider
{
    private string? _cachedHwid;

    public string GetMachineHwid()
    {
        if (!string.IsNullOrEmpty(_cachedHwid))
            return _cachedHwid;

        string cpuId = ReadWmiProperty("Win32_Processor", "ProcessorId");
        string boardSerial = ReadWmiProperty("Win32_BaseBoard", "SerialNumber");
        string biosUuid = ReadWmiProperty("Win32_ComputerSystemProduct", "UUID");

        string raw = $"{cpuId}|{boardSerial}|{biosUuid}";
        if (string.IsNullOrWhiteSpace(raw.Replace("|", "")))
        {
            raw = $"{Environment.MachineName}|{Environment.ProcessorCount}|FALLBACK";
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        string hex = Convert.ToHexString(hash)[..16];

        // تنسيق مقروء من 16 خانة مقسم بشرطات مثل: 8F3B-92A1-CE45-8120
        _cachedHwid = $"{hex[..4]}-{hex[4..8]}-{hex[8..12]}-{hex[12..16]}";
        return _cachedHwid;
    }

    private static string ReadWmiProperty(string wmiClass, string propertyName)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher($"SELECT {propertyName} FROM {wmiClass}");
            foreach (ManagementObject obj in searcher.Get())
            {
                var value = obj[propertyName]?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }
        }
        catch
        {
            // تجاهل أخطاء WMI في البيئات المقيدة والاعتماد على الخصائص المتبقية
        }
        return string.Empty;
    }
}

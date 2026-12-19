using System.Security.Cryptography;
using System.Text;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Enums;
using DentistClinic.Infrastructure.Licensing;
using Xunit;

namespace DentistClinic.Tests;

public sealed class LicensingAndSecurityTests
{
    private sealed class StubHwidProvider(string hwid) : IHwidProvider
    {
        public string GetMachineHwid() => hwid;
    }

    private static string SignTestLicense(
        string hwid,
        string clinicName,
        int seats,
        DateTime? expiry,
        string privateKeyXml)
    {
        string exp = expiry.HasValue ? expiry.Value.ToString("yyyy-MM-dd") : "LIFETIME";
        string payload = $"HWID={hwid}|CLINIC={clinicName}|DOCTOR=DrTest|TYPE=Lifetime|SEATS={seats}|EXP={exp}";

        using var rsa = RSA.Create(2048);
        rsa.FromXmlString(privateKeyXml);
        byte[] data = Encoding.UTF8.GetBytes(payload);
        byte[] sig = rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{Convert.ToBase64String(data)}.{Convert.ToBase64String(sig)}";
    }

    [Fact]
    public void VerifyLicenseToken_ValidLifetimeMultiSeatToken_ReturnsValidActive()
    {
        using var rsa = RSA.Create(2048);
        string pubXml = rsa.ToXmlString(false);
        string privXml = rsa.ToXmlString(true);

        const string hwid = "8F3B-92A1-CE45-8120";
        string token = SignTestLicense(hwid, "عيادتي", 5, null, privXml);

        var service = new ClinicLicenseService(new StubHwidProvider(hwid), publicKeyXmlOverride: pubXml);
        var result = service.VerifyLicenseToken(token, hwid, DateTime.UtcNow);

        Assert.Equal(LicenseValidationStatus.ValidActive, result.Status);
        Assert.Equal(5, result.MaxAllowedSeats);
        Assert.False(result.IsReadOnlyMode);
    }

    [Fact]
    public void VerifyLicenseToken_DifferentHwid_ReturnsHwidMismatch()
    {
        using var rsa = RSA.Create(2048);
        string pubXml = rsa.ToXmlString(false);
        string privXml = rsa.ToXmlString(true);

        string token = SignTestLicense("1111-2222-3333-4444", "عيادتي", 1, null, privXml);

        var service = new ClinicLicenseService(new StubHwidProvider("9999-8888-7777-6666"), publicKeyXmlOverride: pubXml);
        var result = service.VerifyLicenseToken(token, "9999-8888-7777-6666", DateTime.UtcNow);

        Assert.Equal(LicenseValidationStatus.HwidMismatch, result.Status);
    }

    [Fact]
    public void VerifyLicenseToken_TamperedPayload_ReturnsSignatureTampered()
    {
        using var rsa = RSA.Create(2048);
        string pubXml = rsa.ToXmlString(false);
        string privXml = rsa.ToXmlString(true);

        const string hwid = "8F3B-92A1-CE45-8120";
        string token = SignTestLicense(hwid, "عيادتي", 1, null, privXml);
        string[] parts = token.Split('.');
        string tamperedData = Convert.ToBase64String(Encoding.UTF8.GetBytes($"HWID={hwid}|CLINIC=Hacked|SEATS=999|EXP=LIFETIME"));
        string tamperedToken = $"{tamperedData}.{parts[1]}";

        var service = new ClinicLicenseService(new StubHwidProvider(hwid), publicKeyXmlOverride: pubXml);
        var result = service.VerifyLicenseToken(tamperedToken, hwid, DateTime.UtcNow);

        Assert.Equal(LicenseValidationStatus.SignatureTampered, result.Status);
    }

    [Fact]
    public void VerifyLicenseToken_ExpiredDate_ReturnsExpiredAndReadOnly()
    {
        using var rsa = RSA.Create(2048);
        string pubXml = rsa.ToXmlString(false);
        string privXml = rsa.ToXmlString(true);

        const string hwid = "8F3B-92A1-CE45-8120";
        string token = SignTestLicense(hwid, "عيادتي", 2, new DateTime(2026, 1, 1), privXml);

        var service = new ClinicLicenseService(new StubHwidProvider(hwid), publicKeyXmlOverride: pubXml);
        var result = service.VerifyLicenseToken(token, hwid, new DateTime(2026, 12, 7));

        Assert.Equal(LicenseValidationStatus.Expired, result.Status);
        Assert.True(result.IsReadOnlyMode);
    }
}

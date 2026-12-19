using System.Security.Cryptography;
using System.Text;

namespace DentistClinic.KeyGen.Services;

/// <summary>
/// محرك التشفير غير المتماثل RSA-2048 لتوليد زوج المفاتيح وتوقيع تراخيص العيادات.
/// </summary>
public static class RsaKeyPairService
{
    public static (string PublicKeyXml, string PrivateKeyXml) GenerateNewKeyPair()
    {
        using var rsa = RSA.Create(2048);
        return (rsa.ToXmlString(false), rsa.ToXmlString(true));
    }

    public static string SignLicenseToken(
        string hwid,
        string clinicName,
        string doctorName,
        string licenseType,
        int maxAllowedSeats,
        DateTime? expirationDate,
        string privateKeyXml)
    {
        if (string.IsNullOrWhiteSpace(hwid))
            throw new ArgumentException("بصمة الجهاز HWID مطلوبة.", nameof(hwid));
        if (string.IsNullOrWhiteSpace(privateKeyXml))
            throw new ArgumentException("المفتاح الخاص Private Key غير موجود.", nameof(privateKeyXml));

        string normalizedHwid = hwid.Trim().ToUpperInvariant();
        string safeClinic = SanitizeField(clinicName);
        string safeDoctor = SanitizeField(doctorName);
        string expiryStr = expirationDate.HasValue
            ? expirationDate.Value.ToString("yyyy-MM-dd")
            : "LIFETIME";

        string payload = $"HWID={normalizedHwid}|CLINIC={safeClinic}|DOCTOR={safeDoctor}|TYPE={licenseType}|SEATS={maxAllowedSeats}|EXP={expiryStr}";

        using var rsa = RSA.Create(2048);
        rsa.FromXmlString(privateKeyXml);

        byte[] dataBytes = Encoding.UTF8.GetBytes(payload);
        byte[] signatureBytes = rsa.SignData(dataBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        return $"{Convert.ToBase64String(dataBytes)}.{Convert.ToBase64String(signatureBytes)}";
    }

    private static string SanitizeField(string value)
    {
        return (value ?? string.Empty).Replace("|", " ").Replace("=", " ").Trim();
    }
}

using System.Text;

namespace DentistClinic.Application.Services;

/// <summary>
/// توحيد صيغ أرقام الهواتف والأسماء العربية أثناء ترحيل البيانات من الأنظمة القديمة لمنع تكرار الملفات.
/// </summary>
public static class PhoneNumberNormalizer
{
    public static string NormalizeIraqPhone(string? rawPhone)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
            return string.Empty;

        var digitsBuilder = new StringBuilder(rawPhone.Length);
        foreach (char c in rawPhone)
        {
            if (char.IsDigit(c))
            {
                // تحويل الأرقام العربية/الهندية إلى أرقام إنجليزية قياسية
                if (c >= '\u0660' && c <= '\u0669')
                    digitsBuilder.Append((char)('0' + (c - '\u0660')));
                else
                    digitsBuilder.Append(c);
            }
        }

        string digits = digitsBuilder.ToString();

        if (digits.StartsWith("00964") && digits.Length >= 15)
            digits = "0" + digits[5..];
        else if (digits.StartsWith("964") && digits.Length >= 13)
            digits = "0" + digits[3..];
        else if (digits.StartsWith("7") && digits.Length == 10)
            digits = "0" + digits;

        return digits;
    }

    public static string NormalizeArabicName(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
            return string.Empty;

        var collapsed = string.Join(' ', rawName.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed;
    }
}

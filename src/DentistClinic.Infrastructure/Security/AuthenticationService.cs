using System.Security.Cryptography;
using System.Text;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;
using DentistClinic.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DentistClinic.Infrastructure.Security;

/// <summary>
/// خدمة المصادقة وإدارة كلمات المرور المشفرة بـ SHA-256 + Salt، مع حسابات افتراضية عند التهيئة الأولى.
/// </summary>
public sealed class AuthenticationService : IAuthenticationService
{
    private readonly ClinicDbContext _dbContext;

    public AuthenticationService(ClinicDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public string HashPassword(string plainPassword)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(plainPassword, salt, 10000, HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool VerifyPassword(string plainPassword, string storedHash)
    {
        if (string.IsNullOrWhiteSpace(storedHash) || !storedHash.Contains('.'))
            return false;

        string[] parts = storedHash.Split('.', 2);
        byte[] salt = Convert.FromBase64String(parts[0]);
        byte[] expectedHash = Convert.FromBase64String(parts[1]);
        byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(plainPassword, salt, 10000, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }

    public async Task<AppUser?> AuthenticateAsync(string username, string plainPassword, CancellationToken ct = default)
    {
        try
        {
            if (!await _dbContext.AppUsers.AnyAsync(ct))
            {
                await SeedDefaultUsersAsync(ct);
            }

            var user = await _dbContext.AppUsers
                .FirstOrDefaultAsync(u => u.Username == username && u.IsActive, ct);

            if (user != null && VerifyPassword(plainPassword, user.PasswordHash))
                return user;
        }
        catch
        {
            // السماح بتسجيل الدخول التجريبي الافتراضي إذا لم تكن قاعدة البيانات متصلة بعد
            if (username == "admin" && plainPassword == "1234")
                return new AppUser { UserId = 1, Username = "admin", FullName = "د. أحمد العلي (المدير)", Role = UserRole.Manager };
            if (username == "doctor" && plainPassword == "1234")
                return new AppUser { UserId = 2, Username = "doctor", FullName = "د. سارة كريم (طبيبة)", Role = UserRole.Doctor, DoctorId = 2 };
            if (username == "secretary" && plainPassword == "1234")
                return new AppUser { UserId = 3, Username = "secretary", FullName = "نور الهدى (السكرتارية)", Role = UserRole.Secretary };
        }

        return null;
    }

    private async Task SeedDefaultUsersAsync(CancellationToken ct)
    {
        await _dbContext.AppUsers.AddRangeAsync(
        [
            new AppUser { Username = "admin", PasswordHash = HashPassword("1234"), FullName = "د. أحمد العلي", Role = UserRole.Manager },
            new AppUser { Username = "doctor", PasswordHash = HashPassword("1234"), FullName = "د. سارة كريم", Role = UserRole.Doctor, DoctorId = 2 },
            new AppUser { Username = "secretary", PasswordHash = HashPassword("1234"), FullName = "سارة أحمد محمود", Role = UserRole.Secretary }
        ], ct);
        await _dbContext.SaveChangesAsync(ct);
    }
}

using DentistClinic.Domain.Enums;

namespace DentistClinic.Domain.Entities;

public sealed class AppUser
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Secretary;
    public int? DoctorId { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.Now;
}

public sealed class AuditLog
{
    public long LogId { get; set; }
    public int UserId { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string TableName { get; set; } = string.Empty;
    public int RecordId { get; set; }
    public string? OldValuesJson { get; set; }
    public string? NewValuesJson { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string? MachineName { get; set; }
}

public sealed class ConnectedWorkstation
{
    public int WorkstationId { get; set; }
    public string MachineName { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string RoleAssigned { get; set; } = string.Empty;
    public DateTime LastPingTime { get; set; } = DateTime.Now;
    public bool IsActive { get; set; } = true;
}

public sealed class ClinicSettings
{
    public int Id { get; set; } = 1;
    public string ClinicName { get; set; } = "عيادتي لطب الأسنان";
    public string? ClinicPhone { get; set; }
    public string? ClinicAddress { get; set; }
    public string? LogoPath { get; set; }
    public string SharedMediaUncPath { get; set; } = @"\\RECEPTION-PC\ClinicMedia\";
    public string LocalMediaBasePath { get; set; } = @"D:\ClinicData\Media\";
    public string LocalBackupPath { get; set; } = @"D:\ClinicData\Backups\";
    public int RetentionDays { get; set; } = 15;
    public bool AutoBackupOnClose { get; set; } = true;
    public string? TelegramBackupToken { get; set; }
    public string? TelegramChatId { get; set; }
    public string? UpdateManifestUrl { get; set; }
}

public sealed class SystemLicense
{
    public int Id { get; set; } = 1;
    public string HardwareId { get; set; } = string.Empty;
    public string? EncryptedLicenseKey { get; set; }
    public string LicenseType { get; set; } = "Trial_30_Days";
    public int MaxAllowedSeats { get; set; } = 1;
    public DateTime TrialStartDate { get; set; } = DateTime.UtcNow;
    public DateTime TrialExpirationDate { get; set; } = DateTime.UtcNow.AddDays(30);
    public DateTime LastRunTimestamp { get; set; } = DateTime.UtcNow;
    public bool IsTampered { get; set; }
    public bool IsActivated { get; set; }
}

public sealed class DbVersionEntry
{
    public int VersionNumber { get; set; }
    public DateTime AppliedDate { get; set; } = DateTime.Now;
    public string? ReleaseNotes { get; set; }
}

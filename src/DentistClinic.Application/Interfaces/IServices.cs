using DentistClinic.Application.DTOs;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;

namespace DentistClinic.Application.Interfaces;

public interface IHwidProvider
{
    string GetMachineHwid();
}

public interface ILicenseService
{
    Task<LicenseValidationResult> ValidateStartupLicenseAsync(CancellationToken ct = default);
    LicenseValidationResult VerifyLicenseToken(string licenseKeyString, string currentHwid);
    Task<LicenseValidationResult> ActivateLicenseAsync(string licenseKey, CancellationToken ct = default);
}

public interface IDoctorCompensationService
{
    DoctorCommissionResultDto CalculateCommission(
        Doctor doctor,
        decimal grossProcedureCost,
        decimal labCost,
        string? procedureCategory,
        decimal? managerOverrideAmount = null);
}

public interface IInstallmentAgingService
{
    InstallmentAgingCategory ClassifyAging(InstallmentSchedule schedule, DateTime referenceDate);
    int CalculateDaysOverdue(DateTime dueDate, DateTime referenceDate);
}

public interface IWhatsAppReminderService
{
    string BuildAppointmentReminderUrl(string phoneNumber, string patientName, DateTime appointmentTime, string clinicName);
    string BuildInstallmentReminderUrl(string phoneNumber, string patientName, decimal amountDue, DateTime dueDate, string clinicName);
    void OpenWhatsAppUrl(string url);
}

public interface IXRayStorageService
{
    Task<PatientXray> SaveXrayAsync(int patientId, string sourceFilePath, string xrayType, int? toothNumber, string? doctorNotes, int userId, CancellationToken ct = default);
    string ResolveDisplayPath(PatientXray xray, bool thumbnail);
}

public interface IBackupService
{
    Task<string> CreateBackupAsync(string destinationFolder, string prefix = "ClinicBackup", CancellationToken ct = default);
    Task RestoreDatabaseFromBackupAsync(string bakFilePath, CancellationToken ct = default);
    Task<int> PruneOldBackupsAsync(string backupFolder, int retentionDays, CancellationToken ct = default);
    Task<bool> SendCompressedBackupToTelegramAsync(string bakFilePath, string botToken, string chatId, CancellationToken ct = default);
    Task<bool> CopyToUsbIfDetectedAsync(string bakFilePath, CancellationToken ct = default);
}

public interface IDataMigrationService
{
    Task<IReadOnlyList<string>> ReadExcelColumnHeadersAsync(string filePath, CancellationToken ct = default);
    Task<IReadOnlyList<MigrationPreviewRowDto>> PreviewExcelImportAsync(ExcelColumnMappingDto mapping, CancellationToken ct = default);
    Task<MigrationSummaryDto> ExecuteBulkMigrationAsync(IReadOnlyList<MigrationPreviewRowDto> validRows, CancellationToken ct = default);
}

public interface INetworkDiscoveryService
{
    void StartServerListener(string serverHostName);
    Task<string?> DiscoverClinicServerAsync(int timeoutMs = 2500);
}

public interface IRealTimeSyncService
{
    event Action<int, AppointmentStatus>? QueueStatusChanged;
    event Action<int>? NewPaymentRecorded;
    event Action<DateTime>? AppointmentSlotUpdated;

    Task StartServerHubAsync(int port = 5055, CancellationToken ct = default);
    Task ConnectAsClientAsync(string serverHostName, int port = 5055, CancellationToken ct = default);
    Task BroadcastQueueChangeAsync(int appointmentId, AppointmentStatus newStatus);
    Task BroadcastPaymentAsync(int patientId);
}

public interface IRemoteUpdaterService
{
    Task<UpdateManifestDto?> CheckForUpdateAsync(string manifestUrl, string currentVersion, CancellationToken ct = default);
    Task LaunchUpdateProcessAsync(UpdateManifestDto manifest, CancellationToken ct = default);
}

public interface IDatabaseMigrator
{
    Task ApplyPendingMigrationsAsync(CancellationToken ct = default);
}

public interface IUserSessionService
{
    AppUser? CurrentUser { get; }
    void SetCurrentUser(AppUser user);
    bool CanEditMedicalRecords();
    bool CanModifyOdontogram();
    bool CanModifyPricingAndDiscounts();
    bool CanViewFullFinancialReports();
    bool CanManageSettingsAndBackups();
    bool CanManageAppointments();
    bool CanSoftDeleteOrRestore();
}

public interface IReceiptPrinterService
{
    void PrintPaymentReceipt(
        ClinicSettings settings,
        Patient patient,
        BillingPayment payment,
        decimal remainingPlanBalance,
        bool thermal80mm = true);

    void PrintDailyClosingReport(
        ClinicSettings settings,
        DateTime reportDate,
        decimal totalReceipts,
        decimal totalExpenses,
        decimal netCashbox,
        IReadOnlyList<BillingPayment> dayPayments,
        IReadOnlyList<DailyExpense> dayExpenses);
}

public interface IAuthenticationService
{
    string HashPassword(string plainPassword);
    bool VerifyPassword(string plainPassword, string storedHash);
    Task<AppUser?> AuthenticateAsync(string username, string plainPassword, CancellationToken ct = default);
}

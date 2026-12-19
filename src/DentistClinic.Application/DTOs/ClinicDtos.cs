using DentistClinic.Domain.Enums;

namespace DentistClinic.Application.DTOs;

public sealed class DashboardStatsDto
{
    public int TodayPatientsCount { get; set; }
    public int ActiveDoctorsCount { get; set; }
    public int UpcomingAppointmentsCount { get; set; }
    public decimal TodayRevenue { get; set; }
    public int LowStockItemsCount { get; set; }
}

public sealed class LiveQueueItemDto
{
    public int AppointmentId { get; set; }
    public int PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string AppointmentTimeText { get; set; } = string.Empty;
    public string DoctorName { get; set; } = string.Empty;
    public string ProcedureType { get; set; } = string.Empty;
    public AppointmentStatus Status { get; set; }
    public bool HasCriticalMedicalAlert { get; set; }
}

public sealed class LicensePayloadDto
{
    public string HardwareId { get; set; } = string.Empty;
    public string ClinicName { get; set; } = string.Empty;
    public string DoctorName { get; set; } = string.Empty;
    public string LicenseType { get; set; } = "Trial_30_Days";
    public int MaxAllowedSeats { get; set; } = 1;
    public DateTime? ExpirationDate { get; set; }
}

public sealed class LicenseValidationResult
{
    public LicenseValidationStatus Status { get; set; }
    public int RemainingTrialDays { get; set; }
    public int MaxAllowedSeats { get; set; } = 1;
    public string HardwareId { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsReadOnlyMode => Status is LicenseValidationStatus.TrialExpired
        or LicenseValidationStatus.TamperedClockDetected
        or LicenseValidationStatus.Expired
        or LicenseValidationStatus.SeatLimitExceeded;
}

public sealed class DoctorCommissionResultDto
{
    public decimal GrossProcedureCost { get; set; }
    public decimal DeductedLabCost { get; set; }
    public decimal NetBasisAmount { get; set; }
    public decimal AppliedPercentage { get; set; }
    public decimal EarnedCommission { get; set; }
    public bool IsOverriddenByManager { get; set; }
}

public sealed class DoctorSettlementSummaryDto
{
    public int DoctorId { get; set; }
    public string DoctorName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public int CompletedProceduresCount { get; set; }
    public decimal TotalGrossRevenue { get; set; }
    public decimal TotalLabCostsDeducted { get; set; }
    public decimal TotalCommissionEarned { get; set; }
    public decimal FixedSalary { get; set; }
    public decimal TotalPayoutsTaken { get; set; }
    public decimal RemainingBalanceDueToDoctor => (TotalCommissionEarned + FixedSalary) - TotalPayoutsTaken;
}

public sealed class InstallmentAgingItemDto
{
    public int InstallmentId { get; set; }
    public int PlanId { get; set; }
    public int PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string PlanTitle { get; set; } = string.Empty;
    public DateTime DueDate { get; set; }
    public decimal RemainingAmount { get; set; }
    public int DaysOverdue { get; set; }
    public InstallmentAgingCategory AgingCategory { get; set; }
}

public sealed class ExcelColumnMappingDto
{
    public string SourceFilePath { get; set; } = string.Empty;
    public string FullNameColumn { get; set; } = string.Empty;
    public string PhoneColumn { get; set; } = string.Empty;
    public string? GenderColumn { get; set; }
    public string? MedicalNotesColumn { get; set; }
    public string? OpeningBalanceColumn { get; set; }
    public string? LegacyFileNumberColumn { get; set; }
    public string? LegacyTreatmentTextColumn { get; set; }
}

public sealed class MigrationPreviewRowDto
{
    public string FullName { get; set; } = string.Empty;
    public string NormalizedPhone { get; set; } = string.Empty;
    public string Gender { get; set; } = "ذكر";
    public decimal OpeningBalance { get; set; }
    public string? MedicalNotes { get; set; }
    public string? LegacyDetailsJson { get; set; }
    public string? LegacyFileNumber { get; set; }
    public bool IsDuplicate { get; set; }
    public bool IsValid { get; set; }
    public string? ValidationIssue { get; set; }
}

public sealed class MigrationSummaryDto
{
    public int TotalRowsRead { get; set; }
    public int ValidImportedCount { get; set; }
    public int SkippedDuplicatesCount { get; set; }
    public int InvalidRowsCount { get; set; }
    public decimal TotalOpeningBalanceMigrated { get; set; }
}

public sealed class UpdateManifestDto
{
    public string Version { get; set; } = "1.0.0";
    public string ReleaseDate { get; set; } = string.Empty;
    public bool Mandatory { get; set; }
    public string Changelog { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public string ChecksumSha256 { get; set; } = string.Empty;
}

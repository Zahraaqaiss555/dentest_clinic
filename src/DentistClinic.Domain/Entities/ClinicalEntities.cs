using DentistClinic.Domain.Enums;

namespace DentistClinic.Domain.Entities;

public sealed class Doctor
{
    public int DoctorId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public CompensationType CompensationType { get; set; } = CompensationType.FlatPercentage;
    public decimal DefaultCommissionPercentage { get; set; }
    public decimal FixedSalary { get; set; }
    public bool DeductLabCostBeforeCommission { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }

    public ICollection<DoctorProcedureRate> ProcedureRates { get; set; } = [];
    public ICollection<DoctorPayout> Payouts { get; set; } = [];
}

public sealed class DoctorProcedureRate
{
    public int RateId { get; set; }
    public int DoctorId { get; set; }
    public string ProcedureCategory { get; set; } = string.Empty;
    public decimal CustomCommissionPercentage { get; set; }

    public Doctor? Doctor { get; set; }
}

public sealed class DoctorPayout
{
    public int PayoutId { get; set; }
    public int DoctorId { get; set; }
    public decimal AmountPaid { get; set; }
    public DateTime PayoutDate { get; set; } = DateTime.Now;
    public string PaymentMethod { get; set; } = "نقداً";
    public int ApprovedByUserId { get; set; }
    public string? Notes { get; set; }

    public Doctor? Doctor { get; set; }
}

public sealed class ClinicRoom
{
    public int RoomId { get; set; }
    public string RoomName { get; set; } = string.Empty;
    public int ChairNumber { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Appointment
{
    public int AppointmentId { get; set; }
    public int PatientId { get; set; }
    public int DoctorId { get; set; }
    public int? RoomId { get; set; }
    public DateTime AppointmentDateTime { get; set; }
    public int DurationMinutes { get; set; } = 30;
    public string? ProcedureType { get; set; }
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Booked;
    public int? QueueOrder { get; set; }
    public string? Notes { get; set; }
    public string? LockedByMachine { get; set; }
    public DateTime? LockExpiresAt { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Patient? Patient { get; set; }
    public Doctor? Doctor { get; set; }
    public ClinicRoom? Room { get; set; }
}

public sealed class ToothTreatment
{
    public int TreatmentId { get; set; }
    public int PatientId { get; set; }
    public int DoctorId { get; set; }
    public int ToothNumber { get; set; } // FDI: 11-48, 51-85
    public string? SurfacesAffected { get; set; } // MODBL
    public string Diagnosis { get; set; } = string.Empty;
    public string ProcedureDone { get; set; } = string.Empty;
    public string? ProcedureCategory { get; set; }
    public ToothStatus ToothStatus { get; set; } = ToothStatus.Healthy;
    public decimal Cost { get; set; }
    public decimal LabCostDeducted { get; set; }
    public decimal DoctorCommissionEarned { get; set; }
    public bool IsManagerOverridden { get; set; }
    public string? ManagerOverrideReason { get; set; }
    public DateTime TreatmentDate { get; set; } = DateTime.Now;
    public string? NextSessionPlan { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Patient? Patient { get; set; }
    public Doctor? Doctor { get; set; }
}

public sealed class ClinicalDraft
{
    public int DraftId { get; set; }
    public int PatientId { get; set; }
    public int DoctorId { get; set; }
    public string MachineName { get; set; } = Environment.MachineName;
    public string DraftContent { get; set; } = string.Empty;
    public DateTime LastAutoSaved { get; set; } = DateTime.Now;
    public bool IsRecovered { get; set; }
}

namespace DentistClinic.Domain.Entities;

public sealed class Patient
{
    public int PatientId { get; set; }
    public string FileNumber { get; set; } = string.Empty;
    public string? LegacyFileNumber { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? WhatsAppNumber { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string Gender { get; set; } = "ذكر";
    public bool HasDiabetes { get; set; }
    public bool HasHypertension { get; set; }
    public bool HasBleedingDisorder { get; set; }
    public string? AllergiesSummary { get; set; }
    public string? MedicalAlertNotes { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.Now;
    public bool IsMigratedFromLegacy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public int? DeletedByUserId { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public bool HasCriticalMedicalAlert =>
        HasDiabetes || HasHypertension || HasBleedingDisorder || !string.IsNullOrWhiteSpace(AllergiesSummary);

    public int? AgeYears => DateOfBirth.HasValue
        ? (int)((DateTime.Today - DateOfBirth.Value).TotalDays / 365.25)
        : null;

    public ICollection<Appointment> Appointments { get; set; } = [];
    public ICollection<ToothTreatment> ToothTreatments { get; set; } = [];
    public ICollection<PatientXray> Xrays { get; set; } = [];
    public ICollection<TreatmentPlan> TreatmentPlans { get; set; } = [];
    public ICollection<LegacyArchive> LegacyArchives { get; set; } = [];
}

public sealed class LegacyArchive
{
    public int ArchiveId { get; set; }
    public int PatientId { get; set; }
    public string ArchiveTitle { get; set; } = string.Empty;
    public string LegacyDetailsJson { get; set; } = string.Empty;
    public DateTime? OriginalDate { get; set; }
    public DateTime ImportedDate { get; set; } = DateTime.Now;

    public Patient? Patient { get; set; }
}

public sealed class PatientXray
{
    public int XrayId { get; set; }
    public int PatientId { get; set; }
    public int? ToothNumber { get; set; }
    public string XrayType { get; set; } = "بانوراما OPG";
    public string RelativeFilePath { get; set; } = string.Empty;
    public string ThumbnailPath { get; set; } = string.Empty;
    public string FileExtension { get; set; } = ".jpg";
    public long FileSizeBytes { get; set; }
    public DateTime CaptureDate { get; set; } = DateTime.Now;
    public string? DoctorNotes { get; set; }
    public int CreatedByUserId { get; set; }
    public string? MachineName { get; set; }
    public bool IsDeleted { get; set; }

    public Patient? Patient { get; set; }
}

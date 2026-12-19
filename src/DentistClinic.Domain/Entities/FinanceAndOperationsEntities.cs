using DentistClinic.Domain.Enums;

namespace DentistClinic.Domain.Entities;

public sealed class TreatmentPlan
{
    public int PlanId { get; set; }
    public int PatientId { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount => TotalAmount - PaidAmount;
    public DateTime StartDate { get; set; } = DateTime.Today;
    public string Status { get; set; } = "نشطة";
    public bool IsOpeningBalance { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Patient? Patient { get; set; }
    public ICollection<InstallmentSchedule> Installments { get; set; } = [];
    public ICollection<BillingPayment> Payments { get; set; } = [];
}

public sealed class InstallmentSchedule
{
    public int InstallmentId { get; set; }
    public int PlanId { get; set; }
    public DateTime DueDate { get; set; }
    public decimal AmountDue { get; set; }
    public decimal AmountPaid { get; set; }
    public InstallmentStatus Status { get; set; } = InstallmentStatus.Unpaid;
    public DateTime? PaidDate { get; set; }

    public TreatmentPlan? Plan { get; set; }
}

public sealed class BillingPayment
{
    public int PaymentId { get; set; }
    public int? PlanId { get; set; }
    public int PatientId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public decimal AmountPaid { get; set; }
    public DateTime PaymentDate { get; set; } = DateTime.Now;
    public string PaymentMethod { get; set; } = "نقداً";
    public int ReceivedByUserId { get; set; }
    public string? MachineName { get; set; }
    public string? Notes { get; set; }
    public bool IsDeleted { get; set; }

    public TreatmentPlan? Plan { get; set; }
    public Patient? Patient { get; set; }
}

public sealed class DailyExpense
{
    public int ExpenseId { get; set; }
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime ExpenseDate { get; set; } = DateTime.Today;
    public string? Notes { get; set; }
    public int LoggedByUserId { get; set; }
    public bool IsDeleted { get; set; }
}

public sealed class DentalLab
{
    public int LabId { get; set; }
    public string LabName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? ContactPerson { get; set; }
}

public sealed class DentalLabOrder
{
    public int OrderId { get; set; }
    public int LabId { get; set; }
    public int PatientId { get; set; }
    public string WorkType { get; set; } = string.Empty;
    public DateTime SentDate { get; set; } = DateTime.Today;
    public DateTime ExpectedDeliveryDate { get; set; } = DateTime.Today.AddDays(5);
    public DateTime? ActualDeliveryDate { get; set; }
    public decimal TotalCost { get; set; }
    public decimal PaidCost { get; set; }
    public decimal RemainingCost => TotalCost - PaidCost;
    public DentalLabOrderStatus Status { get; set; } = DentalLabOrderStatus.Sent;
    public bool IsDeleted { get; set; }

    public DentalLab? Lab { get; set; }
    public Patient? Patient { get; set; }
}

public sealed class InventoryItem
{
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int CurrentQuantity { get; set; }
    public int MinimumAlertThreshold { get; set; }
    public string UnitOfMeasure { get; set; } = "علبة";
    public DateTime LastUpdated { get; set; } = DateTime.Now;

    public string StockAlertLevel =>
        CurrentQuantity <= 0 || CurrentQuantity < MinimumAlertThreshold / 2 ? "غير متوفر/حرج" :
        CurrentQuantity <= MinimumAlertThreshold ? "أوشك على النفاد" : "متوفر";
}

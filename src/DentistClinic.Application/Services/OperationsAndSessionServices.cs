using System.Diagnostics;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;

namespace DentistClinic.Application.Services;

public sealed class InstallmentAgingService : IInstallmentAgingService
{
    public int CalculateDaysOverdue(DateTime dueDate, DateTime referenceDate)
    {
        int diff = (referenceDate.Date - dueDate.Date).Days;
        return Math.Max(0, diff);
    }

    public InstallmentAgingCategory ClassifyAging(InstallmentSchedule schedule, DateTime referenceDate)
    {
        ArgumentNullException.ThrowIfNull(schedule);

        if (schedule.Status == InstallmentStatus.Paid || schedule.AmountPaid >= schedule.AmountDue)
            return InstallmentAgingCategory.Paid;

        int overdueDays = CalculateDaysOverdue(schedule.DueDate, referenceDate);

        if (overdueDays == 0)
            return InstallmentAgingCategory.CurrentActive;

        return overdueDays >= 60
            ? InstallmentAgingCategory.CriticalOver60
            : InstallmentAgingCategory.OverdueUnder30;
    }
}

public sealed class WhatsAppReminderService : IWhatsAppReminderService
{
    public string BuildAppointmentReminderUrl(string phoneNumber, string patientName, DateTime appointmentTime, string clinicName)
    {
        string internationalPhone = ToInternationalWhatsAppNumber(phoneNumber);
        string message = $"مرحباً {patientName}، نود تذكيركم بموعدكم في ({clinicName}) يوم {appointmentTime:yyyy/MM/dd} الساعة {appointmentTime:hh:mm tt}. نتمنى لكم دوام الصحة.";
        return $"https://wa.me/{internationalPhone}?text={Uri.EscapeDataString(message)}";
    }

    public string BuildInstallmentReminderUrl(string phoneNumber, string patientName, decimal amountDue, DateTime dueDate, string clinicName)
    {
        string internationalPhone = ToInternationalWhatsAppNumber(phoneNumber);
        string message = $"مرحباً {patientName}، تذكير لطيف من ({clinicName}) باستحقاق الدفعة المالية بقيمة {amountDue:N0} د.ع والمقررة بتاريخ {dueDate:yyyy/MM/dd}.";
        return $"https://wa.me/{internationalPhone}?text={Uri.EscapeDataString(message)}";
    }

    public void OpenWhatsAppUrl(string url)
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private static string ToInternationalWhatsAppNumber(string rawPhone)
    {
        string normalized = PhoneNumberNormalizer.NormalizeIraqPhone(rawPhone);
        if (normalized.StartsWith("07") && normalized.Length == 11)
            return "964" + normalized[1..];
        return normalized;
    }
}

public sealed class UserSessionService : IUserSessionService
{
    public AppUser? CurrentUser { get; private set; }

    public void SetCurrentUser(AppUser user) => CurrentUser = user;

    public bool CanEditMedicalRecords() => CurrentUser?.Role is UserRole.Manager or UserRole.Doctor;
    public bool CanModifyOdontogram() => CurrentUser?.Role is UserRole.Manager or UserRole.Doctor;
    public bool CanModifyPricingAndDiscounts() => CurrentUser?.Role is UserRole.Manager or UserRole.Doctor;
    public bool CanViewFullFinancialReports() => CurrentUser?.Role == UserRole.Manager;
    public bool CanManageSettingsAndBackups() => CurrentUser?.Role == UserRole.Manager;
    public bool CanManageAppointments() => CurrentUser != null;
    public bool CanSoftDeleteOrRestore() => CurrentUser?.Role is UserRole.Manager or UserRole.Doctor;
}

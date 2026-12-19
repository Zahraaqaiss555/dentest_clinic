using DentistClinic.Application.Services;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;
using Xunit;

namespace DentistClinic.Tests;

public sealed class ClinicalAndFinanceTests
{
    [Fact]
    public void DoctorCompensation_DeductsLabCostThenAppliesFlatPercentage()
    {
        var doctor = new Doctor
        {
            FullName = "د. أحمد العلي",
            CompensationType = CompensationType.FlatPercentage,
            DefaultCommissionPercentage = 45m,
            DeductLabCostBeforeCommission = true
        };

        var svc = new DoctorCompensationService();
        var result = svc.CalculateCommission(doctor, grossProcedureCost: 200_000m, labCost: 60_000m, procedureCategory: "تيجان");

        Assert.Equal(140_000m, result.NetBasisAmount);
        Assert.Equal(63_000m, result.EarnedCommission);
        Assert.False(result.IsOverriddenByManager);
    }

    [Fact]
    public void DoctorCompensation_PerProcedureUsesCustomRateAndManagerOverride()
    {
        var doctor = new Doctor
        {
            FullName = "د. سارة كريم",
            CompensationType = CompensationType.PerProcedure,
            DefaultCommissionPercentage = 35m,
            DeductLabCostBeforeCommission = false,
            ProcedureRates =
            [
                new DoctorProcedureRate { ProcedureCategory = "تقويم", CustomCommissionPercentage = 50m }
            ]
        };

        var svc = new DoctorCompensationService();
        var normal = svc.CalculateCommission(doctor, 300_000m, 0m, "تقويم");
        Assert.Equal(50m, normal.AppliedPercentage);
        Assert.Equal(150_000m, normal.EarnedCommission);

        var overridden = svc.CalculateCommission(doctor, 300_000m, 0m, "تقويم", managerOverrideAmount: 180_000m);
        Assert.True(overridden.IsOverriddenByManager);
        Assert.Equal(180_000m, overridden.EarnedCommission);
    }

    [Theory]
    [InlineData("+9647701234567", "07701234567")]
    [InlineData("00964 770 123 4567", "07701234567")]
    [InlineData("7701234567", "07701234567")]
    [InlineData("٠٧٧٠١٢٣٤٥٦٧", "07701234567")]
    public void PhoneNormalizer_UnifiesAllIraqPhoneVariants(string raw, string expected)
    {
        Assert.Equal(expected, PhoneNumberNormalizer.NormalizeIraqPhone(raw));
    }

    [Fact]
    public void InstallmentAging_ClassifiesCurrentOverdueAndCriticalDebts()
    {
        var svc = new InstallmentAgingService();
        var today = new DateTime(2026, 12, 7);

        var current = new InstallmentSchedule { DueDate = today.AddDays(5), AmountDue = 50_000m, Status = InstallmentStatus.Unpaid };
        var overdue20 = new InstallmentSchedule { DueDate = today.AddDays(-20), AmountDue = 50_000m, Status = InstallmentStatus.Unpaid };
        var critical70 = new InstallmentSchedule { DueDate = today.AddDays(-70), AmountDue = 50_000m, Status = InstallmentStatus.Unpaid };
        var paid = new InstallmentSchedule { DueDate = today.AddDays(-90), AmountDue = 50_000m, AmountPaid = 50_000m, Status = InstallmentStatus.Paid };

        Assert.Equal(InstallmentAgingCategory.CurrentActive, svc.ClassifyAging(current, today));
        Assert.Equal(InstallmentAgingCategory.OverdueUnder30, svc.ClassifyAging(overdue20, today));
        Assert.Equal(InstallmentAgingCategory.CriticalOver60, svc.ClassifyAging(critical70, today));
        Assert.Equal(InstallmentAgingCategory.Paid, svc.ClassifyAging(paid, today));
    }

    [Fact]
    public void RbacSession_RestrictsSecretaryFromFinancialReportsAndOdontogramEdits()
    {
        var session = new UserSessionService();
        session.SetCurrentUser(new AppUser { UserId = 2, Role = UserRole.Secretary });

        Assert.True(session.CanManageAppointments());
        Assert.False(session.CanModifyOdontogram());
        Assert.False(session.CanViewFullFinancialReports());
        Assert.False(session.CanSoftDeleteOrRestore());

        session.SetCurrentUser(new AppUser { UserId = 1, Role = UserRole.Manager });
        Assert.True(session.CanViewFullFinancialReports());
        Assert.True(session.CanManageSettingsAndBackups());
    }

    [Fact]
    public void WhatsAppReminder_BuildsInternationalIraqUrlForAppointmentsAndInstallments()
    {
        var svc = new WhatsAppReminderService();
        string apptUrl = svc.BuildAppointmentReminderUrl("07701234567", "أحمد علي", new DateTime(2026, 12, 20, 14, 30, 0), "عيادتي");
        string instUrl = svc.BuildInstallmentReminderUrl("+9647701234567", "أحمد علي", 150000m, new DateTime(2026, 12, 25), "عيادتي");

        Assert.StartsWith("https://wa.me/9647701234567?text=", apptUrl);
        Assert.StartsWith("https://wa.me/9647701234567?text=", instUrl);
    }

    [Fact]
    public void AuthenticationService_HashesAndVerifiesSaltedPasswords()
    {
        var auth = new DentistClinic.Infrastructure.Security.AuthenticationService(null!);
        string hash = auth.HashPassword("Clinic@2026");

        Assert.True(auth.VerifyPassword("Clinic@2026", hash));
        Assert.False(auth.VerifyPassword("WrongPass", hash));
    }
}

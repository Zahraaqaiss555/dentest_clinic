using DentistClinic.Application.DTOs;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;

namespace DentistClinic.Application.Services;

/// <summary>
/// محرك احتساب نسب وأتعاب الأطباء المرن بإدارة المانجر.
/// يدعم النسبة الثابتة، النسبة حسب نوع الإجراء، خصم تكلفة المعمل، الراتب الثابت، والتعديل اليدوي الاستثنائي.
/// </summary>
public sealed class DoctorCompensationService : IDoctorCompensationService
{
    public DoctorCommissionResultDto CalculateCommission(
        Doctor doctor,
        decimal grossProcedureCost,
        decimal labCost,
        string? procedureCategory,
        decimal? managerOverrideAmount = null)
    {
        ArgumentNullException.ThrowIfNull(doctor);

        decimal safeGross = Math.Max(0, grossProcedureCost);
        decimal safeLab = Math.Max(0, labCost);
        decimal netBasis = doctor.DeductLabCostBeforeCommission
            ? Math.Max(0, safeGross - safeLab)
            : safeGross;

        if (managerOverrideAmount.HasValue)
        {
            return new DoctorCommissionResultDto
            {
                GrossProcedureCost = safeGross,
                DeductedLabCost = doctor.DeductLabCostBeforeCommission ? safeLab : 0,
                NetBasisAmount = netBasis,
                AppliedPercentage = netBasis > 0 ? Math.Round((managerOverrideAmount.Value / netBasis) * 100m, 2) : 0,
                EarnedCommission = Math.Max(0, managerOverrideAmount.Value),
                IsOverriddenByManager = true
            };
        }

        if (doctor.CompensationType == CompensationType.SalaryOnly)
        {
            return new DoctorCommissionResultDto
            {
                GrossProcedureCost = safeGross,
                DeductedLabCost = doctor.DeductLabCostBeforeCommission ? safeLab : 0,
                NetBasisAmount = netBasis,
                AppliedPercentage = 0,
                EarnedCommission = 0,
                IsOverriddenByManager = false
            };
        }

        decimal percentage = doctor.DefaultCommissionPercentage;

        if (doctor.CompensationType == CompensationType.PerProcedure &&
            !string.IsNullOrWhiteSpace(procedureCategory))
        {
            var customRate = doctor.ProcedureRates.FirstOrDefault(r =>
                string.Equals(r.ProcedureCategory.Trim(), procedureCategory.Trim(), StringComparison.OrdinalIgnoreCase));

            if (customRate != null)
            {
                percentage = customRate.CustomCommissionPercentage;
            }
        }

        decimal earned = Math.Round(netBasis * (percentage / 100m), 2);

        return new DoctorCommissionResultDto
        {
            GrossProcedureCost = safeGross,
            DeductedLabCost = doctor.DeductLabCostBeforeCommission ? safeLab : 0,
            NetBasisAmount = netBasis,
            AppliedPercentage = percentage,
            EarnedCommission = earned,
            IsOverriddenByManager = false
        };
    }
}

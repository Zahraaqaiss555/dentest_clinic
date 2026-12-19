using System.Data;
using System.Text.Json;
using ClosedXML.Excel;
using Dapper;
using DentistClinic.Application.DTOs;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;
using DentistClinic.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DentistClinic.Infrastructure.Finance;

/// <summary>
/// الخدمات المالية السريرية المحصنة بـ SqlTransaction ضد انقطاع الكهرباء وسجل التدقيق AuditLogs.
/// </summary>
public sealed class ClinicFinancialService
{
    private readonly ClinicDbContext _dbContext;
    private readonly string _connectionString;

    public ClinicFinancialService(ClinicDbContext dbContext, string connectionString)
    {
        _dbContext = dbContext;
        _connectionString = connectionString;
    }

    public async Task RecordPaymentSecurelyAsync(BillingPayment payment, CancellationToken ct = default)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        try
        {
            const string insertSql = @"
                INSERT INTO dbo.BillingPayments
                (PlanId, PatientId, InvoiceNumber, AmountPaid, PaymentDate, PaymentMethod, ReceivedByUserId, MachineName, Notes, IsDeleted)
                VALUES
                (@PlanId, @PatientId, @InvoiceNumber, @AmountPaid, @PaymentDate, @PaymentMethod, @ReceivedByUserId, @MachineName, @Notes, 0);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            int newPaymentId = await conn.ExecuteScalarAsync<int>(insertSql, new
            {
                payment.PlanId,
                payment.PatientId,
                payment.InvoiceNumber,
                payment.AmountPaid,
                payment.PaymentDate,
                payment.PaymentMethod,
                payment.ReceivedByUserId,
                MachineName = Environment.MachineName,
                payment.Notes
            }, tx);

            if (payment.PlanId.HasValue)
            {
                const string updatePlanSql = @"
                    UPDATE dbo.TreatmentPlans
                    SET PaidAmount = PaidAmount + @AmountPaid
                    WHERE PlanId = @PlanId;";
                await conn.ExecuteAsync(updatePlanSql, new { payment.AmountPaid, payment.PlanId }, tx);
            }

            const string auditSql = @"
                INSERT INTO dbo.AuditLogs (UserId, ActionType, TableName, RecordId, NewValuesJson, MachineName)
                VALUES (@UserId, N'INSERT_PAYMENT', N'BillingPayments', @RecordId, @Json, @Machine);";

            await conn.ExecuteAsync(auditSql, new
            {
                UserId = payment.ReceivedByUserId,
                RecordId = newPaymentId,
                Json = JsonSerializer.Serialize(payment),
                Machine = Environment.MachineName
            }, tx);

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task SaveClinicalDraftAsync(int patientId, int doctorId, string content, CancellationToken ct = default)
    {
        var existing = await _dbContext.ClinicalDrafts
            .FirstOrDefaultAsync(d => d.PatientId == patientId && d.DoctorId == doctorId && !d.IsRecovered, ct);

        if (existing == null)
        {
            await _dbContext.ClinicalDrafts.AddAsync(new ClinicalDraft
            {
                PatientId = patientId,
                DoctorId = doctorId,
                MachineName = Environment.MachineName,
                DraftContent = content,
                LastAutoSaved = DateTime.Now
            }, ct);
        }
        else
        {
            existing.DraftContent = content;
            existing.LastAutoSaved = DateTime.Now;
        }

        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ClinicalDraft>> GetUnrecoveredDraftsAsync(CancellationToken ct = default)
    {
        return await _dbContext.ClinicalDrafts
            .AsNoTracking()
            .Where(d => !d.IsRecovered && d.MachineName == Environment.MachineName)
            .OrderByDescending(d => d.LastAutoSaved)
            .ToListAsync(ct);
    }

    public async Task MarkDraftRecoveredAsync(int draftId, CancellationToken ct = default)
    {
        var draft = await _dbContext.ClinicalDrafts.FirstOrDefaultAsync(d => d.DraftId == draftId, ct);
        if (draft != null)
        {
            draft.IsRecovered = true;
            await _dbContext.SaveChangesAsync(ct);
        }
    }

    public async Task SoftDeletePatientAsync(int patientId, int performedByUserId, CancellationToken ct = default)
    {
        var patient = await _dbContext.Patients.FirstOrDefaultAsync(p => p.PatientId == patientId, ct);
        if (patient == null) return;

        patient.IsDeleted = true;
        patient.DeletedAt = DateTime.Now;
        patient.DeletedByUserId = performedByUserId;

        await _dbContext.AuditLogs.AddAsync(new AuditLog
        {
            UserId = performedByUserId,
            ActionType = "SOFT_DELETE",
            TableName = "Patients",
            RecordId = patientId,
            OldValuesJson = JsonSerializer.Serialize(new { patient.FullName, patient.FileNumber, IsDeleted = false }),
            NewValuesJson = JsonSerializer.Serialize(new { IsDeleted = true, patient.DeletedAt }),
            MachineName = Environment.MachineName
        }, ct);

        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task RestorePatientAsync(int patientId, int performedByUserId, CancellationToken ct = default)
    {
        var patient = await _dbContext.Patients
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.PatientId == patientId && p.IsDeleted, ct);
        if (patient == null) return;

        patient.IsDeleted = false;
        patient.DeletedAt = null;
        patient.DeletedByUserId = null;

        await _dbContext.AuditLogs.AddAsync(new AuditLog
        {
            UserId = performedByUserId,
            ActionType = "RESTORE",
            TableName = "Patients",
            RecordId = patientId,
            NewValuesJson = JsonSerializer.Serialize(new { patient.FullName, IsDeleted = false }),
            MachineName = Environment.MachineName
        }, ct);

        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task<TreatmentPlan> CreateTreatmentPlanWithInstallmentsAsync(
        int patientId,
        string title,
        decimal totalAmount,
        decimal downPayment,
        int monthsCount,
        CancellationToken ct = default)
    {
        var plan = new TreatmentPlan
        {
            PatientId = patientId,
            Title = title,
            TotalAmount = totalAmount,
            PaidAmount = downPayment,
            StartDate = DateTime.Today,
            Status = downPayment >= totalAmount ? "مكتملة" : "نشطة"
        };

        decimal remaining = Math.Max(0, totalAmount - downPayment);
        if (remaining > 0 && monthsCount > 0)
        {
            decimal monthlyAmount = Math.Round(remaining / monthsCount, 0);
            for (int i = 1; i <= monthsCount; i++)
            {
                decimal due = i == monthsCount ? remaining - (monthlyAmount * (monthsCount - 1)) : monthlyAmount;
                plan.Installments.Add(new InstallmentSchedule
                {
                    DueDate = DateTime.Today.AddMonths(i),
                    AmountDue = due,
                    Status = InstallmentStatus.Unpaid
                });
            }
        }

        await _dbContext.TreatmentPlans.AddAsync(plan, ct);
        await _dbContext.SaveChangesAsync(ct);
        return plan;
    }

    public static void ExportInvoicesToExcel(IEnumerable<BillingPayment> payments, string outputFilePath)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("الفواتير والمدفوعات");
        ws.RightToLeft = true;

        ws.Cell(1, 1).Value = "رقم الفاتورة";
        ws.Cell(1, 2).Value = "رقم المريض";
        ws.Cell(1, 3).Value = "التاريخ";
        ws.Cell(1, 4).Value = "المبلغ المدفوع";
        ws.Cell(1, 5).Value = "طريقة الدفع";
        ws.Cell(1, 6).Value = "ملاحظات";

        int row = 2;
        foreach (var p in payments)
        {
            ws.Cell(row, 1).Value = p.InvoiceNumber;
            ws.Cell(row, 2).Value = p.PatientId;
            ws.Cell(row, 3).Value = p.PaymentDate.ToString("yyyy/MM/dd HH:mm");
            ws.Cell(row, 4).Value = p.AmountPaid;
            ws.Cell(row, 5).Value = p.PaymentMethod;
            ws.Cell(row, 6).Value = p.Notes ?? string.Empty;
            row++;
        }

        ws.Columns().AdjustToContents();
        wb.SaveAs(outputFilePath);
    }
}

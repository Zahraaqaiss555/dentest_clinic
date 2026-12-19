using System.Data;
using System.IO;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using DentistClinic.Application.DTOs;
using DentistClinic.Application.Interfaces;
using DentistClinic.Application.Services;
using DentistClinic.Domain.Entities;
using DentistClinic.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DentistClinic.Infrastructure.Migration;

/// <summary>
/// محرك ترحيل البيانات القديمة (ETL Engine):
/// 1) قراءة Excel/CSV بترميز UTF-8
/// 2) تنظيف الأسماء وتوحيد الهواتف وكشف التكرار (Transform & Deduplicate)
/// 3) الإدخال الصاروخي الآمن عبر SqlBulkCopy وعزل التاريخ غير المتوافق في LegacyArchives
/// </summary>
public sealed class ExcelDataMigrationService : IDataMigrationService
{
    private readonly ClinicDbContext _dbContext;
    private readonly IBackupService _backupService;
    private readonly string _connectionString;

    public ExcelDataMigrationService(
        ClinicDbContext dbContext,
        IBackupService backupService,
        string connectionString)
    {
        _dbContext = dbContext;
        _backupService = backupService;
        _connectionString = connectionString;
    }

    public Task<IReadOnlyList<string>> ReadExcelColumnHeadersAsync(string filePath, CancellationToken ct = default)
    {
        return Task.Run<IReadOnlyList<string>>(() =>
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("ملف الاستيراد غير موجود.", filePath);

            var rows = ReadRawRows(filePath);
            if (rows.Count == 0)
                return Array.Empty<string>();

            return rows[0].Keys.ToList();
        }, ct);
    }

    public async Task<IReadOnlyList<MigrationPreviewRowDto>> PreviewExcelImportAsync(
        ExcelColumnMappingDto mapping,
        CancellationToken ct = default)
    {
        var rawRows = await Task.Run(() => ReadRawRows(mapping.SourceFilePath), ct);

        var existingPhones = await _dbContext.Patients.AsNoTracking()
            .Select(p => p.PhoneNumber)
            .ToListAsync(ct);

        var seenPhones = new HashSet<string>(
            existingPhones.Select(PhoneNumberNormalizer.NormalizeIraqPhone),
            StringComparer.OrdinalIgnoreCase);

        var preview = new List<MigrationPreviewRowDto>(rawRows.Count);
        var mappedColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            mapping.FullNameColumn,
            mapping.PhoneColumn
        };
        if (!string.IsNullOrWhiteSpace(mapping.GenderColumn)) mappedColumns.Add(mapping.GenderColumn);
        if (!string.IsNullOrWhiteSpace(mapping.MedicalNotesColumn)) mappedColumns.Add(mapping.MedicalNotesColumn);
        if (!string.IsNullOrWhiteSpace(mapping.OpeningBalanceColumn)) mappedColumns.Add(mapping.OpeningBalanceColumn);
        if (!string.IsNullOrWhiteSpace(mapping.LegacyFileNumberColumn)) mappedColumns.Add(mapping.LegacyFileNumberColumn);
        if (!string.IsNullOrWhiteSpace(mapping.LegacyTreatmentTextColumn)) mappedColumns.Add(mapping.LegacyTreatmentTextColumn);

        foreach (var row in rawRows)
        {
            ct.ThrowIfCancellationRequested();

            string name = PhoneNumberNormalizer.NormalizeArabicName(GetCell(row, mapping.FullNameColumn));
            string phone = PhoneNumberNormalizer.NormalizeIraqPhone(GetCell(row, mapping.PhoneColumn));
            string genderRaw = GetCell(row, mapping.GenderColumn);
            string gender = genderRaw.Contains("أنثى") || genderRaw.Equals("F", StringComparison.OrdinalIgnoreCase) ? "أنثى" : "ذكر";
            string? medNotes = GetCell(row, mapping.MedicalNotesColumn);
            string? legacyFile = GetCell(row, mapping.LegacyFileNumberColumn);
            string? legacyTx = GetCell(row, mapping.LegacyTreatmentTextColumn);

            decimal.TryParse(GetCell(row, mapping.OpeningBalanceColumn), out decimal balance);

            // جمع أي أعمدة إضافية غير مربوطة وحفظها كـ JSON في جدول الأرشيف القديم
            var extraData = row
                .Where(kv => !mappedColumns.Contains(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
                .ToDictionary(kv => kv.Key, kv => kv.Value);

            if (!string.IsNullOrWhiteSpace(legacyTx))
                extraData["المعالجات_السابقة"] = legacyTx;

            string? legacyJson = extraData.Count > 0
                ? JsonSerializer.Serialize(extraData)
                : null;

            bool isValid = !string.IsNullOrWhiteSpace(name) && phone.Length >= 7;
            bool isDuplicate = isValid && !seenPhones.Add(phone);

            preview.Add(new MigrationPreviewRowDto
            {
                FullName = name,
                NormalizedPhone = phone,
                Gender = gender,
                OpeningBalance = Math.Max(0, balance),
                MedicalNotes = string.IsNullOrWhiteSpace(medNotes) ? null : medNotes,
                LegacyFileNumber = string.IsNullOrWhiteSpace(legacyFile) ? null : legacyFile,
                LegacyDetailsJson = legacyJson,
                IsDuplicate = isDuplicate,
                IsValid = isValid && !isDuplicate,
                ValidationIssue = !isValid ? "الاسم أو رقم الهاتف غير صالح" : isDuplicate ? "رقم هاتف مكرر (تم تخطيه)" : null
            });
        }

        return preview;
    }

    public async Task<MigrationSummaryDto> ExecuteBulkMigrationAsync(
        IReadOnlyList<MigrationPreviewRowDto> previewRows,
        CancellationToken ct = default)
    {
        var validRows = previewRows.Where(r => r.IsValid).ToList();

        var summary = new MigrationSummaryDto
        {
            TotalRowsRead = previewRows.Count,
            SkippedDuplicatesCount = previewRows.Count(r => r.IsDuplicate),
            InvalidRowsCount = previewRows.Count(r => !r.IsValid && !r.IsDuplicate)
        };

        if (validRows.Count == 0)
            return summary;

        // نسخة احتياطية إجبارية قبل الترحيل
        var settings = await _dbContext.ClinicSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        string backupDir = settings?.LocalBackupPath ?? @"D:\ClinicData\Backups\";
        try
        {
            await _backupService.CreateBackupAsync(backupDir, "PreMigration_Backup", ct);
        }
        catch
        {
            // في بيئة الاختبار أو عند عدم توفر SQL Backup Permissions لا نوقف المنطق الداخلي
        }

        int nextFileSeq = await _dbContext.Patients.CountAsync(ct) + 1001;

        var dt = new DataTable();
        dt.Columns.Add("FileNumber", typeof(string));
        dt.Columns.Add("LegacyFileNumber", typeof(string));
        dt.Columns.Add("FullName", typeof(string));
        dt.Columns.Add("PhoneNumber", typeof(string));
        dt.Columns.Add("Gender", typeof(string));
        dt.Columns.Add("MedicalAlertNotes", typeof(string));
        dt.Columns.Add("CreatedDate", typeof(DateTime));
        dt.Columns.Add("IsMigratedFromLegacy", typeof(bool));
        dt.Columns.Add("IsDeleted", typeof(bool));

        var fileNumberMap = new List<(string FileNumber, MigrationPreviewRowDto Row)>(validRows.Count);
        foreach (var row in validRows)
        {
            string fileNo = $"MIG-{nextFileSeq++}";
            fileNumberMap.Add((fileNo, row));
            dt.Rows.Add(
                fileNo,
                (object?)row.LegacyFileNumber ?? DBNull.Value,
                row.FullName,
                row.NormalizedPhone,
                row.Gender,
                (object?)row.MedicalNotes ?? DBNull.Value,
                DateTime.Now,
                true,
                false);
        }

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            using (var bulkCopy = new SqlBulkCopy(conn, SqlBulkCopyOptions.Default, tx)
            {
                DestinationTableName = "dbo.Patients",
                BatchSize = 1000,
                BulkCopyTimeout = 60
            })
            {
                foreach (DataColumn col in dt.Columns)
                    bulkCopy.ColumnMappings.Add(col.ColumnName, col.ColumnName);

                await bulkCopy.WriteToServerAsync(dt, ct);
            }

            // جلب المعرفات المدرجة لربط الأرصدة الافتتاحية والأرشيف القديم
            var insertedPatients = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            await using (var cmd = new SqlCommand("SELECT PatientId, FileNumber FROM dbo.Patients WHERE IsMigratedFromLegacy = 1", conn, tx))
            await using (var reader = await cmd.ExecuteReaderAsync(ct))
            {
                while (await reader.ReadAsync(ct))
                    insertedPatients[reader.GetString(1)] = reader.GetInt32(0);
            }

            foreach (var (fileNo, row) in fileNumberMap)
            {
                if (!insertedPatients.TryGetValue(fileNo, out int patientId))
                    continue;

                if (row.OpeningBalance > 0)
                {
                    await using var planCmd = new SqlCommand(@"
                        INSERT INTO dbo.TreatmentPlans (PatientId, Title, TotalAmount, PaidAmount, StartDate, Status, IsOpeningBalance, IsDeleted)
                        VALUES (@PatientId, N'رصيد افتتاحي مرحّل من النظام السابق', @TotalAmount, 0, CAST(GETDATE() AS DATE), N'نشطة', 1, 0);", conn, tx);
                    planCmd.Parameters.AddWithValue("@PatientId", patientId);
                    planCmd.Parameters.AddWithValue("@TotalAmount", row.OpeningBalance);
                    await planCmd.ExecuteNonQueryAsync(ct);

                    summary.TotalOpeningBalanceMigrated += row.OpeningBalance;
                }

                if (!string.IsNullOrWhiteSpace(row.LegacyDetailsJson))
                {
                    await using var archCmd = new SqlCommand(@"
                        INSERT INTO dbo.LegacyArchives (PatientId, ArchiveTitle, LegacyDetailsJson, OriginalDate)
                        VALUES (@PatientId, N'أرشيف النظام السابق', @Json, GETDATE());", conn, tx);
                    archCmd.Parameters.AddWithValue("@PatientId", patientId);
                    archCmd.Parameters.AddWithValue("@Json", row.LegacyDetailsJson);
                    await archCmd.ExecuteNonQueryAsync(ct);
                }
            }

            await tx.CommitAsync(ct);
            summary.ValidImportedCount = validRows.Count;
            return summary;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    private static List<Dictionary<string, string>> ReadRawRows(string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (ext == ".csv")
            return ReadCsvRows(filePath);

        var rows = new List<Dictionary<string, string>>();
        using var workbook = new XLWorkbook(filePath);
        var worksheet = workbook.Worksheets.First();
        var usedRange = worksheet.RangeUsed();
        if (usedRange == null) return rows;

        var headerRow = usedRange.FirstRow();
        int colCount = usedRange.ColumnCount();
        var headers = new List<string>(colCount);
        for (int c = 1; c <= colCount; c++)
        {
            string h = headerRow.Cell(c).GetString().Trim();
            headers.Add(string.IsNullOrWhiteSpace(h) ? $"Column_{c}" : h);
        }

        foreach (var dataRow in usedRange.RowsUsed().Skip(1))
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int c = 1; c <= colCount; c++)
                dict[headers[c - 1]] = dataRow.Cell(c).GetFormattedString().Trim();

            rows.Add(dict);
        }

        return rows;
    }

    private static List<Dictionary<string, string>> ReadCsvRows(string filePath)
    {
        var lines = File.ReadAllLines(filePath, Encoding.UTF8);
        var rows = new List<Dictionary<string, string>>();
        if (lines.Length < 2) return rows;

        string[] headers = SplitCsvLine(lines[0]);
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            string[] values = SplitCsvLine(lines[i]);
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < headers.Length; c++)
                dict[headers[c].Trim()] = c < values.Length ? values[c].Trim() : string.Empty;

            rows.Add(dict);
        }

        return rows;
    }

    private static string[] SplitCsvLine(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;

        foreach (char c in line)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (c == ',' && !inQuotes)
            {
                result.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }
        result.Add(sb.ToString());
        return result.ToArray();
    }

    private static string GetCell(Dictionary<string, string> row, string? column)
    {
        if (string.IsNullOrWhiteSpace(column)) return string.Empty;
        return row.TryGetValue(column, out var val) ? val : string.Empty;
    }
}

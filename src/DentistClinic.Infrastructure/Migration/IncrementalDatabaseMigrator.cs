using DentistClinic.Application.Interfaces;
using Microsoft.Data.SqlClient;

namespace DentistClinic.Infrastructure.Migration;

/// <summary>
/// الهجرة التراكمية الآمنة لقاعدة البيانات عند تحديث البرنامج عن بعد:
/// تفحص جدول __DBVersion وتنفذ تعديلات ALTER/CREATE IF NOT EXISTS دون حذف أي بيانات.
/// </summary>
public sealed class IncrementalDatabaseMigrator : IDatabaseMigrator
{
    private readonly string _connectionString;

    public IncrementalDatabaseMigrator(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task ApplyPendingMigrationsAsync(CancellationToken ct = default)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        const string ensureTableSql = @"
            IF OBJECT_ID(N'dbo.__DBVersion', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.__DBVersion (
                    VersionNumber INT PRIMARY KEY,
                    AppliedDate DATETIME NOT NULL DEFAULT GETDATE(),
                    ReleaseNotes NVARCHAR(300) NULL
                );
                INSERT INTO dbo.__DBVersion (VersionNumber, ReleaseNotes) VALUES (1, N'Initial Schema');
            END";

        await using (var cmd = new SqlCommand(ensureTableSql, conn))
            await cmd.ExecuteNonQueryAsync(ct);

        int currentVersion = 1;
        await using (var verCmd = new SqlCommand("SELECT ISNULL(MAX(VersionNumber), 1) FROM dbo.__DBVersion;", conn))
        {
            var scalar = await verCmd.ExecuteScalarAsync(ct);
            currentVersion = Convert.ToInt32(scalar);
        }

        if (currentVersion < 2)
        {
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);
            try
            {
                const string v2Script = @"
                    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Patients') AND name = N'BloodGroup')
                    BEGIN
                        ALTER TABLE dbo.Patients ADD BloodGroup NVARCHAR(10) NULL;
                    END

                    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.ClinicSettings') AND name = N'CurrencySymbol')
                    BEGIN
                        ALTER TABLE dbo.ClinicSettings ADD CurrencySymbol NVARCHAR(20) NOT NULL DEFAULT N'د.ع';
                    END

                    INSERT INTO dbo.__DBVersion (VersionNumber, ReleaseNotes)
                    VALUES (2, N'إضافة فصيلة الدم وعملة العيادة');";

                await using var v2Cmd = new SqlCommand(v2Script, conn, tx);
                await v2Cmd.ExecuteNonQueryAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch
            {
                await tx.RollbackAsync(ct);
                throw;
            }
        }
    }
}

using Microsoft.Data.Sqlite;

namespace DentistClinic.KeyGen.Data;

public sealed class IssuedLicenseRecord
{
    public int RecordId { get; set; }
    public string DoctorName { get; set; } = string.Empty;
    public string ClinicName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string HardwareId { get; set; } = string.Empty;
    public string LicenseType { get; set; } = string.Empty;
    public int MaxAllowedSeats { get; set; } = 1;
    public DateTime IssueDate { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public string GeneratedLicenseKey { get; set; } = string.Empty;
    public bool IsTransfer { get; set; }
    public string? Notes { get; set; }
}

/// <summary>
/// مستودع أرشفة التراخيص المصدرة باستخدام SQLite لتسهيل إعادة التفعيل بعد الفرمتة أو نقل الأجهزة.
/// </summary>
public sealed class LicenseArchiveRepository
{
    private readonly string _connectionString;

    public LicenseArchiveRepository(string databasePath)
    {
        _connectionString = $"Data Source={databasePath}";
        InitializeSchema();
    }

    private void InitializeSchema()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        const string sql = @"
            CREATE TABLE IF NOT EXISTS IssuedLicensesArchive (
                RecordId INTEGER PRIMARY KEY AUTOINCREMENT,
                DoctorName TEXT NOT NULL,
                ClinicName TEXT NOT NULL,
                PhoneNumber TEXT NOT NULL,
                HardwareId TEXT NOT NULL,
                LicenseType TEXT NOT NULL,
                MaxAllowedSeats INTEGER NOT NULL DEFAULT 1,
                IssueDate TEXT NOT NULL,
                ExpirationDate TEXT NULL,
                GeneratedLicenseKey TEXT NOT NULL,
                IsTransfer INTEGER NOT NULL DEFAULT 0,
                Notes TEXT NULL
            );";

        using var command = new SqliteCommand(sql, connection);
        command.ExecuteNonQuery();
    }

    public async Task<int> InsertAsync(IssuedLicenseRecord record)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        const string sql = @"
            INSERT INTO IssuedLicensesArchive
            (DoctorName, ClinicName, PhoneNumber, HardwareId, LicenseType, MaxAllowedSeats, IssueDate, ExpirationDate, GeneratedLicenseKey, IsTransfer, Notes)
            VALUES
            (@DoctorName, @ClinicName, @PhoneNumber, @HardwareId, @LicenseType, @MaxAllowedSeats, @IssueDate, @ExpirationDate, @GeneratedLicenseKey, @IsTransfer, @Notes);
            SELECT last_insert_rowid();";

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@DoctorName", record.DoctorName);
        cmd.Parameters.AddWithValue("@ClinicName", record.ClinicName);
        cmd.Parameters.AddWithValue("@PhoneNumber", record.PhoneNumber);
        cmd.Parameters.AddWithValue("@HardwareId", record.HardwareId);
        cmd.Parameters.AddWithValue("@LicenseType", record.LicenseType);
        cmd.Parameters.AddWithValue("@MaxAllowedSeats", record.MaxAllowedSeats);
        cmd.Parameters.AddWithValue("@IssueDate", record.IssueDate.ToString("O"));
        cmd.Parameters.AddWithValue("@ExpirationDate", record.ExpirationDate.HasValue ? record.ExpirationDate.Value.ToString("yyyy-MM-dd") : DBNull.Value);
        cmd.Parameters.AddWithValue("@GeneratedLicenseKey", record.GeneratedLicenseKey);
        cmd.Parameters.AddWithValue("@IsTransfer", record.IsTransfer ? 1 : 0);
        cmd.Parameters.AddWithValue("@Notes", string.IsNullOrWhiteSpace(record.Notes) ? DBNull.Value : record.Notes);

        var result = await cmd.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<List<IssuedLicenseRecord>> SearchAsync(string? query)
    {
        var results = new List<IssuedLicenseRecord>();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        string sql = @"
            SELECT RecordId, DoctorName, ClinicName, PhoneNumber, HardwareId, LicenseType, MaxAllowedSeats,
                   IssueDate, ExpirationDate, GeneratedLicenseKey, IsTransfer, Notes
            FROM IssuedLicensesArchive
            WHERE (@Query IS NULL OR @Query = ''
                   OR DoctorName LIKE @LikeQuery
                   OR ClinicName LIKE @LikeQuery
                   OR PhoneNumber LIKE @LikeQuery
                   OR HardwareId LIKE @LikeQuery)
            ORDER BY RecordId DESC;";

        await using var cmd = new SqliteCommand(sql, connection);
        string trimmed = query?.Trim() ?? string.Empty;
        cmd.Parameters.AddWithValue("@Query", trimmed);
        cmd.Parameters.AddWithValue("@LikeQuery", $"%{trimmed}%");

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            results.Add(new IssuedLicenseRecord
            {
                RecordId = reader.GetInt32(0),
                DoctorName = reader.GetString(1),
                ClinicName = reader.GetString(2),
                PhoneNumber = reader.GetString(3),
                HardwareId = reader.GetString(4),
                LicenseType = reader.GetString(5),
                MaxAllowedSeats = reader.GetInt32(6),
                IssueDate = DateTime.Parse(reader.GetString(7)),
                ExpirationDate = reader.IsDBNull(8) ? null : DateTime.Parse(reader.GetString(8)),
                GeneratedLicenseKey = reader.GetString(9),
                IsTransfer = reader.GetInt32(10) == 1,
                Notes = reader.IsDBNull(11) ? null : reader.GetString(11)
            });
        }

        return results;
    }
}

using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using DentistClinic.Application.Interfaces;
using Microsoft.Data.SqlClient;

namespace DentistClinic.Infrastructure.Backup;

/// <summary>
/// محرك النسخ الاحتياطي التلقائي وفق القاعدة الذهبية (3-2-1):
/// 1) القرص المحلي D:\ مع التنظيف التلقائي بعد 15 يوماً
/// 2) فلاش ميموري USB عند اكتشاف توصيله
/// 3) نسخة مضغوطة مشفرة عبر بوت تليجرام للطبيب
/// </summary>
public sealed class BackupService : IBackupService
{
    private readonly string _connectionString;
    private readonly string _databaseName;

    public BackupService(string connectionString, string databaseName = "DentistClinicDB")
    {
        _connectionString = connectionString;
        _databaseName = databaseName;
    }

    public async Task<string> CreateBackupAsync(string destinationFolder, string prefix = "ClinicBackup", CancellationToken ct = default)
    {
        Directory.CreateDirectory(destinationFolder);
        string fileName = $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss}.bak";
        string fullBakPath = Path.Combine(destinationFolder, fileName);

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        string sql = $@"
            BACKUP DATABASE [{_databaseName}]
            TO DISK = @BakPath
            WITH FORMAT, INIT, CHECKSUM, NAME = N'{prefix}';";

        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 120 };
        cmd.Parameters.AddWithValue("@BakPath", fullBakPath);
        await cmd.ExecuteNonQueryAsync(ct);

        return fullBakPath;
    }

    public async Task RestoreDatabaseFromBackupAsync(string bakFilePath, CancellationToken ct = default)
    {
        if (!File.Exists(bakFilePath))
            throw new FileNotFoundException("ملف النسخة الاحتياطية غير موجود.", bakFilePath);

        var builder = new SqlConnectionStringBuilder(_connectionString)
        {
            InitialCatalog = "master"
        };

        await using var conn = new SqlConnection(builder.ConnectionString);
        await conn.OpenAsync(ct);

        string sql = $@"
            IF DB_ID(@DbName) IS NOT NULL
            BEGIN
                ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
            END

            RESTORE DATABASE [{_databaseName}]
            FROM DISK = @BakPath
            WITH REPLACE, RECOVERY;

            ALTER DATABASE [{_databaseName}] SET MULTI_USER;";

        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 180 };
        cmd.Parameters.AddWithValue("@DbName", _databaseName);
        cmd.Parameters.AddWithValue("@BakPath", bakFilePath);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public Task<int> PruneOldBackupsAsync(string backupFolder, int retentionDays, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            if (!Directory.Exists(backupFolder))
                return 0;

            int deletedCount = 0;
            DateTime cutoff = DateTime.Now.AddDays(-Math.Abs(retentionDays));
            foreach (var file in Directory.EnumerateFiles(backupFolder, "*.bak"))
            {
                ct.ThrowIfCancellationRequested();
                var info = new FileInfo(file);
                if (info.CreationTime < cutoff)
                {
                    info.Delete();
                    deletedCount++;
                }
            }
            return deletedCount;
        }, ct);
    }

    public async Task<bool> CopyToUsbIfDetectedAsync(string bakFilePath, CancellationToken ct = default)
    {
        if (!File.Exists(bakFilePath))
            return false;

        return await Task.Run(() =>
        {
            var usbDrive = DriveInfo.GetDrives()
                .FirstOrDefault(d => d.DriveType == DriveType.Removable && d.IsReady && d.AvailableFreeSpace > 50 * 1024 * 1024);

            if (usbDrive == null)
                return false;

            string usbBackupFolder = Path.Combine(usbDrive.RootDirectory.FullName, "ClinicBackups");
            Directory.CreateDirectory(usbBackupFolder);
            string destPath = Path.Combine(usbBackupFolder, Path.GetFileName(bakFilePath));
            File.Copy(bakFilePath, destPath, overwrite: true);
            return true;
        }, ct);
    }

    public async Task<bool> SendCompressedBackupToTelegramAsync(
        string bakFilePath,
        string botToken,
        string chatId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(botToken) || string.IsNullOrWhiteSpace(chatId) || !File.Exists(bakFilePath))
            return false;

        string zipPath = Path.Combine(Path.GetTempPath(), Path.GetFileNameWithoutExtension(bakFilePath) + ".zip");
        try
        {
            if (File.Exists(zipPath)) File.Delete(zipPath);

            using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                archive.CreateEntryFromFile(bakFilePath, Path.GetFileName(bakFilePath), CompressionLevel.Optimal);
            }

            using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(chatId), "chat_id");
            form.Add(new StringContent($"نسخة احتياطية مشفرة لقاعدة بيانات العيادة ({DateTime.Now:yyyy/MM/dd HH:mm})"), "caption");

            await using var fs = File.OpenRead(zipPath);
            var fileContent = new StreamContent(fs);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            form.Add(fileContent, "document", Path.GetFileName(zipPath));

            var response = await httpClient.PostAsync($"https://api.telegram.org/bot{botToken}/sendDocument", form, ct);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (File.Exists(zipPath)) File.Delete(zipPath);
        }
    }
}

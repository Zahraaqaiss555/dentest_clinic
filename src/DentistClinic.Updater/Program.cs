using System.Diagnostics;
using System.IO.Compression;
using Microsoft.Data.SqlClient;

namespace DentistClinic.Updater;

/// <summary>
/// برنامج مساعد لتطبيق التحديثات عن بُعد بأمان:
/// 1) انتظار إغلاق برنامج العيادة
/// 2) أخذ نسخة احتياطية إجبارية PreUpdate_Backup.bak
/// 3) فك ضغط الملفات الجديدة مع عزل config.ini و ClinicMedia
/// 4) إعادة تشغيل برنامج العيادة تلقائياً
/// </summary>
internal static class Program
{
    private static readonly HashSet<string> ProtectedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "config.ini",
        "appsettings.json",
        "Updater.exe",
        "Updater.dll"
    };

    static int Main(string[] args)
    {
        if (args.Length < 4)
        {
            Console.WriteLine("Usage: Updater.exe <pid> <zipPath> <targetDir> <mainExe> [connectionString]");
            return 1;
        }

        int pid = int.Parse(args[0]);
        string zipPath = args[1];
        string targetDir = args[2];
        string mainExe = args[3];
        string? connStr = args.Length >= 5 ? args[4] : null;

        try
        {
            WaitForHostExit(pid);

            if (!string.IsNullOrWhiteSpace(connStr))
                CreateMandatoryPreUpdateBackup(connStr);

            ExtractUpdateExcludingProtected(zipPath, targetDir);

            if (File.Exists(zipPath))
                File.Delete(zipPath);

            Process.Start(new ProcessStartInfo(mainExe) { UseShellExecute = true });
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Update failed: {ex.Message}");
            return 2;
        }
    }

    private static void WaitForHostExit(int pid)
    {
        try
        {
            var proc = Process.GetProcessById(pid);
            if (!proc.HasExited)
                proc.WaitForExit(15000);
        }
        catch
        {
            // انتهت العملية بالفعل
        }
    }

    private static void CreateMandatoryPreUpdateBackup(string connectionString)
    {
        string backupDir = @"D:\ClinicData\Backups";
        Directory.CreateDirectory(backupDir);
        string bakPath = Path.Combine(backupDir, $"PreUpdate_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.bak");

        using var conn = new SqlConnection(connectionString);
        conn.Open();
        using var cmd = new SqlCommand(
            "BACKUP DATABASE [DentistClinicDB] TO DISK = @BakPath WITH FORMAT, INIT, CHECKSUM;", conn)
        {
            CommandTimeout = 120
        };
        cmd.Parameters.AddWithValue("@BakPath", bakPath);
        cmd.ExecuteNonQuery();
    }

    private static void ExtractUpdateExcludingProtected(string zipPath, string targetDir)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
                continue;

            if (ProtectedNames.Contains(entry.Name) ||
                entry.FullName.Contains("ClinicMedia", StringComparison.OrdinalIgnoreCase) ||
                entry.FullName.Contains("ClinicData", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string destPath = Path.Combine(targetDir, entry.FullName);
            string? dir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            entry.ExtractToFile(destPath, overwrite: true);
        }
    }
}

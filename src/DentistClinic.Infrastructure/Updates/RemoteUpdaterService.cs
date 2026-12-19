using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using DentistClinic.Application.DTOs;
using DentistClinic.Application.Interfaces;
using DentistClinic.Infrastructure.Network;

namespace DentistClinic.Infrastructure.Updates;

/// <summary>
/// خدمة التحديث عن بُعد: فحص version.json -> التحميل في %TEMP% -> فحص SHA256 -> تشغيل Updater.exe.
/// </summary>
public sealed class RemoteUpdaterService : IRemoteUpdaterService
{
    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(30) };

    public async Task<UpdateManifestDto?> CheckForUpdateAsync(string manifestUrl, string currentVersion, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(manifestUrl))
            return null;

        string json = await _httpClient.GetStringAsync(manifestUrl, ct);
        var manifest = JsonSerializer.Deserialize<UpdateManifestDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (manifest == null)
            return null;

        if (Version.TryParse(currentVersion, out var current) &&
            Version.TryParse(manifest.Version, out var latest) &&
            latest > current)
        {
            return manifest;
        }

        return null;
    }

    public async Task LaunchUpdateProcessAsync(UpdateManifestDto manifest, CancellationToken ct = default)
    {
        string tempZipPath = Path.Combine(Path.GetTempPath(), $"ClinicUpdate_{manifest.Version}.zip");
        byte[] packageBytes = await _httpClient.GetByteArrayAsync(manifest.DownloadUrl, ct);
        await File.WriteAllBytesAsync(tempZipPath, packageBytes, ct);

        if (!string.IsNullOrWhiteSpace(manifest.ChecksumSha256))
        {
            string actualHash = Convert.ToHexString(SHA256.HashData(packageBytes));
            if (!string.Equals(actualHash, manifest.ChecksumSha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(tempZipPath);
                throw new InvalidOperationException("فشل التحقق من سلامة ملف التحديث (SHA-256 Mismatch).");
            }
        }

        string appDir = AppContext.BaseDirectory;
        string updaterExe = Path.Combine(appDir, "Updater.exe");
        if (!File.Exists(updaterExe))
            throw new FileNotFoundException("ملف Updater.exe المساعد غير موجود بجانب البرنامج.", updaterExe);

        string connStr = ConnectionStringConfigManager.LoadOrCreateDefaultConnectionString();
        string mainExe = Process.GetCurrentProcess().MainModule?.FileName ?? Path.Combine(appDir, "DentistClinic.exe");
        int pid = Environment.ProcessId;

        var startInfo = new ProcessStartInfo
        {
            FileName = updaterExe,
            Arguments = $"\"{pid}\" \"{tempZipPath}\" \"{appDir.TrimEnd('\\')}\" \"{mainExe}\" \"{connStr}\"",
            UseShellExecute = true
        };

        Process.Start(startInfo);
        System.Windows.Application.Current?.Dispatcher.Invoke(() => System.Windows.Application.Current.Shutdown());
    }
}

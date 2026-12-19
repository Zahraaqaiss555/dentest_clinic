using System.Collections.Concurrent;
using System.IO;
using System.Windows.Media.Imaging;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Entities;
using DentistClinic.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DentistClinic.Infrastructure.Imaging;

/// <summary>
/// إدارة أرشيف الأشعة بطريقة التخزين النظيف (المسار فقط في SQL Server + مصغرات سريعة + تحميل بدون قفل الملف).
/// </summary>
public sealed class XRayStorageService : IXRayStorageService
{
    private readonly ClinicDbContext _dbContext;
    private string _baseMediaPath = @"D:\ClinicData\Media\";

    public XRayStorageService(ClinicDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PatientXray> SaveXrayAsync(
        int patientId,
        string sourceFilePath,
        string xrayType,
        int? toothNumber,
        string? doctorNotes,
        int userId,
        CancellationToken ct = default)
    {
        if (!File.Exists(sourceFilePath))
            throw new FileNotFoundException("ملف صورة الأشعة غير موجود.", sourceFilePath);

        var settings = await _dbContext.ClinicSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings != null && !string.IsNullOrWhiteSpace(settings.LocalMediaBasePath))
            _baseMediaPath = settings.LocalMediaBasePath;

        var patient = await _dbContext.Patients.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PatientId == patientId, ct)
            ?? throw new InvalidOperationException("المريض غير موجود.");

        string patientFolder = Path.Combine("Patients", patient.FileNumber, "XRays");
        string thumbsFolder = Path.Combine(patientFolder, "Thumbs");

        string fullPatientDir = Path.Combine(_baseMediaPath, patientFolder);
        string fullThumbsDir = Path.Combine(_baseMediaPath, thumbsFolder);
        Directory.CreateDirectory(fullPatientDir);
        Directory.CreateDirectory(fullThumbsDir);

        string ext = Path.GetExtension(sourceFilePath).ToLowerInvariant();
        string uniqueName = $"{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..6]}";
        string fullFileName = $"{uniqueName}{ext}";
        string thumbFileName = $"{uniqueName}_th.jpg";

        string relativeFull = Path.Combine(patientFolder, fullFileName);
        string relativeThumb = Path.Combine(thumbsFolder, thumbFileName);

        string destFull = Path.Combine(_baseMediaPath, relativeFull);
        string destThumb = Path.Combine(_baseMediaPath, relativeThumb);

        await Task.Run(() =>
        {
            File.Copy(sourceFilePath, destFull, overwrite: true);
            CreateThumbnail(destFull, destThumb, decodeWidth: 220);
        }, ct);

        var fileInfo = new FileInfo(destFull);
        var entity = new PatientXray
        {
            PatientId = patientId,
            ToothNumber = toothNumber,
            XrayType = xrayType,
            RelativeFilePath = relativeFull,
            ThumbnailPath = relativeThumb,
            FileExtension = ext,
            FileSizeBytes = fileInfo.Length,
            CaptureDate = DateTime.Now,
            DoctorNotes = doctorNotes,
            CreatedByUserId = userId,
            MachineName = Environment.MachineName
        };

        await _dbContext.PatientXrays.AddAsync(entity, ct);
        await _dbContext.SaveChangesAsync(ct);

        return entity;
    }

    public string ResolveDisplayPath(PatientXray xray, bool thumbnail)
    {
        string rel = thumbnail ? xray.ThumbnailPath : xray.RelativeFilePath;
        if (Directory.Exists(_baseMediaPath))
            return Path.Combine(_baseMediaPath, rel);

        // للأجهزة الفرعية في الشبكة المحلية: القراءة من مجلد المشاركة UNC
        var settings = _dbContext.ClinicSettings.AsNoTracking().FirstOrDefault();
        string unc = settings?.SharedMediaUncPath ?? @"\\RECEPTION-PC\ClinicMedia\";
        return Path.Combine(unc, rel);
    }

    private static void CreateThumbnail(string sourcePath, string targetThumbPath, int decodeWidth)
    {
        try
        {
            var bitmap = new BitmapImage();
            using (var stream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = decodeWidth;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
            }
            bitmap.Freeze();

            var encoder = new JpegBitmapEncoder { QualityLevel = 80 };
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var outStream = new FileStream(targetThumbPath, FileMode.Create, FileAccess.Write);
            encoder.Save(outStream);
        }
        catch
        {
            // في حال كانت الصيغة غير مدعومة (مثل DICOM خاص) ننسخها كما هي كاحتياط
            File.Copy(sourcePath, targetThumbPath, overwrite: true);
        }
    }
}

/// <summary>
/// أداة التحميل السريع بالخلفية مع ذاكرة كاش ذكية (RAM Cache) لضمان التكبير والتحريك بـ 60 FPS بدون تجميد الواجهة.
/// </summary>
public static class FastImageLoader
{
    private static readonly ConcurrentDictionary<string, BitmapSource> MemoryCache = new(StringComparer.OrdinalIgnoreCase);

    public static async Task<BitmapSource?> LoadXRayImageAsync(string fullFilePath, int? decodeWidth = null)
    {
        if (string.IsNullOrWhiteSpace(fullFilePath))
            return null;

        string cacheKey = $"{fullFilePath}|{decodeWidth?.ToString() ?? "FULL"}";
        if (MemoryCache.TryGetValue(cacheKey, out var cached))
            return cached;

        return await Task.Run(() =>
        {
            if (!File.Exists(fullFilePath))
                return null;

            var bitmap = new BitmapImage();
            using (var stream = new FileStream(fullFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad; // قراءة فورية في الذاكرة وفك قفل الملف مباشرة
                bitmap.StreamSource = stream;
                if (decodeWidth.HasValue)
                    bitmap.DecodePixelWidth = decodeWidth.Value;
                bitmap.EndInit();
            }
            bitmap.Freeze();

            if (MemoryCache.Count > 60)
                MemoryCache.Clear();

            MemoryCache[cacheKey] = bitmap;
            return (BitmapSource)bitmap;
        });
    }

    public static void ClearCache() => MemoryCache.Clear();
}

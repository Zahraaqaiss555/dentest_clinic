using System.Windows;
using DentistClinic.Application.Interfaces;
using DentistClinic.Application.Services;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;
using DentistClinic.Infrastructure.Backup;
using DentistClinic.Infrastructure.Data;
using DentistClinic.Infrastructure.Finance;
using DentistClinic.Infrastructure.Imaging;
using DentistClinic.Infrastructure.Licensing;
using DentistClinic.Infrastructure.Migration;
using DentistClinic.Infrastructure.Network;
using DentistClinic.Infrastructure.Printing;
using DentistClinic.Infrastructure.Security;
using DentistClinic.Infrastructure.Updates;
using DentistClinic.WpfUI.ViewModels;
using DentistClinic.WpfUI.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentistClinic.WpfUI;

public partial class App : System.Windows.Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string connString = ConnectionStringConfigManager.LoadOrCreateDefaultConnectionString();
        Services = BuildProvider(connString);

        // 1. فحص الاتصال بالسيرفر والترقية التراكمية التلقائية للجداول (__DBVersion)
        await EnsureDatabaseAndMigrationsAsync();

        // 2. تسجيل دخول المستخدم (المانجر / الطبيب / السكرتارية)
        var authService = Services.GetRequiredService<IAuthenticationService>();
        var session = Services.GetRequiredService<IUserSessionService>();
        var loginWindow = new LoginWindow(authService);
        if (loginWindow.ShowDialog() != true || loginWindow.AuthenticatedUser == null)
        {
            Shutdown();
            return;
        }
        session.SetCurrentUser(loginWindow.AuthenticatedUser);

        // 3. فحص الترخيص الصامت (< 15ms) وحماية الفترة التجريبية (30 يوماً)
        var licenseService = Services.GetRequiredService<ILicenseService>();
        var licenseResult = await licenseService.ValidateStartupLicenseAsync();

        // 4. تشغيل خدمة اكتشاف السيرفر عبر UDP والمزامنة اللحظية عبر SignalR
        var discovery = Services.GetRequiredService<INetworkDiscoveryService>();
        discovery.StartServerListener(Environment.MachineName);

        var syncService = Services.GetRequiredService<IRealTimeSyncService>();
        _ = Task.Run(async () =>
        {
            try { await syncService.StartServerHubAsync(); }
            catch { /* قد يكون الجهاز فرعياً فيتصل بالسيرفر الرئيسي */ }
        });

        var mainVm = Services.GetRequiredService<MainViewModel>();
        mainVm.RefreshCurrentUserDisplay();
        mainVm.ApplyLicenseResult(licenseResult);
        await mainVm.InitializeAllDataAsync();

        var mainWindow = new MainWindow(mainVm);
        mainWindow.Show();

        // 5. فحص وجود مسودات جلسات طبية غير محفوظة بعد انقطاع الكهرباء المفاجئ
        await CheckUnrecoveredDraftsAsync(mainWindow);

        if (licenseResult.IsReadOnlyMode)
        {
            var lockWindow = new LicenseActivationWindow(licenseService, licenseResult) { Owner = mainWindow };
            lockWindow.ShowDialog();
            var recheck = await licenseService.ValidateStartupLicenseAsync();
            mainVm.ApplyLicenseResult(recheck);
        }
    }

    private static async Task EnsureDatabaseAndMigrationsAsync()
    {
        try
        {
            var migrator = Services.GetRequiredService<IDatabaseMigrator>();
            await migrator.ApplyPendingMigrationsAsync();
        }
        catch
        {
            var discovery = Services.GetRequiredService<INetworkDiscoveryService>();
            var recovery = new ServerRecoveryWindow(discovery);
            if (recovery.ShowDialog() == true)
            {
                string updatedConn = ConnectionStringConfigManager.LoadOrCreateDefaultConnectionString();
                Services = BuildProvider(updatedConn);
                try
                {
                    var migrator = Services.GetRequiredService<IDatabaseMigrator>();
                    await migrator.ApplyPendingMigrationsAsync();
                }
                catch
                {
                    // الاستمرار في الوضع التجريبي المحلي إذا تعذر الوصول لخادم SQL
                }
            }
        }
    }

    private static async Task CheckUnrecoveredDraftsAsync(Window owner)
    {
        try
        {
            var fin = Services.GetRequiredService<ClinicFinancialService>();
            var drafts = await fin.GetUnrecoveredDraftsAsync();
            if (drafts.Count > 0)
            {
                var latest = drafts[0];
                var ans = MessageBox.Show(
                    owner,
                    $"توجد مسودة جلسة طبية غير مكتملة بسبب إغلاق مفاجئ بتاريخ {latest.LastAutoSaved:yyyy/MM/dd hh:mm tt}:\n\n{latest.DraftContent}\n\nهل تود وضع علامة تمت الاستعادة عليها؟",
                    "استعادة مسودة بعد انقطاع الكهرباء",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (ans == MessageBoxResult.Yes)
                    await fin.MarkDraftRecoveredAsync(latest.DraftId);
            }
        }
        catch
        {
            // تجاهل عند العمل بدون قاعدة بيانات
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        try
        {
            var backup = Services.GetService<IBackupService>();
            var db = Services.GetService<ClinicDbContext>();
            if (backup != null)
            {
                var settings = db != null ? await db.ClinicSettings.AsNoTracking().FirstOrDefaultAsync() : null;
                string backupDir = settings?.LocalBackupPath ?? @"D:\ClinicData\Backups\";
                int retentionDays = settings?.RetentionDays ?? 15;

                if (settings?.AutoBackupOnClose ?? true)
                {
                    string bakPath = await backup.CreateBackupAsync(backupDir, "AutoCloseBackup");
                    await backup.PruneOldBackupsAsync(backupDir, retentionDays);
                    await backup.CopyToUsbIfDetectedAsync(bakPath);

                    if (!string.IsNullOrWhiteSpace(settings?.TelegramBackupToken) &&
                        !string.IsNullOrWhiteSpace(settings?.TelegramChatId))
                    {
                        await backup.SendCompressedBackupToTelegramAsync(
                            bakPath, settings.TelegramBackupToken, settings.TelegramChatId);
                    }
                }
            }
        }
        catch
        {
            // عدم إعاقة إغلاق النظام إذا لم يكن خادم SQL متاحاً وقتها
        }
        base.OnExit(e);
    }

    private static IServiceProvider BuildProvider(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddDbContext<ClinicDbContext>(opts => opts.UseSqlServer(connectionString));

        services.AddSingleton<IHwidProvider, HwidProvider>();
        services.AddSingleton<IUserSessionService, UserSessionService>();
        services.AddSingleton<IDoctorCompensationService, DoctorCompensationService>();
        services.AddSingleton<IInstallmentAgingService, InstallmentAgingService>();
        services.AddSingleton<IWhatsAppReminderService, WhatsAppReminderService>();
        services.AddSingleton<IReceiptPrinterService, ReceiptPrinterService>();
        services.AddSingleton<INetworkDiscoveryService, UdpNetworkDiscoveryService>();
        services.AddSingleton<IRealTimeSyncService, SignalRRealTimeSyncService>();
        services.AddSingleton<IRemoteUpdaterService, RemoteUpdaterService>();

        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddScoped<ILicenseService, ClinicLicenseService>();
        services.AddScoped<IXRayStorageService, XRayStorageService>();
        services.AddScoped<IBackupService>(_ => new BackupService(connectionString));
        services.AddScoped<IDatabaseMigrator>(_ => new IncrementalDatabaseMigrator(connectionString));
        services.AddScoped<IDataMigrationService>(sp => new ExcelDataMigrationService(
            sp.GetRequiredService<ClinicDbContext>(),
            sp.GetRequiredService<IBackupService>(),
            connectionString));
        services.AddScoped(sp => new ClinicFinancialService(
            sp.GetRequiredService<ClinicDbContext>(),
            connectionString));

        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<PatientsViewModel>();
        services.AddSingleton<AppointmentsViewModel>();
        services.AddSingleton<ClinicViewModel>();
        services.AddSingleton<BillingViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainViewModel>();

        return services.BuildServiceProvider();
    }
}

using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DentistClinic.Application.DTOs;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;
using DentistClinic.Infrastructure.Data;
using DentistClinic.WpfUI.Views;
using Microsoft.EntityFrameworkCore;

namespace DentistClinic.WpfUI.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly IUserSessionService _sessionService;
    private readonly IAuthenticationService _authService;

    [ObservableProperty] private object? _currentViewModel;
    [ObservableProperty] private string _globalSearchQuery = string.Empty;
    [ObservableProperty] private string _licenseBannerText = string.Empty;
    [ObservableProperty] private bool _isReadOnlyMode;
    [ObservableProperty] private string _currentUserDisplay = "د. أحمد العلي (مدير)";
    [ObservableProperty] private string _activeSection = "Dashboard";
    [ObservableProperty] private bool _canAccessSettings = true;
    [ObservableProperty] private bool _canViewFullFinancials = true;

    public DashboardViewModel DashboardVm { get; }
    public PatientsViewModel PatientsVm { get; }
    public AppointmentsViewModel AppointmentsVm { get; }
    public ClinicViewModel ClinicVm { get; }
    public BillingViewModel BillingVm { get; }
    public SettingsViewModel SettingsVm { get; }

    public MainViewModel(
        IUserSessionService sessionService,
        IAuthenticationService authService,
        DashboardViewModel dashboardVm,
        PatientsViewModel patientsVm,
        AppointmentsViewModel appointmentsVm,
        ClinicViewModel clinicVm,
        BillingViewModel billingVm,
        SettingsViewModel settingsVm)
    {
        _sessionService = sessionService;
        _authService = authService;
        DashboardVm = dashboardVm;
        PatientsVm = patientsVm;
        AppointmentsVm = appointmentsVm;
        ClinicVm = clinicVm;
        BillingVm = billingVm;
        SettingsVm = settingsVm;
        CurrentViewModel = DashboardVm;
    }

    public void RefreshCurrentUserDisplay()
    {
        var user = _sessionService.CurrentUser;
        if (user == null) return;

        string roleAr = user.Role switch
        {
            UserRole.Manager => "مدير / مانجر",
            UserRole.Doctor => "طبيب",
            _ => "سكرتارية"
        };
        CurrentUserDisplay = $"{user.FullName} ({roleAr})";
        CanAccessSettings = _sessionService.CanManageSettingsAndBackups();
        CanViewFullFinancials = _sessionService.CanViewFullFinancialReports();
        PatientsVm.RefreshPermissions();
        ClinicVm.RefreshPermissions();
        BillingVm.RefreshPermissions();
    }

    public void ApplyLicenseResult(LicenseValidationResult result)
    {
        IsReadOnlyMode = result.IsReadOnlyMode;
        LicenseBannerText = result.Message;
        SettingsVm.HardwareId = result.HardwareId;
        SettingsVm.LicenseStatusText = result.Message;
        PatientsVm.IsReadOnlyMode = result.IsReadOnlyMode;
        AppointmentsVm.IsReadOnlyMode = result.IsReadOnlyMode;
        BillingVm.IsReadOnlyMode = result.IsReadOnlyMode;
    }

    public async Task InitializeAllDataAsync()
    {
        await DashboardVm.LoadFromDatabaseAsync();
        await PatientsVm.LoadFromDatabaseAsync();
        await AppointmentsVm.LoadFromDatabaseAsync();
        await ClinicVm.LoadFromDatabaseAsync();
        await BillingVm.LoadFromDatabaseAsync();
        await SettingsVm.LoadFromDatabaseAsync();
    }

    [RelayCommand]
    private void Navigate(string section)
    {
        if (section == "Settings" && !_sessionService.CanManageSettingsAndBackups())
        {
            MessageBox.Show("صلاحية الإعدادات والنسخ الاحتياطي محصورة بالمدير (Manager) فقط.", "تقييد الصلاحيات");
            return;
        }

        ActiveSection = section;
        CurrentViewModel = section switch
        {
            "Dashboard" => DashboardVm,
            "Patients" => PatientsVm,
            "Appointments" => AppointmentsVm,
            "Clinic" => ClinicVm,
            "Billing" => BillingVm,
            "Settings" => SettingsVm,
            _ => DashboardVm
        };
    }

    [RelayCommand]
    private void ExecuteGlobalSearch()
    {
        if (string.IsNullOrWhiteSpace(GlobalSearchQuery)) return;
        PatientsVm.SearchText = GlobalSearchQuery;
        Navigate("Patients");
    }

    [RelayCommand]
    private void SwitchUser()
    {
        var login = new LoginWindow(_authService);
        if (login.ShowDialog() == true && login.AuthenticatedUser != null)
        {
            _sessionService.SetCurrentUser(login.AuthenticatedUser);
            RefreshCurrentUserDisplay();
            Navigate("Dashboard");
        }
    }
}

public sealed partial class DashboardViewModel : ObservableObject
{
    private readonly ClinicDbContext _dbContext;
    private readonly IRealTimeSyncService _syncService;

    [ObservableProperty] private DashboardStatsDto _stats = new()
    {
        TodayPatientsCount = 24,
        ActiveDoctorsCount = 4,
        UpcomingAppointmentsCount = 12,
        TodayRevenue = 450000m,
        LowStockItemsCount = 2
    };

    [ObservableProperty] private LiveQueueItemDto? _activePatient;
    [ObservableProperty] private string _activePatientName = "أحمد علي";
    [ObservableProperty] private int _selectedToothNumber = 16;
    [ObservableProperty] private string _selectedToothSummary = "السن 16: حشوة كمبوزيت (مكتمل)";

    public ObservableCollection<LiveQueueItemDto> LiveQueue { get; } =
    [
        new() { AppointmentId = 1, PatientId = 1042, PatientName = "أحمد علي حسين", AppointmentTimeText = "12:30 م", DoctorName = "د. أحمد العلي", ProcedureType = "حشوة تجميلية", Status = AppointmentStatus.WithDoctor, HasCriticalMedicalAlert = true },
        new() { AppointmentId = 2, PatientId = 1043, PatientName = "سارة أحمد محمود", AppointmentTimeText = "01:00 م", DoctorName = "د. سارة كريم", ProcedureType = "علاج عصب", Status = AppointmentStatus.Waiting },
        new() { AppointmentId = 3, PatientId = 1044, PatientName = "حسن كريم علوان", AppointmentTimeText = "01:30 م", DoctorName = "د. علي هادي", ProcedureType = "تقويم أسنان", Status = AppointmentStatus.Waiting },
        new() { AppointmentId = 4, PatientId = 1045, PatientName = "هدى جاسم", AppointmentTimeText = "02:00 م", DoctorName = "د. أحمد العلي", ProcedureType = "كشف جديد", Status = AppointmentStatus.Booked }
    ];

    public ObservableCollection<ToothTreatment> ActivePatientTeeth { get; } =
    [
        new() { ToothNumber = 16, SurfacesAffected = "MOD", ToothStatus = ToothStatus.CrownOrImplant, Diagnosis = "تاج زيركون", ProcedureDone = "تثبيت تاج نهائي", Cost = 150000 },
        new() { ToothNumber = 14, SurfacesAffected = "O", ToothStatus = ToothStatus.Completed, Diagnosis = "تسوس متوسط", ProcedureDone = "حشوة ضوئية", Cost = 50000 },
        new() { ToothNumber = 24, SurfacesAffected = "MO", ToothStatus = ToothStatus.InProgress, Diagnosis = "التهاب عصب", ProcedureDone = "جلسة سحب عصب أولى", Cost = 120000 },
        new() { ToothNumber = 36, SurfacesAffected = "OD", ToothStatus = ToothStatus.Decay, Diagnosis = "تسوس عميق", ProcedureDone = "يحتاج حشوة أو عصب", Cost = 75000 },
        new() { ToothNumber = 48, ToothStatus = ToothStatus.Extracted, Diagnosis = "ضرس عقل مطمور", ProcedureDone = "قلع جراحي", Cost = 100000 }
    ];

    public DashboardViewModel(ClinicDbContext dbContext, IRealTimeSyncService syncService)
    {
        _dbContext = dbContext;
        _syncService = syncService;
        ActivePatient = LiveQueue.FirstOrDefault();

        _syncService.QueueStatusChanged += (appointmentId, newStatus) =>
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                var item = LiveQueue.FirstOrDefault(x => x.AppointmentId == appointmentId);
                if (item != null) item.Status = newStatus;
            });
        };
    }

    public async Task LoadFromDatabaseAsync()
    {
        try
        {
            if (!await _dbContext.Database.CanConnectAsync()) return;

            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);

            var todayAppts = await _dbContext.Appointments
                .Include(a => a.Patient)
                .Include(a => a.Doctor)
                .Where(a => a.AppointmentDateTime >= today && a.AppointmentDateTime < tomorrow)
                .OrderBy(a => a.AppointmentDateTime)
                .AsNoTracking()
                .ToListAsync();

            if (todayAppts.Count > 0)
            {
                LiveQueue.Clear();
                foreach (var a in todayAppts)
                {
                    LiveQueue.Add(new LiveQueueItemDto
                    {
                        AppointmentId = a.AppointmentId,
                        PatientId = a.PatientId,
                        PatientName = a.Patient?.FullName ?? a.Notes ?? "مراجع",
                        AppointmentTimeText = a.AppointmentDateTime.ToString("hh:mm tt"),
                        DoctorName = a.Doctor?.FullName ?? "الطبيب المناوب",
                        ProcedureType = a.ProcedureType ?? "كشف",
                        Status = a.Status,
                        HasCriticalMedicalAlert = a.Patient?.HasCriticalMedicalAlert ?? false
                    });
                }
                ActivePatient = LiveQueue.FirstOrDefault();
                if (ActivePatient != null)
                {
                    ActivePatientName = ActivePatient.PatientName;
                    await LoadActivePatientTeethAsync(ActivePatient.PatientId);
                }
            }

            int activeDoctors = await _dbContext.Doctors.CountAsync(d => d.IsActive);
            decimal todayRev = await _dbContext.BillingPayments
                .Where(p => p.PaymentDate >= today && p.PaymentDate < tomorrow)
                .SumAsync(p => (decimal?)p.AmountPaid) ?? 0m;
            int lowStock = await _dbContext.InventoryItems
                .CountAsync(i => i.CurrentQuantity <= i.MinimumAlertThreshold);

            Stats = new DashboardStatsDto
            {
                TodayPatientsCount = todayAppts.Count,
                ActiveDoctorsCount = activeDoctors,
                UpcomingAppointmentsCount = todayAppts.Count(a => a.Status is AppointmentStatus.Booked or AppointmentStatus.Waiting),
                TodayRevenue = todayRev,
                LowStockItemsCount = lowStock
            };
        }
        catch
        {
            // الاحتفاظ بالبيانات الافتراضية عند عدم وجود اتصال SQL
        }
    }

    public async Task LoadActivePatientTeethAsync(int patientId)
    {
        try
        {
            var teeth = await _dbContext.ToothTreatments
                .Where(t => t.PatientId == patientId)
                .AsNoTracking()
                .ToListAsync();
            ActivePatientTeeth.Clear();
            foreach (var t in teeth) ActivePatientTeeth.Add(t);
        }
        catch
        {
            // تجاهل عند العمل بدون قاعدة بيانات
        }
    }

    [RelayCommand]
    private async Task CycleQueueStatusAsync(LiveQueueItemDto? item)
    {
        if (item == null) return;
        item.Status = item.Status switch
        {
            AppointmentStatus.Booked => AppointmentStatus.Waiting,
            AppointmentStatus.Waiting => AppointmentStatus.WithDoctor,
            AppointmentStatus.WithDoctor => AppointmentStatus.Completed,
            _ => AppointmentStatus.Waiting
        };

        if (item.Status == AppointmentStatus.WithDoctor)
        {
            ActivePatient = item;
            ActivePatientName = item.PatientName;
            await LoadActivePatientTeethAsync(item.PatientId);
        }

        try
        {
            var entity = await _dbContext.Appointments.FirstOrDefaultAsync(a => a.AppointmentId == item.AppointmentId);
            if (entity != null)
            {
                entity.Status = item.Status;
                await _dbContext.SaveChangesAsync();
            }
            await _syncService.BroadcastQueueChangeAsync(item.AppointmentId, item.Status);
        }
        catch
        {
            // تجاهل في وضع المعاينة بدون قاعدة بيانات
        }
    }

    [RelayCommand]
    private async Task SelectNextWaitingPatientAsync()
    {
        if (LiveQueue.Count == 0) return;
        int idx = ActivePatient != null ? LiveQueue.IndexOf(ActivePatient) : -1;
        ActivePatient = LiveQueue[(idx + 1) % LiveQueue.Count];
        ActivePatientName = ActivePatient.PatientName;
        await LoadActivePatientTeethAsync(ActivePatient.PatientId);
    }

    [RelayCommand]
    private async Task SelectPreviousWaitingPatientAsync()
    {
        if (LiveQueue.Count == 0) return;
        int idx = ActivePatient != null ? LiveQueue.IndexOf(ActivePatient) : 0;
        ActivePatient = LiveQueue[(idx - 1 + LiveQueue.Count) % LiveQueue.Count];
        ActivePatientName = ActivePatient.PatientName;
        await LoadActivePatientTeethAsync(ActivePatient.PatientId);
    }
}

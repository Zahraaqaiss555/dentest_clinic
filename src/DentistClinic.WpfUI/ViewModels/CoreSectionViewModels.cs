using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DentistClinic.Application.DTOs;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;
using DentistClinic.Infrastructure.Data;
using DentistClinic.Infrastructure.Finance;
using DentistClinic.WpfUI.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace DentistClinic.WpfUI.ViewModels;

public sealed partial class PatientsViewModel : ObservableObject
{
    private readonly ClinicDbContext _dbContext;
    private readonly IXRayStorageService _xrayService;
    private readonly IUserSessionService _sessionService;
    private readonly IDoctorCompensationService _compensationService;
    private readonly ClinicFinancialService _financialService;
    private readonly List<Patient> _allPatientsCache = [];

    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private Patient? _selectedPatient;
    [ObservableProperty] private decimal _selectedTotalCost = 600000m;
    [ObservableProperty] private decimal _selectedPaidAmount = 450000m;
    [ObservableProperty] private decimal _selectedRemainingAmount = 150000m;
    [ObservableProperty] private string _lastClinicalNote = "جلسة علاج عصب - السن 24 - مراجعة الأسبوع القادم";
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isReadOnlyMode;
    [ObservableProperty] private bool _canModifyMedical = true;
    [ObservableProperty] private bool _canSoftDelete = true;

    public ObservableCollection<Patient> Patients { get; } =
    [
        new() { PatientId = 1042, FileNumber = "1042", FullName = "أحمد علي حسين", PhoneNumber = "07701234567", Gender = "ذكر", DateOfBirth = new DateTime(1994, 5, 1), HasHypertension = true, AllergiesSummary = "حساسية البنسلين", MedicalAlertNotes = "تنبيه طبي: يعاني من ارتفاع ضغط الدم وحساسية البنسلين" },
        new() { PatientId = 1043, FileNumber = "1043", FullName = "سارة أحمد محمود", PhoneNumber = "07719876543", Gender = "أنثى", DateOfBirth = new DateTime(2001, 2, 10), HasDiabetes = true, MedicalAlertNotes = "سكري" },
        new() { PatientId = 1044, FileNumber = "1044", FullName = "حسن كريم علوان", PhoneNumber = "07801122334", Gender = "ذكر", DateOfBirth = new DateTime(1989, 11, 20) }
    ];

    public ObservableCollection<ToothTreatment> SelectedPatientTeeth { get; } = [];
    public ObservableCollection<PatientXray> SelectedPatientXrays { get; } = [];
    public ObservableCollection<LegacyArchive> SelectedLegacyArchives { get; } = [];

    public PatientsViewModel(
        ClinicDbContext dbContext,
        IXRayStorageService xrayService,
        IUserSessionService sessionService,
        IDoctorCompensationService compensationService,
        ClinicFinancialService financialService)
    {
        _dbContext = dbContext;
        _xrayService = xrayService;
        _sessionService = sessionService;
        _compensationService = compensationService;
        _financialService = financialService;
        _allPatientsCache.AddRange(Patients);
        SelectedPatient = Patients.FirstOrDefault();
        RefreshPermissions();
    }

    public void RefreshPermissions()
    {
        CanModifyMedical = _sessionService.CanEditMedicalRecords();
        CanSoftDelete = _sessionService.CanSoftDeleteOrRestore();
    }

    public async Task LoadFromDatabaseAsync()
    {
        try
        {
            if (!await _dbContext.Database.CanConnectAsync()) return;
            var dbPatients = await _dbContext.Patients
                .AsNoTracking()
                .OrderByDescending(p => p.PatientId)
                .ToListAsync();

            if (dbPatients.Count > 0)
            {
                _allPatientsCache.Clear();
                _allPatientsCache.AddRange(dbPatients);
                ApplyInstantFilter();
                SelectedPatient = Patients.FirstOrDefault();
            }
        }
        catch
        {
            // الاحتفاظ بالبيانات الافتراضية في وضع المعاينة
        }
    }

    partial void OnSearchTextChanged(string value) => ApplyInstantFilter();

    private void ApplyInstantFilter()
    {
        string q = SearchText?.Trim() ?? string.Empty;
        Patients.Clear();
        var filtered = string.IsNullOrEmpty(q)
            ? _allPatientsCache
            : _allPatientsCache.Where(p =>
                p.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.PhoneNumber.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.FileNumber.Contains(q, StringComparison.OrdinalIgnoreCase));

        foreach (var p in filtered) Patients.Add(p);
    }

    async partial void OnSelectedPatientChanged(Patient? value)
    {
        if (value == null) return;
        SelectedLegacyArchives.Clear();
        SelectedPatientXrays.Clear();
        SelectedPatientTeeth.Clear();

        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                var xrays = await _dbContext.PatientXrays.AsNoTracking()
                    .Where(x => x.PatientId == value.PatientId)
                    .OrderByDescending(x => x.CaptureDate)
                    .ToListAsync();
                foreach (var x in xrays) SelectedPatientXrays.Add(x);

                var teeth = await _dbContext.ToothTreatments.AsNoTracking()
                    .Where(t => t.PatientId == value.PatientId)
                    .OrderByDescending(t => t.TreatmentDate)
                    .ToListAsync();
                foreach (var t in teeth) SelectedPatientTeeth.Add(t);

                var archives = await _dbContext.LegacyArchives.AsNoTracking()
                    .Where(a => a.PatientId == value.PatientId)
                    .ToListAsync();
                foreach (var a in archives) SelectedLegacyArchives.Add(a);

                var plans = await _dbContext.TreatmentPlans.AsNoTracking()
                    .Where(tp => tp.PatientId == value.PatientId)
                    .ToListAsync();
                SelectedTotalCost = plans.Sum(tp => tp.TotalAmount);
                SelectedPaidAmount = plans.Sum(tp => tp.PaidAmount);
                SelectedRemainingAmount = SelectedTotalCost - SelectedPaidAmount;

                var latestTx = teeth.FirstOrDefault();
                if (latestTx != null)
                    LastClinicalNote = $"السن {latestTx.ToothNumber}: {latestTx.ProcedureDone} — {latestTx.NextSessionPlan ?? latestTx.Diagnosis}";
                return;
            }
        }
        catch
        {
            // استكمال الوضع المحلي إذا لم يتصل SQL
        }

        if (value.IsMigratedFromLegacy)
        {
            SelectedLegacyArchives.Add(new LegacyArchive
            {
                ArchiveTitle = "أرشيف النظام السابق",
                LegacyDetailsJson = "{\"العلاج_السابق\":\"حشوة ضرس فوق يمين (2024)\"}",
                OriginalDate = new DateTime(2024, 6, 15)
            });
        }
    }

    [RelayCommand]
    private async Task AddNewPatientAsync()
    {
        if (IsReadOnlyMode)
        {
            MessageBox.Show("البرنامج في وضع القراءة فقط. يرجى التفعيل لإضافة مرضى جدد.", "الترخيص");
            return;
        }

        string nextFileNo = (_allPatientsCache.Count + 1045).ToString();
        var editor = new PatientEditorWindow(suggestedFileNumber: nextFileNo);
        if (editor.ShowDialog() != true) return;

        var newPatient = editor.PatientResult;
        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                await _dbContext.Patients.AddAsync(newPatient);
                await _dbContext.SaveChangesAsync();
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"تم الحفظ محلياً (ملاحظة القاعدة: {ex.Message})";
        }

        _allPatientsCache.Insert(0, newPatient);
        ApplyInstantFilter();
        SelectedPatient = newPatient;
        StatusMessage = $"تمت إضافة ملف المريض ({newPatient.FullName}) بنجاح.";
    }

    [RelayCommand]
    private async Task OpenToothSessionAsync(int toothNumber)
    {
        if (SelectedPatient == null) return;
        if (IsReadOnlyMode || !CanModifyMedical)
        {
            MessageBox.Show("تعديل مخطط الأسنان وتوثيق الجلسات مخصص للطبيب أو المدير في نسخة مفعلة.", "صلاحيات");
            return;
        }

        List<Doctor> doctors;
        try
        {
            doctors = await _dbContext.Database.CanConnectAsync()
                ? await _dbContext.Doctors.Include(d => d.ProcedureRates).AsNoTracking().ToListAsync()
                : [new Doctor { DoctorId = 1, FullName = "د. أحمد العلي", DefaultCommissionPercentage = 45, DeductLabCostBeforeCommission = true }];
        }
        catch
        {
            doctors = [new Doctor { DoctorId = 1, FullName = "د. أحمد العلي", DefaultCommissionPercentage = 45, DeductLabCostBeforeCommission = true }];
        }

        var dlg = new ToothSessionWindow(
            SelectedPatient.PatientId,
            toothNumber,
            "O",
            doctors,
            _compensationService,
            _financialService);

        if (dlg.ShowDialog() != true || dlg.TreatmentResult == null) return;

        var tx = dlg.TreatmentResult;
        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                await _dbContext.ToothTreatments.AddAsync(tx);
                await _dbContext.SaveChangesAsync();
            }
        }
        catch
        {
            // الاحتفاظ به في القائمة الحية
        }

        SelectedPatientTeeth.Insert(0, tx);
        LastClinicalNote = $"السن {tx.ToothNumber}: {tx.ProcedureDone} ({tx.Cost:N0} د.ع)";
        StatusMessage = $"تم توثيق جلسة السن {tx.ToothNumber} وحساب أتعاب الطبيب ({tx.DoctorCommissionEarned:N0} د.ع).";
    }

    [RelayCommand]
    private async Task AddXRayImageAsync()
    {
        if (SelectedPatient == null || IsReadOnlyMode) return;
        var dlg = new OpenFileDialog
        {
            Title = "اختيار صورة أشعة للمريض (تُحفظ بالمسار فقط بدون تضخيم قاعدة البيانات)",
            Filter = "صور الأشعة|*.jpg;*.jpeg;*.png;*.bmp;*.dcm|كل الملفات|*.*"
        };

        if (dlg.ShowDialog() != true) return;

        try
        {
            int userId = _sessionService.CurrentUser?.UserId ?? 1;
            var saved = await _xrayService.SaveXrayAsync(SelectedPatient.PatientId, dlg.FileName, "بانوراما OPG", null, "تم الإدراج بنجاح", userId);
            SelectedPatientXrays.Add(saved);
            StatusMessage = "تم حفظ صورة الأشعة بالمسار الخارجي وتوليد النسخة المصغرة بنجاح.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"تعذر إدراج الأشعة: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task SoftDeletePatientAsync(Patient? patient)
    {
        if (patient == null || IsReadOnlyMode) return;
        if (!_sessionService.CanSoftDeleteOrRestore())
        {
            MessageBox.Show("صلاحية الحذف الناعم مخصصة للطبيب أو المانجر فقط.", "تنبيه الصلاحيات");
            return;
        }

        try
        {
            if (await _dbContext.Database.CanConnectAsync())
                await _financialService.SoftDeletePatientAsync(patient.PatientId, _sessionService.CurrentUser?.UserId ?? 1);
        }
        catch
        {
            // استكمال الحذف الناعم في الذاكرة
        }

        patient.IsDeleted = true;
        patient.DeletedAt = DateTime.Now;
        _allPatientsCache.Remove(patient);
        Patients.Remove(patient);
        StatusMessage = $"تم نقل ملف ({patient.FullName}) إلى سلة المحذوفات مع توثيق Audit Log.";
    }
}

public sealed partial class AppointmentsViewModel : ObservableObject
{
    private readonly ClinicDbContext _dbContext;
    private readonly IWhatsAppReminderService _whatsAppService;
    private readonly IRealTimeSyncService _syncService;

    [ObservableProperty] private DateTime _selectedDate = DateTime.Today;
    [ObservableProperty] private Appointment? _selectedAppointment;
    [ObservableProperty] private string _clinicName = "عيادتي لطب الأسنان";
    [ObservableProperty] private bool _isReadOnlyMode;
    [ObservableProperty] private string _conflictWarning = string.Empty;

    public ObservableCollection<Appointment> TodayAppointments { get; } =
    [
        new() { AppointmentId = 1, PatientId = 1043, AppointmentDateTime = DateTime.Today.AddHours(9), ProcedureType = "علاج عصب", Status = AppointmentStatus.Completed, Notes = "سارة أحمد محمود" },
        new() { AppointmentId = 2, PatientId = 1044, AppointmentDateTime = DateTime.Today.AddHours(10.5), ProcedureType = "تقويم أسنان", Status = AppointmentStatus.WithDoctor, Notes = "حسن كريم علوان" },
        new() { AppointmentId = 3, PatientId = 1042, AppointmentDateTime = DateTime.Today.AddHours(12), ProcedureType = "حشوة تجميلية", Status = AppointmentStatus.Waiting, Notes = "أحمد علي حسين" },
        new() { AppointmentId = 4, PatientId = 1045, AppointmentDateTime = DateTime.Today.AddHours(13), ProcedureType = "كشف جديد", Status = AppointmentStatus.Booked, Notes = "هدى جاسم" }
    ];

    public AppointmentsViewModel(
        ClinicDbContext dbContext,
        IWhatsAppReminderService whatsAppService,
        IRealTimeSyncService syncService)
    {
        _dbContext = dbContext;
        _whatsAppService = whatsAppService;
        _syncService = syncService;
        SelectedAppointment = TodayAppointments.FirstOrDefault();
    }

    async partial void OnSelectedDateChanged(DateTime value) => await LoadFromDatabaseAsync();

    public async Task LoadFromDatabaseAsync()
    {
        try
        {
            if (!await _dbContext.Database.CanConnectAsync()) return;

            DateTime start = SelectedDate.Date;
            DateTime end = start.AddDays(1);
            var list = await _dbContext.Appointments
                .Include(a => a.Patient)
                .Include(a => a.Doctor)
                .Include(a => a.Room)
                .Where(a => a.AppointmentDateTime >= start && a.AppointmentDateTime < end)
                .OrderBy(a => a.AppointmentDateTime)
                .AsNoTracking()
                .ToListAsync();

            TodayAppointments.Clear();
            foreach (var a in list) TodayAppointments.Add(a);
            SelectedAppointment = TodayAppointments.FirstOrDefault();
        }
        catch
        {
            // الاحتفاظ بالبيانات الافتراضية
        }
    }

    [RelayCommand]
    private async Task BookNewAppointmentAsync()
    {
        if (IsReadOnlyMode)
        {
            MessageBox.Show("النظام في وضع القراءة فقط. يرجى تفعيل الرخصة لحجز مواعيد جديدة.");
            return;
        }

        List<Patient> patients = [new() { PatientId = 1042, FullName = "أحمد علي حسين", PhoneNumber = "07701234567" }];
        List<Doctor> doctors = [new() { DoctorId = 1, FullName = "د. أحمد العلي" }];
        List<ClinicRoom> rooms = [new() { RoomId = 1, RoomName = "غرفة العلاج 1", ChairNumber = 1 }];

        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                var dbP = await _dbContext.Patients.AsNoTracking().ToListAsync();
                var dbD = await _dbContext.Doctors.AsNoTracking().ToListAsync();
                var dbR = await _dbContext.ClinicRooms.AsNoTracking().ToListAsync();
                if (dbP.Count > 0) patients = dbP;
                if (dbD.Count > 0) doctors = dbD;
                if (dbR.Count > 0) rooms = dbR;
            }
        }
        catch { }

        var dlg = new AppointmentEditorWindow(patients, doctors, rooms, SelectedDate);
        if (dlg.ShowDialog() != true || dlg.AppointmentResult == null) return;

        var newAppt = dlg.AppointmentResult;

        // فحص منع تعارض مواعيد الطبيب أو الكرسي في نفس الوقت
        bool hasConflict = TodayAppointments.Any(a =>
            a.Status != AppointmentStatus.Cancelled &&
            (a.DoctorId == newAppt.DoctorId || (newAppt.RoomId.HasValue && a.RoomId == newAppt.RoomId)) &&
            Math.Abs((a.AppointmentDateTime - newAppt.AppointmentDateTime).TotalMinutes) < newAppt.DurationMinutes);

        if (hasConflict)
        {
            ConflictWarning = "تنبيه: يوجد موعد متداخل لنفس الطبيب أو نفس الكرسي في هذه الفترة الزمنية!";
            MessageBox.Show(ConflictWarning, "تعارض مواعيد", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ConflictWarning = string.Empty;
        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                await _dbContext.Appointments.AddAsync(newAppt);
                await _dbContext.SaveChangesAsync();
                await _syncService.BroadcastQueueChangeAsync(newAppt.AppointmentId, newAppt.Status);
            }
        }
        catch { }

        TodayAppointments.Add(newAppt);
        SelectedAppointment = newAppt;
    }

    [RelayCommand]
    private void SendWhatsAppReminder()
    {
        if (SelectedAppointment == null) return;
        string patientName = SelectedAppointment.Patient?.FullName ?? SelectedAppointment.Notes ?? "مراجعنا الكريم";
        string phone = SelectedAppointment.Patient?.PhoneNumber ?? "07701234567";
        string url = _whatsAppService.BuildAppointmentReminderUrl(phone, patientName, SelectedAppointment.AppointmentDateTime, ClinicName);
        _whatsAppService.OpenWhatsAppUrl(url);
    }

    [RelayCommand]
    private async Task CancelAppointmentAsync()
    {
        if (SelectedAppointment == null || IsReadOnlyMode) return;
        SelectedAppointment.Status = AppointmentStatus.Cancelled;
        try
        {
            var entity = await _dbContext.Appointments.FirstOrDefaultAsync(a => a.AppointmentId == SelectedAppointment.AppointmentId);
            if (entity != null)
            {
                entity.Status = AppointmentStatus.Cancelled;
                await _dbContext.SaveChangesAsync();
            }
        }
        catch { }
    }
}

public sealed partial class ClinicViewModel : ObservableObject
{
    private readonly ClinicDbContext _dbContext;
    private readonly IDoctorCompensationService _compensationService;
    private readonly IUserSessionService _sessionService;

    [ObservableProperty] private Doctor? _selectedDoctor;
    [ObservableProperty] private decimal _testProcedurePrice = 200000m;
    [ObservableProperty] private decimal _testLabCost = 60000m;
    [ObservableProperty] private string _testProcedureCategory = "تقويم";
    [ObservableProperty] private string _commissionPreviewText = string.Empty;
    [ObservableProperty] private decimal _payoutAmountInput = 100000m;
    [ObservableProperty] private string _clinicFeedback = string.Empty;
    [ObservableProperty] private bool _isManager = true;

    public ObservableCollection<InventoryItem> InventoryItems { get; } =
    [
        new() { ItemId = 1, ItemName = "حقن مخدر (بنج)", Category = "مستهلكات", CurrentQuantity = 45, MinimumAlertThreshold = 10, UnitOfMeasure = "علبة" },
        new() { ItemId = 2, ItemName = "حشوة ضوئية (Composite)", Category = "مواد حشو", CurrentQuantity = 10, MinimumAlertThreshold = 5, UnitOfMeasure = "علبة" },
        new() { ItemId = 3, ItemName = "ملاط الأسنان", Category = "مواد حشو", CurrentQuantity = 4, MinimumAlertThreshold = 5, UnitOfMeasure = "حبة" },
        new() { ItemId = 4, ItemName = "قفازات طبية", Category = "وقاية", CurrentQuantity = 2, MinimumAlertThreshold = 10, UnitOfMeasure = "علبة" }
    ];

    public ObservableCollection<DentalLabOrder> LabOrders { get; } =
    [
        new() { OrderId = 1, WorkType = "تاج زيركون", SentDate = DateTime.Today.AddDays(-2), ExpectedDeliveryDate = DateTime.Today.AddDays(3), TotalCost = 120000, PaidCost = 80000, Status = DentalLabOrderStatus.InPreparation },
        new() { OrderId = 2, WorkType = "جسر بورسلين", SentDate = DateTime.Today.AddDays(-5), ExpectedDeliveryDate = DateTime.Today, TotalCost = 250000, PaidCost = 250000, Status = DentalLabOrderStatus.ReadyForDelivery },
        new() { OrderId = 3, WorkType = "طقم أسنان", SentDate = DateTime.Today, ExpectedDeliveryDate = DateTime.Today.AddDays(6), TotalCost = 400000, PaidCost = 100000, Status = DentalLabOrderStatus.Sent }
    ];

    public ObservableCollection<Doctor> Doctors { get; } =
    [
        new() { DoctorId = 1, FullName = "د. أحمد العلي", Specialty = "طب وجراحة الفم", CompensationType = CompensationType.FlatPercentage, DefaultCommissionPercentage = 45, DeductLabCostBeforeCommission = true },
        new()
        {
            DoctorId = 2, FullName = "د. سارة كريم", Specialty = "تقويم الأسنان", CompensationType = CompensationType.PerProcedure, DefaultCommissionPercentage = 40, DeductLabCostBeforeCommission = true,
            ProcedureRates = [new() { ProcedureCategory = "تقويم", CustomCommissionPercentage = 50 }, new() { ProcedureCategory = "حشوات", CustomCommissionPercentage = 35 }]
        }
    ];

    public ObservableCollection<ClinicRoom> ClinicRooms { get; } =
    [
        new() { RoomId = 1, RoomName = "غرفة العلاج 1 - الكشف والجراحة", ChairNumber = 1 },
        new() { RoomId = 2, RoomName = "غرفة العلاج 2 - تقويم الأسنان", ChairNumber = 2 }
    ];

    public ClinicViewModel(
        ClinicDbContext dbContext,
        IDoctorCompensationService compensationService,
        IUserSessionService sessionService)
    {
        _dbContext = dbContext;
        _compensationService = compensationService;
        _sessionService = sessionService;
        SelectedDoctor = Doctors.FirstOrDefault();
        RefreshPermissions();
        RecalculateDoctorCommissionPreview();
    }

    public void RefreshPermissions()
    {
        IsManager = _sessionService.CurrentUser?.Role == UserRole.Manager;
    }

    public async Task LoadFromDatabaseAsync()
    {
        try
        {
            if (!await _dbContext.Database.CanConnectAsync()) return;

            var inv = await _dbContext.InventoryItems.AsNoTracking().ToListAsync();
            if (inv.Count > 0)
            {
                InventoryItems.Clear();
                foreach (var i in inv) InventoryItems.Add(i);
            }

            var labs = await _dbContext.DentalLabOrders.AsNoTracking().ToListAsync();
            if (labs.Count > 0)
            {
                LabOrders.Clear();
                foreach (var l in labs) LabOrders.Add(l);
            }

            var docs = await _dbContext.Doctors.Include(d => d.ProcedureRates).AsNoTracking().ToListAsync();
            if (docs.Count > 0)
            {
                Doctors.Clear();
                foreach (var d in docs) Doctors.Add(d);
                SelectedDoctor = Doctors.FirstOrDefault();
            }

            var rooms = await _dbContext.ClinicRooms.AsNoTracking().ToListAsync();
            if (rooms.Count > 0)
            {
                ClinicRooms.Clear();
                foreach (var r in rooms) ClinicRooms.Add(r);
            }
        }
        catch { }
    }

    [RelayCommand]
    private void RecalculateDoctorCommissionPreview()
    {
        if (SelectedDoctor == null) return;
        var res = _compensationService.CalculateCommission(SelectedDoctor, TestProcedurePrice, TestLabCost, TestProcedureCategory);
        CommissionPreviewText = $"صافي وعاء الحساب: {res.NetBasisAmount:N0} د.ع | النسبة المطبقة: {res.AppliedPercentage}% | أتعاب الطبيب: {res.EarnedCommission:N0} د.ع";
    }

    [RelayCommand]
    private async Task SaveDoctorCompensationSettingsAsync()
    {
        if (SelectedDoctor == null || !IsManager)
        {
            MessageBox.Show("تعديل نظام نسب الأطباء محصور بالمانجر فقط.", "الصلاحيات");
            return;
        }

        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                var doc = await _dbContext.Doctors.FirstOrDefaultAsync(d => d.DoctorId == SelectedDoctor.DoctorId);
                if (doc != null)
                {
                    doc.CompensationType = SelectedDoctor.CompensationType;
                    doc.DefaultCommissionPercentage = SelectedDoctor.DefaultCommissionPercentage;
                    doc.FixedSalary = SelectedDoctor.FixedSalary;
                    doc.DeductLabCostBeforeCommission = SelectedDoctor.DeductLabCostBeforeCommission;
                    await _dbContext.SaveChangesAsync();
                }
            }
            RecalculateDoctorCommissionPreview();
            ClinicFeedback = $"تم تحديث نظام أتعاب ({SelectedDoctor.FullName}) بنجاح.";
        }
        catch (Exception ex)
        {
            ClinicFeedback = $"تعذر الحفظ: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task RecordDoctorPayoutAsync()
    {
        if (SelectedDoctor == null || !IsManager || PayoutAmountInput <= 0) return;
        var payout = new DoctorPayout
        {
            DoctorId = SelectedDoctor.DoctorId,
            AmountPaid = PayoutAmountInput,
            PayoutDate = DateTime.Now,
            ApprovedByUserId = _sessionService.CurrentUser?.UserId ?? 1,
            Notes = "صرف مستحقات أتعاب طبيب"
        };

        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                await _dbContext.DoctorPayouts.AddAsync(payout);
                await _dbContext.SaveChangesAsync();
            }
        }
        catch { }

        ClinicFeedback = $"تم توثيق صرف مبلغ {PayoutAmountInput:N0} د.ع للطبيب ({SelectedDoctor.FullName}).";
    }

    [RelayCommand]
    private async Task ConsumeInventoryItemAsync(InventoryItem? item)
    {
        if (item == null || item.CurrentQuantity <= 0) return;
        item.CurrentQuantity--;
        item.LastUpdated = DateTime.Now;
        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                var dbItem = await _dbContext.InventoryItems.FirstOrDefaultAsync(i => i.ItemId == item.ItemId);
                if (dbItem != null)
                {
                    dbItem.CurrentQuantity = item.CurrentQuantity;
                    dbItem.LastUpdated = item.LastUpdated;
                    await _dbContext.SaveChangesAsync();
                }
            }
        }
        catch { }
        ClinicFeedback = $"تم صرف وحدة من ({item.ItemName}) — الحالة الآن: {item.StockAlertLevel}";
    }
}

public sealed partial class BillingViewModel : ObservableObject
{
    private readonly ClinicDbContext _dbContext;
    private readonly ClinicFinancialService _financialService;
    private readonly IReceiptPrinterService _printerService;
    private readonly IInstallmentAgingService _agingService;
    private readonly IWhatsAppReminderService _whatsAppService;
    private readonly IUserSessionService _sessionService;
    private readonly IRealTimeSyncService _syncService;

    [ObservableProperty] private decimal _todayReceipts = 850000m;
    [ObservableProperty] private decimal _todayExpenses = 120000m;
    [ObservableProperty] private decimal _netCashboxToday = 730000m;
    [ObservableProperty] private decimal _totalOutstandingDebt = 2450000m;
    [ObservableProperty] private string _quickExpenseCategory = "شراء كمامات وبنج";
    [ObservableProperty] private decimal _quickExpenseAmount;
    [ObservableProperty] private bool _isReadOnlyMode;
    [ObservableProperty] private bool _canViewFullFinancials = true;

    public ObservableCollection<BillingPayment> Payments { get; } =
    [
        new() { PaymentId = 1, InvoiceNumber = "#2026-104", PatientId = 1042, AmountPaid = 600000m, PaymentDate = DateTime.Today, Notes = "مسدد بالكامل" },
        new() { PaymentId = 2, InvoiceNumber = "#2026-103", PatientId = 1043, AmountPaid = 450000m, PaymentDate = DateTime.Today, Notes = "مسدد بالكامل" },
        new() { PaymentId = 3, InvoiceNumber = "#2026-101", PatientId = 1044, AmountPaid = 150000m, PaymentDate = DateTime.Today.AddDays(-1), Notes = "أقساط نشطة" }
    ];

    public ObservableCollection<InstallmentAgingItemDto> InstallmentAgingItems { get; } =
    [
        new() { InstallmentId = 1, PlanId = 1, PatientId = 1042, PatientName = "أحمد علي حسين", PhoneNumber = "07701234567", PlanTitle = "زراعة سن 16", DueDate = DateTime.Today.AddDays(-75), RemainingAmount = 150000m, DaysOverdue = 75, AgingCategory = InstallmentAgingCategory.CriticalOver60 },
        new() { InstallmentId = 2, PlanId = 2, PatientId = 1044, PatientName = "حسن كريم علوان", PhoneNumber = "07801122334", PlanTitle = "تقويم أسنان", DueDate = DateTime.Today.AddDays(-18), RemainingAmount = 100000m, DaysOverdue = 18, AgingCategory = InstallmentAgingCategory.OverdueUnder30 }
    ];

    public BillingViewModel(
        ClinicDbContext dbContext,
        ClinicFinancialService financialService,
        IReceiptPrinterService printerService,
        IInstallmentAgingService agingService,
        IWhatsAppReminderService whatsAppService,
        IUserSessionService sessionService,
        IRealTimeSyncService syncService)
    {
        _dbContext = dbContext;
        _financialService = financialService;
        _printerService = printerService;
        _agingService = agingService;
        _whatsAppService = whatsAppService;
        _sessionService = sessionService;
        _syncService = syncService;
        RefreshPermissions();
    }

    public void RefreshPermissions()
    {
        CanViewFullFinancials = _sessionService.CanViewFullFinancialReports();
    }

    public async Task LoadFromDatabaseAsync()
    {
        try
        {
            if (!await _dbContext.Database.CanConnectAsync()) return;

            var dbPayments = await _dbContext.BillingPayments.AsNoTracking()
                .OrderByDescending(p => p.PaymentDate)
                .Take(100)
                .ToListAsync();
            if (dbPayments.Count > 0)
            {
                Payments.Clear();
                foreach (var p in dbPayments) Payments.Add(p);
            }

            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);
            TodayReceipts = await _dbContext.BillingPayments
                .Where(p => p.PaymentDate >= today && p.PaymentDate < tomorrow)
                .SumAsync(p => (decimal?)p.AmountPaid) ?? 0m;
            TodayExpenses = await _dbContext.DailyExpenses
                .Where(e => e.ExpenseDate == today)
                .SumAsync(e => (decimal?)e.Amount) ?? 0m;
            NetCashboxToday = TodayReceipts - TodayExpenses;
            TotalOutstandingDebt = await _dbContext.TreatmentPlans
                .SumAsync(tp => (decimal?)(tp.TotalAmount - tp.PaidAmount)) ?? 0m;

            var unpaidInstallments = await _dbContext.InstallmentSchedules
                .Include(i => i.Plan)
                .ThenInclude(p => p!.Patient)
                .Where(i => i.Status != InstallmentStatus.Paid)
                .AsNoTracking()
                .ToListAsync();

            if (unpaidInstallments.Count > 0)
            {
                InstallmentAgingItems.Clear();
                foreach (var inst in unpaidInstallments)
                {
                    InstallmentAgingItems.Add(new InstallmentAgingItemDto
                    {
                        InstallmentId = inst.InstallmentId,
                        PlanId = inst.PlanId,
                        PatientId = inst.Plan?.PatientId ?? 0,
                        PatientName = inst.Plan?.Patient?.FullName ?? "مراجع",
                        PhoneNumber = inst.Plan?.Patient?.PhoneNumber ?? string.Empty,
                        PlanTitle = inst.Plan?.Title ?? string.Empty,
                        DueDate = inst.DueDate,
                        RemainingAmount = inst.AmountDue - inst.AmountPaid,
                        DaysOverdue = _agingService.CalculateDaysOverdue(inst.DueDate, DateTime.Today),
                        AgingCategory = _agingService.ClassifyAging(inst, DateTime.Today)
                    });
                }
            }
        }
        catch { }
    }

    [RelayCommand]
    private async Task OpenNewPaymentAsync()
    {
        if (IsReadOnlyMode)
        {
            MessageBox.Show("النظام في وضع القراءة فقط. يرجى التفعيل لتسجيل دفعات جديدة.");
            return;
        }

        List<Patient> patients = [new() { PatientId = 1042, FileNumber = "1042", FullName = "أحمد علي حسين" }];
        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                var dbP = await _dbContext.Patients.AsNoTracking().ToListAsync();
                if (dbP.Count > 0) patients = dbP;
            }
        }
        catch { }

        int userId = _sessionService.CurrentUser?.UserId ?? 1;
        var dlg = new PaymentDialogWindow(patients, userId);
        if (dlg.ShowDialog() != true || dlg.PaymentResult == null || dlg.SelectedPatient == null) return;

        var payment = dlg.PaymentResult;
        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                await _financialService.RecordPaymentSecurelyAsync(payment);
                await _syncService.BroadcastPaymentAsync(payment.PatientId);
            }
        }
        catch { }

        Payments.Insert(0, payment);
        TodayReceipts += payment.AmountPaid;
        NetCashboxToday = TodayReceipts - TodayExpenses;

        if (dlg.ShouldPrintReceipt)
        {
            var settings = await GetClinicSettingsSafeAsync();
            _printerService.PrintPaymentReceipt(settings, dlg.SelectedPatient, payment, 0m, thermal80mm: true);
        }
    }

    [RelayCommand]
    private async Task AddQuickExpenseAsync(string? categoryOverride)
    {
        if (IsReadOnlyMode) return;
        string cat = string.IsNullOrWhiteSpace(categoryOverride) ? QuickExpenseCategory : categoryOverride;
        if (QuickExpenseAmount <= 0) QuickExpenseAmount = 25000m;

        var expense = new DailyExpense
        {
            Category = cat,
            Amount = QuickExpenseAmount,
            ExpenseDate = DateTime.Today,
            LoggedByUserId = _sessionService.CurrentUser?.UserId ?? 1
        };

        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                await _dbContext.DailyExpenses.AddAsync(expense);
                await _dbContext.SaveChangesAsync();
            }
        }
        catch { }

        TodayExpenses += QuickExpenseAmount;
        NetCashboxToday = TodayReceipts - TodayExpenses;
        QuickExpenseCategory = cat;
        QuickExpenseAmount = 0;
    }

    [RelayCommand]
    private async Task PrintDailyClosingReportAsync()
    {
        var settings = await GetClinicSettingsSafeAsync();
        var todayPay = Payments.Where(p => p.PaymentDate.Date == DateTime.Today).ToList();
        _printerService.PrintDailyClosingReport(settings, DateTime.Today, TodayReceipts, TodayExpenses, NetCashboxToday, todayPay, []);
    }

    [RelayCommand]
    private void SendInstallmentWhatsAppReminder(InstallmentAgingItemDto? item)
    {
        if (item == null) return;
        string url = _whatsAppService.BuildInstallmentReminderUrl(item.PhoneNumber, item.PatientName, item.RemainingAmount, item.DueDate, "عيادتي لطب الأسنان");
        _whatsAppService.OpenWhatsAppUrl(url);
    }

    [RelayCommand]
    private void ExportToExcel()
    {
        var dlg = new SaveFileDialog
        {
            Filter = "Excel Workbook|*.xlsx",
            FileName = $"ClinicInvoices_{DateTime.Now:yyyyMMdd}.xlsx"
        };
        if (dlg.ShowDialog() != true) return;
        ClinicFinancialService.ExportInvoicesToExcel(Payments, dlg.FileName);
        MessageBox.Show("تم تصدير الفواتير إلى Excel بنجاح.", "تصدير");
    }

    private async Task<ClinicSettings> GetClinicSettingsSafeAsync()
    {
        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                var s = await _dbContext.ClinicSettings.AsNoTracking().FirstOrDefaultAsync();
                if (s != null) return s;
            }
        }
        catch { }
        return new ClinicSettings();
    }
}

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ClinicDbContext _dbContext;
    private readonly ILicenseService _licenseService;
    private readonly IBackupService _backupService;
    private readonly IDataMigrationService _migrationService;
    private readonly IRemoteUpdaterService _updaterService;
    private readonly ClinicFinancialService _financialService;
    private readonly IUserSessionService _sessionService;

    [ObservableProperty] private string _hardwareId = string.Empty;
    [ObservableProperty] private string _licenseKeyInput = string.Empty;
    [ObservableProperty] private string _licenseStatusText = string.Empty;
    [ObservableProperty] private string _backupPath = @"D:\ClinicData\Backups\";
    [ObservableProperty] private string _mediaPath = @"D:\ClinicData\Media\";
    [ObservableProperty] private string _clinicName = "عيادتي لطب الأسنان";
    [ObservableProperty] private string _clinicPhone = "0770XXXX88";
    [ObservableProperty] private string _clinicAddress = "بغداد - المنصور";
    [ObservableProperty] private string _telegramToken = string.Empty;
    [ObservableProperty] private string _telegramChatId = string.Empty;
    [ObservableProperty] private string _excelFilePath = string.Empty;
    [ObservableProperty] private string _selectedNameColumn = string.Empty;
    [ObservableProperty] private string _selectedPhoneColumn = string.Empty;
    [ObservableProperty] private string _selectedBalanceColumn = string.Empty;
    [ObservableProperty] private string _operationFeedback = string.Empty;

    public ObservableCollection<string> ExcelColumns { get; } = [];
    public ObservableCollection<MigrationPreviewRowDto> MigrationPreviewRows { get; } = [];
    public ObservableCollection<Patient> DeletedPatientsRecycleBin { get; } = [];

    public SettingsViewModel(
        ClinicDbContext dbContext,
        ILicenseService licenseService,
        IBackupService backupService,
        IDataMigrationService migrationService,
        IRemoteUpdaterService updaterService,
        ClinicFinancialService financialService,
        IUserSessionService sessionService)
    {
        _dbContext = dbContext;
        _licenseService = licenseService;
        _backupService = backupService;
        _migrationService = migrationService;
        _updaterService = updaterService;
        _financialService = financialService;
        _sessionService = sessionService;
    }

    public async Task LoadFromDatabaseAsync()
    {
        try
        {
            if (!await _dbContext.Database.CanConnectAsync()) return;
            var settings = await _dbContext.ClinicSettings.AsNoTracking().FirstOrDefaultAsync();
            if (settings != null)
            {
                ClinicName = settings.ClinicName;
                ClinicPhone = settings.ClinicPhone ?? string.Empty;
                ClinicAddress = settings.ClinicAddress ?? string.Empty;
                BackupPath = settings.LocalBackupPath;
                MediaPath = settings.LocalMediaBasePath;
                TelegramToken = settings.TelegramBackupToken ?? string.Empty;
                TelegramChatId = settings.TelegramChatId ?? string.Empty;
            }
            await LoadRecycleBinAsync();
        }
        catch { }
    }

    [RelayCommand]
    private async Task SaveClinicSettingsAsync()
    {
        try
        {
            if (await _dbContext.Database.CanConnectAsync())
            {
                var s = await _dbContext.ClinicSettings.FirstOrDefaultAsync();
                if (s == null)
                {
                    s = new ClinicSettings { Id = 1 };
                    await _dbContext.ClinicSettings.AddAsync(s);
                }
                s.ClinicName = ClinicName;
                s.ClinicPhone = ClinicPhone;
                s.ClinicAddress = ClinicAddress;
                s.LocalBackupPath = BackupPath;
                s.LocalMediaBasePath = MediaPath;
                s.TelegramBackupToken = string.IsNullOrWhiteSpace(TelegramToken) ? null : TelegramToken.Trim();
                s.TelegramChatId = string.IsNullOrWhiteSpace(TelegramChatId) ? null : TelegramChatId.Trim();
                await _dbContext.SaveChangesAsync();
            }
            OperationFeedback = "تم حفظ إعدادات العيادة ومسارات التخزين وتليجرام بنجاح.";
        }
        catch (Exception ex)
        {
            OperationFeedback = $"تعذر حفظ الإعدادات: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task LoadRecycleBinAsync()
    {
        try
        {
            if (!await _dbContext.Database.CanConnectAsync()) return;
            var deleted = await _dbContext.Patients.IgnoreQueryFilters()
                .Where(p => p.IsDeleted)
                .AsNoTracking()
                .ToListAsync();
            DeletedPatientsRecycleBin.Clear();
            foreach (var d in deleted) DeletedPatientsRecycleBin.Add(d);
        }
        catch { }
    }

    [RelayCommand]
    private async Task RestoreDeletedPatientAsync(Patient? patient)
    {
        if (patient == null) return;
        await _financialService.RestorePatientAsync(patient.PatientId, _sessionService.CurrentUser?.UserId ?? 1);
        DeletedPatientsRecycleBin.Remove(patient);
        OperationFeedback = $"تمت استعادة ملف المريض ({patient.FullName}) بنجاح.";
    }

    [RelayCommand]
    private async Task ActivateLicenseAsync()
    {
        var result = await _licenseService.ActivateLicenseAsync(LicenseKeyInput);
        LicenseStatusText = result.Message;
        OperationFeedback = result.Message;
        MessageBox.Show(result.Message, "تفعيل الترخيص");
    }

    [RelayCommand]
    private async Task CreateManualBackupAsync()
    {
        try
        {
            string bak = await _backupService.CreateBackupAsync(BackupPath, "ManualBackup");
            await _backupService.PruneOldBackupsAsync(BackupPath, 15);
            bool usb = await _backupService.CopyToUsbIfDetectedAsync(bak);
            bool tg = false;
            if (!string.IsNullOrWhiteSpace(TelegramToken) && !string.IsNullOrWhiteSpace(TelegramChatId))
                tg = await _backupService.SendCompressedBackupToTelegramAsync(bak, TelegramToken, TelegramChatId);

            OperationFeedback = $"تم إنشاء النسخة: {Path.GetFileName(bak)} | USB: {(usb ? "تم" : "غير موصل")} | تليجرام: {(tg ? "أُرسلت" : "غير مفعل")}";
        }
        catch (Exception ex)
        {
            OperationFeedback = $"تنبيه النسخ الاحتياطي: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task OneClickRestoreAsync()
    {
        var dlg = new OpenFileDialog
        {
            InitialDirectory = Directory.Exists(BackupPath) ? BackupPath : @"C:\",
            Filter = "SQL Backup Files (*.bak)|*.bak"
        };
        if (dlg.ShowDialog() != true) return;

        await _backupService.RestoreDatabaseFromBackupAsync(dlg.FileName);
        OperationFeedback = "تمت استعادة قاعدة البيانات بنقرة واحدة بنجاح!";
    }

    [RelayCommand]
    private async Task BrowseAndReadExcelHeadersAsync()
    {
        var dlg = new OpenFileDialog { Filter = "Excel & CSV|*.xlsx;*.csv" };
        if (dlg.ShowDialog() != true) return;

        ExcelFilePath = dlg.FileName;
        var cols = await _migrationService.ReadExcelColumnHeadersAsync(ExcelFilePath);
        ExcelColumns.Clear();
        foreach (var c in cols) ExcelColumns.Add(c);

        if (ExcelColumns.Count > 0) SelectedNameColumn = ExcelColumns[0];
        if (ExcelColumns.Count > 1) SelectedPhoneColumn = ExcelColumns[1];
        if (ExcelColumns.Count > 2) SelectedBalanceColumn = ExcelColumns[2];
    }

    [RelayCommand]
    private async Task PreviewExcelMigrationAsync()
    {
        if (string.IsNullOrWhiteSpace(ExcelFilePath)) return;
        var rows = await _migrationService.PreviewExcelImportAsync(new ExcelColumnMappingDto
        {
            SourceFilePath = ExcelFilePath,
            FullNameColumn = SelectedNameColumn,
            PhoneColumn = SelectedPhoneColumn,
            OpeningBalanceColumn = SelectedBalanceColumn
        });

        MigrationPreviewRows.Clear();
        foreach (var r in rows) MigrationPreviewRows.Add(r);
        OperationFeedback = $"تم فحص {rows.Count} سجل: صالح ({rows.Count(x => x.IsValid)}) | مكرر ({rows.Count(x => x.IsDuplicate)}).";
    }

    [RelayCommand]
    private async Task ExecuteBulkImportAsync()
    {
        if (MigrationPreviewRows.Count == 0) return;
        var summary = await _migrationService.ExecuteBulkMigrationAsync(MigrationPreviewRows.ToList());
        OperationFeedback = $"تم استيراد {summary.ValidImportedCount} مريض وإجمالي أرصدة {summary.TotalOpeningBalanceMigrated:N0} د.ع بنجاح!";
    }

    [RelayCommand]
    private async Task CheckForRemoteUpdatesAsync()
    {
        try
        {
            var manifest = await _updaterService.CheckForUpdateAsync("https://example.com/version.json", "1.0.0");
            OperationFeedback = manifest == null
                ? "البرنامج محدث لأحدث إصدار (v1.0.0)."
                : $"يتوفر إصدار جديد {manifest.Version}: {manifest.Changelog}";
        }
        catch (Exception ex)
        {
            OperationFeedback = $"تعذر التحقق من التحديثات حالياً: {ex.Message}";
        }
    }
}

using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;
using DentistClinic.Infrastructure.Finance;

namespace DentistClinic.WpfUI.Views;

public partial class ToothSessionWindow : Window
{
    private readonly int _patientId;
    private readonly int _toothNumber;
    private readonly IDoctorCompensationService _compensationService;
    private readonly ClinicFinancialService? _financialService;
    private readonly DispatcherTimer _autoSaveTimer;

    public ToothTreatment? TreatmentResult { get; private set; }

    public ToothSessionWindow(
        int patientId,
        int toothNumber,
        string? initialSurface,
        IEnumerable<Doctor> doctors,
        IDoctorCompensationService compensationService,
        ClinicFinancialService? financialService = null,
        string? recoveredDraftContent = null)
    {
        InitializeComponent();
        _patientId = patientId;
        _toothNumber = toothNumber;
        _compensationService = compensationService;
        _financialService = financialService;

        TxtHeader.Text = $"توثيق جلسة السن رقم {toothNumber} (FDI)";
        CmbDoctor.ItemsSource = doctors.ToList();
        if (CmbDoctor.Items.Count > 0) CmbDoctor.SelectedIndex = 0;

        if (!string.IsNullOrWhiteSpace(initialSurface))
        {
            if (initialSurface.Contains('M')) ChkM.IsChecked = true;
            if (initialSurface.Contains('D')) ChkD.IsChecked = true;
            if (initialSurface.Contains('O')) ChkO.IsChecked = true;
            if (initialSurface.Contains('B')) ChkB.IsChecked = true;
            if (initialSurface.Contains('L')) ChkL.IsChecked = true;
        }

        if (!string.IsNullOrWhiteSpace(recoveredDraftContent))
            TxtNextPlan.Text = recoveredDraftContent;

        // حفظ المسودة تلقائياً كل 10 ثوانٍ للحماية من انقطاع الكهرباء المفاجئ
        _autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _autoSaveTimer.Tick += async (_, _) => await AutoSaveDraftAsync();
        _autoSaveTimer.Start();

        Closed += (_, _) => _autoSaveTimer.Stop();
        RecalcCommission();
    }

    private async Task AutoSaveDraftAsync()
    {
        if (_financialService == null || string.IsNullOrWhiteSpace(TxtProcedure.Text + TxtNextPlan.Text))
            return;

        try
        {
            int docId = (CmbDoctor.SelectedItem as Doctor)?.DoctorId ?? 1;
            string draft = $"السن {_toothNumber}: {TxtDiagnosis.Text} | {TxtProcedure.Text} | {TxtNextPlan.Text}";
            await _financialService.SaveClinicalDraftAsync(_patientId, docId, draft);
            TxtDraftSaved.Text = $"تم الحفظ التلقائي ({DateTime.Now:hh:mm:ss})";
        }
        catch
        {
            // تجاهل تعذر الحفظ الخلفي عند عدم اتصال القاعدة
        }
    }

    private void RecalcCommission_Changed(object sender, EventArgs e) => RecalcCommission();

    private void RecalcCommission()
    {
        if (CmbDoctor?.SelectedItem is not Doctor doc) return;
        decimal.TryParse(TxtCost?.Text, out decimal cost);
        decimal.TryParse(TxtLabCost?.Text, out decimal lab);
        var res = _compensationService.CalculateCommission(doc, cost, lab, CmbCategory?.Text);
        if (TxtCommissionPreview != null)
            TxtCommissionPreview.Text = $"نسبة الطبيب المطبقة: {res.AppliedPercentage}% | أتعابه المستحقة: {res.EarnedCommission:N0} د.ع";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtDiagnosis.Text) || string.IsNullOrWhiteSpace(TxtProcedure.Text))
        {
            MessageBox.Show("يرجى إدخال التشخيص والإجراء المنفذ.", "تنبيه");
            return;
        }

        var sb = new StringBuilder();
        if (ChkM.IsChecked == true) sb.Append('M');
        if (ChkO.IsChecked == true) sb.Append('O');
        if (ChkD.IsChecked == true) sb.Append('D');
        if (ChkB.IsChecked == true) sb.Append('B');
        if (ChkL.IsChecked == true) sb.Append('L');

        var statusTag = (CmbStatus.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Decay";
        Enum.TryParse<ToothStatus>(statusTag, out var toothStatus);

        var doctor = CmbDoctor.SelectedItem as Doctor ?? new Doctor { DoctorId = 1 };
        decimal.TryParse(TxtCost.Text, out decimal cost);
        decimal.TryParse(TxtLabCost.Text, out decimal labCost);
        var comm = _compensationService.CalculateCommission(doctor, cost, labCost, CmbCategory.Text);

        TreatmentResult = new ToothTreatment
        {
            PatientId = _patientId,
            DoctorId = doctor.DoctorId,
            ToothNumber = _toothNumber,
            SurfacesAffected = sb.ToString(),
            Diagnosis = TxtDiagnosis.Text.Trim(),
            ProcedureDone = TxtProcedure.Text.Trim(),
            ProcedureCategory = CmbCategory.Text.Trim(),
            ToothStatus = toothStatus,
            Cost = cost,
            LabCostDeducted = comm.DeductedLabCost,
            DoctorCommissionEarned = comm.EarnedCommission,
            NextSessionPlan = string.IsNullOrWhiteSpace(TxtNextPlan.Text) ? null : TxtNextPlan.Text.Trim(),
            TreatmentDate = DateTime.Now
        };

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}

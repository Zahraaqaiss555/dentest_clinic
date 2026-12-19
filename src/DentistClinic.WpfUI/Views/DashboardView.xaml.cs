using System.Windows;
using System.Windows.Controls;
using DentistClinic.WpfUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DentistClinic.WpfUI.Views;

public partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();
    }

    private void DashboardOdontogram_ToothClicked(int toothNumber, string? surface)
    {
        if (DataContext is DashboardViewModel vm)
        {
            var tx = vm.ActivePatientTeeth.FirstOrDefault(t => t.ToothNumber == toothNumber);
            vm.SelectedToothNumber = toothNumber;
            vm.SelectedToothSummary = tx != null
                ? $"السن {toothNumber} (FDI): {tx.ProcedureDone} — {tx.Diagnosis} ({tx.Cost:N0} د.ع)"
                : $"السن {toothNumber} (FDI): سليم — لا توجد معالجات مسجلة";
        }
    }

    private void DashboardOdontogram_ToothDoubleClicked(int toothNumber)
    {
        var mainVm = App.Services.GetService<MainViewModel>();
        mainVm?.NavigateCommand.Execute("Patients");
        MessageBox.Show($"تم فتح ملف المريض للسن رقم ({toothNumber}) بنظام FDI لتوثيق الجلسة.", "مخطط الأسنان التفاعلي");
    }
}

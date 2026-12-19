using System.Windows.Controls;
using System.Windows.Input;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Entities;
using DentistClinic.WpfUI.Controls;
using DentistClinic.WpfUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DentistClinic.WpfUI.Views;

public partial class PatientsView : UserControl
{
    public PatientsView()
    {
        InitializeComponent();
    }

    private void PatientOdontogram_ToothClicked(int toothNumber, string? surface)
    {
        if (DataContext is PatientsViewModel vm)
            vm.OpenToothSessionCommand.Execute(toothNumber);
    }

    private void PatientOdontogram_ToothDoubleClicked(int toothNumber)
    {
        if (DataContext is PatientsViewModel vm)
            vm.OpenToothSessionCommand.Execute(toothNumber);
    }

    private void XRayList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListBox lb && lb.SelectedItem is PatientXray xray)
        {
            var storage = App.Services.GetRequiredService<IXRayStorageService>();
            string fullPath = storage.ResolveDisplayPath(xray, thumbnail: false);
            var viewer = new XRayViewerWindow(fullPath);
            viewer.Show();
        }
    }
}

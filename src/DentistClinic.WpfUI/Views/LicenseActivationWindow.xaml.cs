using System.Windows;
using DentistClinic.Application.DTOs;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Enums;

namespace DentistClinic.WpfUI.Views;

public partial class LicenseActivationWindow : Window
{
    private readonly ILicenseService _licenseService;

    public LicenseActivationWindow(ILicenseService licenseService, LicenseValidationResult initialResult)
    {
        InitializeComponent();
        _licenseService = licenseService;
        TxtHwid.Text = initialResult.HardwareId;
        TxtStatusMessage.Text = initialResult.Message;
    }

    private void CopyHwid_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(TxtHwid.Text);
        MessageBox.Show("تم نسخ بصمة الجهاز بنجاح.", "نسخ");
    }

    private async void ActivateNow_Click(object sender, RoutedEventArgs e)
    {
        var result = await _licenseService.ActivateLicenseAsync(TxtLicenseInput.Text);
        if (result.Status == LicenseValidationStatus.ValidActive)
        {
            MessageBox.Show("تم تفعيل البرنامج بنجاح! شكراً لثقتكم.", "تم التفعيل", MessageBoxButton.OK, MessageBoxImage.Information);
            Close();
            return;
        }
        TxtStatusMessage.Text = result.Message;
    }

    private void ContinueReadOnly_Click(object sender, RoutedEventArgs e) => Close();
}

using System.Windows;
using DentistClinic.Application.Interfaces;
using DentistClinic.Infrastructure.Network;

namespace DentistClinic.WpfUI.Views;

public partial class ServerRecoveryWindow : Window
{
    private readonly INetworkDiscoveryService _discoveryService;

    public ServerRecoveryWindow(INetworkDiscoveryService discoveryService)
    {
        InitializeComponent();
        _discoveryService = discoveryService;
    }

    private async void AutoDiscover_Click(object sender, RoutedEventArgs e)
    {
        string? discovered = await _discoveryService.DiscoverClinicServerAsync();
        if (!string.IsNullOrWhiteSpace(discovered))
        {
            TxtServerHost.Text = discovered;
            MessageBox.Show($"تم العثور على السيرفر تلقائياً: {discovered}", "نجاح الاكتشاف");
        }
        else
        {
            MessageBox.Show("لم يتم العثور على السيرفر تلقائياً. يرجى إدخال اسم جهاز الاستقبال يدوياً.", "تنبيه");
        }
    }

    private void SaveRetry_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtServerHost.Text)) return;
        ConnectionStringConfigManager.SaveServerHostName(TxtServerHost.Text.Trim());
        DialogResult = true;
        Close();
    }
}

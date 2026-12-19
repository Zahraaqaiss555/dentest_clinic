using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Enums;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace DentistClinic.Infrastructure.Network;

/// <summary>
/// إدارة ملف الاتصال الخارجي (config.ini) المعزول عن ملفات التحديث، مع الاعتماد على اسم الحاسوب HostName بدلاً من IP.
/// </summary>
public static class ConnectionStringConfigManager
{
    public static string DefaultConfigFolder => @"D:\ClinicData\Config";
    public static string ConfigFilePath => Path.Combine(DefaultConfigFolder, "config.ini");

    public static string LoadOrCreateDefaultConnectionString()
    {
        Directory.CreateDirectory(DefaultConfigFolder);
        if (File.Exists(ConfigFilePath))
        {
            string saved = File.ReadAllText(ConfigFilePath).Trim();
            if (!string.IsNullOrWhiteSpace(saved))
                return saved;
        }

        // الاتصال باسم الجهاز المضيف الثابت لمنع انقطاع الشبكة عند تغير الـ IP
        string defaultConn = $@"Server={Environment.MachineName}\SQLEXPRESS;Database=DentistClinicDB;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True;";
        File.WriteAllText(ConfigFilePath, defaultConn);
        return defaultConn;
    }

    public static void SaveServerHostName(string serverHostName, string instanceName = "SQLEXPRESS")
    {
        Directory.CreateDirectory(DefaultConfigFolder);
        string conn = $@"Server={serverHostName}\{instanceName};Database=DentistClinicDB;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True;";
        File.WriteAllText(ConfigFilePath, conn);
    }
}

/// <summary>
/// الاكتشاف التلقائي لجهاز الاستقبال الرئيسي عبر UDP Broadcast في ثانيتين بدون إدخال IP يدوياً.
/// </summary>
public sealed class UdpNetworkDiscoveryService : INetworkDiscoveryService
{
    private const int DiscoveryPort = 45454;
    private const string DiscoveryRequestMessage = "CLINIC_SERVER_DISCOVERY_PING";
    private bool _listening;

    public void StartServerListener(string serverHostName)
    {
        if (_listening) return;
        _listening = true;

        Task.Run(() =>
        {
            try
            {
                using var udpServer = new UdpClient(DiscoveryPort);
                while (_listening)
                {
                    var clientEp = new IPEndPoint(IPAddress.Any, 0);
                    byte[] requestData = udpServer.Receive(ref clientEp);
                    string msg = Encoding.UTF8.GetString(requestData);
                    if (msg == DiscoveryRequestMessage)
                    {
                        string ack = $"CLINIC_SERVER_ACK|{serverHostName}|1433";
                        byte[] resp = Encoding.UTF8.GetBytes(ack);
                        udpServer.Send(resp, resp.Length, clientEp);
                    }
                }
            }
            catch
            {
                _listening = false;
            }
        });
    }

    public async Task<string?> DiscoverClinicServerAsync(int timeoutMs = 2500)
    {
        try
        {
            using var udpClient = new UdpClient { EnableBroadcast = true };
            byte[] req = Encoding.UTF8.GetBytes(DiscoveryRequestMessage);
            await udpClient.SendAsync(req, req.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));

            var receiveTask = udpClient.ReceiveAsync();
            if (await Task.WhenAny(receiveTask, Task.Delay(timeoutMs)) == receiveTask)
            {
                var result = await receiveTask;
                string response = Encoding.UTF8.GetString(result.Buffer);
                var parts = response.Split('|');
                if (parts.Length >= 2 && parts[0] == "CLINIC_SERVER_ACK")
                    return parts[1];
            }
        }
        catch
        {
            // التبديل للربط اليدوي في حال حجب الجدار الناري للـ UDP
        }
        return null;
    }
}

public sealed class ClinicSyncHub : Hub
{
    public async Task NotifyQueueChanged(int appointmentId, int statusInt)
        => await Clients.All.SendAsync("QueueStatusChanged", appointmentId, statusInt);

    public async Task NotifyPaymentRecorded(int patientId)
        => await Clients.All.SendAsync("NewPaymentRecorded", patientId);

    public async Task NotifySlotReserved(DateTime slotTime)
        => await Clients.Others.SendAsync("AppointmentSlotUpdated", slotTime);
}

/// <summary>
/// خادم وعميل SignalR للمزامنة اللحظية بين الاستقبال وغرف الأطباء.
/// </summary>
public sealed class SignalRRealTimeSyncService : IRealTimeSyncService, IAsyncDisposable
{
    private WebApplication? _hubServer;
    private HubConnection? _hubConnection;

    public event Action<int, AppointmentStatus>? QueueStatusChanged;
    public event Action<int>? NewPaymentRecorded;
    public event Action<DateTime>? AppointmentSlotUpdated;

    public async Task StartServerHubAsync(int port = 5055, CancellationToken ct = default)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
        builder.Services.AddSignalR();

        _hubServer = builder.Build();
        _hubServer.MapHub<ClinicSyncHub>("/clinicsync");
        await _hubServer.StartAsync(ct);
    }

    public async Task ConnectAsClientAsync(string serverHostName, int port = 5055, CancellationToken ct = default)
    {
        _hubConnection = new HubConnectionBuilder()
            .WithUrl($"http://{serverHostName}:{port}/clinicsync")
            .WithAutomaticReconnect()
            .Build();

        _hubConnection.On<int, int>("QueueStatusChanged", (appointmentId, statusInt) =>
            QueueStatusChanged?.Invoke(appointmentId, (AppointmentStatus)statusInt));

        _hubConnection.On<int>("NewPaymentRecorded", patientId =>
            NewPaymentRecorded?.Invoke(patientId));

        _hubConnection.On<DateTime>("AppointmentSlotUpdated", slotTime =>
            AppointmentSlotUpdated?.Invoke(slotTime));

        await _hubConnection.StartAsync(ct);
    }

    public async Task BroadcastQueueChangeAsync(int appointmentId, AppointmentStatus newStatus)
    {
        if (_hubConnection?.State == HubConnectionState.Connected)
            await _hubConnection.InvokeAsync("NotifyQueueChanged", appointmentId, (int)newStatus);
    }

    public async Task BroadcastPaymentAsync(int patientId)
    {
        if (_hubConnection?.State == HubConnectionState.Connected)
            await _hubConnection.InvokeAsync("NotifyPaymentRecorded", patientId);
    }

    public async ValueTask DisposeAsync()
    {
        if (_hubConnection != null)
            await _hubConnection.DisposeAsync();
        if (_hubServer != null)
            await _hubServer.DisposeAsync();
    }
}

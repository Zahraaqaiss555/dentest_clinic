using System.Windows;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Entities;

namespace DentistClinic.WpfUI.Views;

public partial class LoginWindow : Window
{
    private readonly IAuthenticationService _authService;
    public AppUser? AuthenticatedUser { get; private set; }

    public LoginWindow(IAuthenticationService authService)
    {
        InitializeComponent();
        _authService = authService;
        TxtPassword.Password = "1234";
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        var user = await _authService.AuthenticateAsync(TxtUsername.Text.Trim(), TxtPassword.Password);
        if (user == null)
        {
            TxtError.Text = "اسم المستخدم أو كلمة المرور غير صحيحة.";
            return;
        }

        AuthenticatedUser = user;
        DialogResult = true;
        Close();
    }
}

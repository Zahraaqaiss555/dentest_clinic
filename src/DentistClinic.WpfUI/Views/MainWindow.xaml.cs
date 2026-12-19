using System.Windows;
using DentistClinic.WpfUI.ViewModels;

namespace DentistClinic.WpfUI.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}

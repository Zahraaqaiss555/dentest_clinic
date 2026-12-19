using System.Windows;
using System.Windows.Controls;
using DentistClinic.Domain.Entities;

namespace DentistClinic.WpfUI.Views;

public partial class PaymentDialogWindow : Window
{
    public BillingPayment? PaymentResult { get; private set; }
    public Patient? SelectedPatient { get; private set; }
    public bool ShouldPrintReceipt => ChkPrintReceipt.IsChecked == true;

    public PaymentDialogWindow(IEnumerable<Patient> patients, int receivedByUserId)
    {
        InitializeComponent();
        CmbPatient.ItemsSource = patients.ToList();
        if (CmbPatient.Items.Count > 0) CmbPatient.SelectedIndex = 0;
        _receivedByUserId = receivedByUserId;
    }

    private readonly int _receivedByUserId;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (CmbPatient.SelectedItem is not Patient patient)
        {
            MessageBox.Show("يرجى اختيار المريض.", "تنبيه");
            return;
        }

        if (!decimal.TryParse(TxtAmount.Text, out decimal amount) || amount <= 0)
        {
            MessageBox.Show("يرجى إدخال مبلغ صحيح أكبر من صفر.", "تنبيه");
            return;
        }

        SelectedPatient = patient;
        PaymentResult = new BillingPayment
        {
            PatientId = patient.PatientId,
            Patient = patient,
            InvoiceNumber = $"#{DateTime.Now:yyyy}-{Random.Shared.Next(1000, 9999)}",
            AmountPaid = amount,
            PaymentDate = DateTime.Now,
            PaymentMethod = (CmbMethod.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "نقداً",
            ReceivedByUserId = _receivedByUserId,
            MachineName = Environment.MachineName,
            Notes = TxtNotes.Text.Trim()
        };

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}

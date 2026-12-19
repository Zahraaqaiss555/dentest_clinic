using System.Windows;
using System.Windows.Controls;
using DentistClinic.Application.Services;
using DentistClinic.Domain.Entities;

namespace DentistClinic.WpfUI.Views;

public partial class PatientEditorWindow : Window
{
    public Patient PatientResult { get; private set; }

    public PatientEditorWindow(Patient? existing = null, string? suggestedFileNumber = null)
    {
        InitializeComponent();
        PatientResult = existing ?? new Patient { FileNumber = suggestedFileNumber ?? $"P-{DateTime.Now:HHmmss}" };

        TxtFileNumber.Text = PatientResult.FileNumber;
        TxtFullName.Text = PatientResult.FullName;
        TxtPhone.Text = PatientResult.PhoneNumber;
        DtpDob.SelectedDate = PatientResult.DateOfBirth;
        CmbGender.SelectedIndex = PatientResult.Gender == "أنثى" ? 1 : 0;
        ChkDiabetes.IsChecked = PatientResult.HasDiabetes;
        ChkHypertension.IsChecked = PatientResult.HasHypertension;
        ChkBleeding.IsChecked = PatientResult.HasBleedingDisorder;
        TxtAllergies.Text = PatientResult.AllergiesSummary ?? string.Empty;
        TxtMedicalNotes.Text = PatientResult.MedicalAlertNotes ?? string.Empty;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        string name = PhoneNumberNormalizer.NormalizeArabicName(TxtFullName.Text);
        string phone = PhoneNumberNormalizer.NormalizeIraqPhone(TxtPhone.Text);

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone))
        {
            MessageBox.Show("الاسم الكامل ورقم الهاتف حقول إلزامية.", "تنبيه");
            return;
        }

        PatientResult.FileNumber = TxtFileNumber.Text.Trim();
        PatientResult.FullName = name;
        PatientResult.PhoneNumber = phone;
        PatientResult.WhatsAppNumber = phone;
        PatientResult.DateOfBirth = DtpDob.SelectedDate;
        PatientResult.Gender = (CmbGender.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "ذكر";
        PatientResult.HasDiabetes = ChkDiabetes.IsChecked == true;
        PatientResult.HasHypertension = ChkHypertension.IsChecked == true;
        PatientResult.HasBleedingDisorder = ChkBleeding.IsChecked == true;
        PatientResult.AllergiesSummary = string.IsNullOrWhiteSpace(TxtAllergies.Text) ? null : TxtAllergies.Text.Trim();
        PatientResult.MedicalAlertNotes = string.IsNullOrWhiteSpace(TxtMedicalNotes.Text) ? null : TxtMedicalNotes.Text.Trim();

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}

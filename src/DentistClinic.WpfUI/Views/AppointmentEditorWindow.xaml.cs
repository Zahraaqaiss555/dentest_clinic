using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;

namespace DentistClinic.WpfUI.Views;

public partial class AppointmentEditorWindow : Window
{
    public Appointment? AppointmentResult { get; private set; }

    public AppointmentEditorWindow(
        IEnumerable<Patient> patients,
        IEnumerable<Doctor> doctors,
        IEnumerable<ClinicRoom> rooms,
        DateTime defaultDate)
    {
        InitializeComponent();
        CmbPatient.ItemsSource = patients.ToList();
        CmbDoctor.ItemsSource = doctors.ToList();
        CmbRoom.ItemsSource = rooms.ToList();

        if (CmbPatient.Items.Count > 0) CmbPatient.SelectedIndex = 0;
        if (CmbDoctor.Items.Count > 0) CmbDoctor.SelectedIndex = 0;
        if (CmbRoom.Items.Count > 0) CmbRoom.SelectedIndex = 0;
        DtpDate.SelectedDate = defaultDate;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (CmbPatient.SelectedItem is not Patient patient || CmbDoctor.SelectedItem is not Doctor doctor)
        {
            MessageBox.Show("يرجى اختيار المريض والطبيب.", "تنبيه");
            return;
        }

        if (!TimeSpan.TryParseExact(TxtTime.Text.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out var time))
        {
            MessageBox.Show("يرجى إدخال الوقت بصيغة صحيحة مثل 12:30 أو 17:00.", "تنبيه");
            return;
        }

        DateTime baseDate = (DtpDate.SelectedDate ?? DateTime.Today).Date;
        int.TryParse((CmbDuration.SelectedItem as ComboBoxItem)?.Content?.ToString(), out int duration);
        string statusTag = (CmbStatus.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Booked";
        Enum.TryParse<AppointmentStatus>(statusTag, out var status);

        AppointmentResult = new Appointment
        {
            PatientId = patient.PatientId,
            Patient = patient,
            DoctorId = doctor.DoctorId,
            Doctor = doctor,
            RoomId = (CmbRoom.SelectedItem as ClinicRoom)?.RoomId,
            Room = CmbRoom.SelectedItem as ClinicRoom,
            AppointmentDateTime = baseDate.Add(time),
            DurationMinutes = duration > 0 ? duration : 30,
            ProcedureType = CmbProcedure.Text.Trim(),
            Status = status,
            Notes = patient.FullName
        };

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}

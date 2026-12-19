using System.Diagnostics;
using DentistClinic.KeyGen.Data;
using DentistClinic.KeyGen.Services;

namespace DentistClinic.KeyGen.Forms;

public sealed class MainKeyGenForm : Form
{
    private readonly LicenseArchiveRepository _repository;
    private readonly string _privateKeyPath;
    private readonly string _publicKeyPath;

    private TextBox _txtHwid = null!;
    private TextBox _txtDoctorName = null!;
    private TextBox _txtClinicName = null!;
    private TextBox _txtPhone = null!;
    private ComboBox _cmbLicenseType = null!;
    private NumericUpDown _numSeats = null!;
    private DateTimePicker _dtpExpiry = null!;
    private CheckBox _chkTransfer = null!;
    private TextBox _txtNotes = null!;
    private TextBox _txtGeneratedKey = null!;
    private TextBox _txtSearch = null!;
    private DataGridView _gridArchive = null!;
    private Label _lblKeyStatus = null!;

    public MainKeyGenForm()
    {
        string baseDir = AppContext.BaseDirectory;
        string keysDir = Path.Combine(baseDir, "DeveloperKeys");
        Directory.CreateDirectory(keysDir);

        _privateKeyPath = Path.Combine(keysDir, "ClinicApp_PrivateKey.xml");
        _publicKeyPath = Path.Combine(keysDir, "ClinicApp_PublicKey.xml");
        _repository = new LicenseArchiveRepository(Path.Combine(baseDir, "KeyGenArchive.db"));

        InitializeUi();
        UpdateKeyStatusLabel();
        _ = LoadArchiveAsync();
    }

    private void InitializeUi()
    {
        Text = "أداة إصدار التراخيص المستقلة - نظام عيادتي (RSA-2048 KeyGen)";
        Size = new Size(1050, 740);
        StartPosition = FormStartPosition.CenterScreen;
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = true;
        BackColor = Color.FromArgb(245, 248, 250);
        Font = new Font("Segoe UI", 10F);

        var topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 62,
            BackColor = Color.FromArgb(13, 148, 136),
            Padding = new Padding(15, 10, 15, 10)
        };

        var lblTitle = new Label
        {
            Text = "مولد تراخيص عيادتي (خاص بالمطورة فقط)",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(20, 15)
        };

        _lblKeyStatus = new Label
        {
            ForeColor = Color.LightYellow,
            AutoSize = true,
            Location = new Point(420, 20)
        };

        var btnGenPair = new Button
        {
            Text = "توليد زوج مفاتيح RSA جديد",
            BackColor = Color.White,
            ForeColor = Color.FromArgb(13, 148, 136),
            FlatStyle = FlatStyle.Flat,
            Size = new Size(200, 36),
            Location = new Point(800, 12)
        };
        btnGenPair.Click += BtnGenerateKeyPair_Click;

        topPanel.Controls.AddRange([lblTitle, _lblKeyStatus, btnGenPair]);

        var formPanel = new GroupBox
        {
            Text = "بيانات الترخيص والعيادة",
            Dock = DockStyle.Top,
            Height = 285,
            Padding = new Padding(15)
        };

        _txtHwid = CreateLabeledTextBox(formPanel, "بصمة الجهاز (HWID):", 25, 32, 320);
        _txtDoctorName = CreateLabeledTextBox(formPanel, "اسم الطبيب:", 380, 32, 260);
        _txtClinicName = CreateLabeledTextBox(formPanel, "اسم العيادة:", 680, 32, 280);
        _txtPhone = CreateLabeledTextBox(formPanel, "رقم الهاتف:", 25, 92, 240);

        var lblType = new Label { Text = "نوع الرخصة:", Location = new Point(300, 92), AutoSize = true };
        _cmbLicenseType = new ComboBox
        {
            Location = new Point(300, 118),
            Width = 180,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cmbLicenseType.Items.AddRange(["Lifetime", "1Year", "CustomTrial"]);
        _cmbLicenseType.SelectedIndex = 0;
        _cmbLicenseType.SelectedIndexChanged += (_, _) =>
        {
            _dtpExpiry.Enabled = _cmbLicenseType.SelectedItem?.ToString() != "Lifetime";
            if (_cmbLicenseType.SelectedItem?.ToString() == "1Year")
                _dtpExpiry.Value = DateTime.Today.AddYears(1);
            else if (_cmbLicenseType.SelectedItem?.ToString() == "CustomTrial")
                _dtpExpiry.Value = DateTime.Today.AddDays(30);
        };

        var lblSeats = new Label { Text = "عدد المقاعد (الأجهزة):", Location = new Point(510, 92), AutoSize = true };
        _numSeats = new NumericUpDown
        {
            Location = new Point(510, 118),
            Width = 110,
            Minimum = 1,
            Maximum = 999,
            Value = 1
        };

        var lblExp = new Label { Text = "تاريخ الانتهاء:", Location = new Point(650, 92), AutoSize = true };
        _dtpExpiry = new DateTimePicker
        {
            Location = new Point(650, 118),
            Width = 170,
            Format = DateTimePickerFormat.Short,
            Enabled = false
        };

        _chkTransfer = new CheckBox
        {
            Text = "نقل رخصة لجهاز بديل",
            Location = new Point(840, 120),
            AutoSize = true
        };

        _txtNotes = CreateLabeledTextBox(formPanel, "ملاحظات الأرشفة (اختياري):", 25, 152, 460);

        var btnSign = new Button
        {
            Text = "توليد وحفظ مفتاح التفعيل",
            BackColor = Color.FromArgb(13, 148, 136),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(210, 38),
            Location = new Point(515, 174)
        };
        btnSign.Click += BtnSignLicense_Click;

        var btnCopy = new Button
        {
            Text = "نسخ المفتاح",
            BackColor = Color.FromArgb(30, 64, 175),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(120, 38),
            Location = new Point(740, 174)
        };
        btnCopy.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_txtGeneratedKey.Text))
            {
                Clipboard.SetText(_txtGeneratedKey.Text);
                MessageBox.Show("تم نسخ مفتاح التفعيل بنجاح.", "نسخ", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        };

        var btnWhatsApp = new Button
        {
            Text = "إرسال عبر واتساب",
            BackColor = Color.FromArgb(22, 163, 74),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(135, 38),
            Location = new Point(870, 174)
        };
        btnWhatsApp.Click += BtnSendWhatsApp_Click;

        _txtGeneratedKey = CreateLabeledTextBox(formPanel, "كود التفعيل الموقع رقمياً (License Key):", 25, 215, 980);
        _txtGeneratedKey.ReadOnly = true;
        _txtGeneratedKey.Font = new Font("Consolas", 9.5F);

        formPanel.Controls.AddRange([lblType, _cmbLicenseType, lblSeats, _numSeats, lblExp, _dtpExpiry, _chkTransfer, btnSign, btnCopy, btnWhatsApp]);

        var archivePanel = new GroupBox
        {
            Text = "أرشيف التراخيص والعملاء (لإعادة التفعيل الفوري بعد الفرمتة)",
            Dock = DockStyle.Fill,
            Padding = new Padding(12)
        };

        _txtSearch = new TextBox
        {
            PlaceholderText = "ابحث باسم الطبيب، العيادة، رقم الهاتف، أو بصمة الجهاز HWID...",
            Dock = DockStyle.Top,
            Height = 32
        };
        _txtSearch.TextChanged += async (_, _) => await LoadArchiveAsync();

        _gridArchive = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };
        _gridArchive.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _gridArchive.Rows[e.RowIndex].DataBoundItem is IssuedLicenseRecord item)
            {
                _txtGeneratedKey.Text = item.GeneratedLicenseKey;
                Clipboard.SetText(item.GeneratedLicenseKey);
                MessageBox.Show($"تم نسخ مفتاح ({item.ClinicName}) إلى الحافظة.", "تم النسخ");
            }
        };

        archivePanel.Controls.Add(_gridArchive);
        archivePanel.Controls.Add(_txtSearch);

        Controls.Add(archivePanel);
        Controls.Add(formPanel);
        Controls.Add(topPanel);
    }

    private static TextBox CreateLabeledTextBox(Control parent, string labelText, int x, int y, int width)
    {
        var label = new Label { Text = labelText, Location = new Point(x, y), AutoSize = true };
        var box = new TextBox { Location = new Point(x, y + 26), Width = width };
        parent.Controls.Add(label);
        parent.Controls.Add(box);
        return box;
    }

    private void UpdateKeyStatusLabel()
    {
        _lblKeyStatus.Text = File.Exists(_privateKeyPath)
            ? "حالة المفتاح الخاص: جاهز ومُحمّل بأمان"
            : "تنبيه: يرجى توليد زوج مفاتيح RSA أولاً";
    }

    private void BtnGenerateKeyPair_Click(object? sender, EventArgs e)
    {
        if (File.Exists(_privateKeyPath))
        {
            var confirm = MessageBox.Show(
                "يوجد زوج مفاتيح حالي! إعادة التوليد ستلغي التوافق مع التراخيص السابقة. هل أنتِ متأكدة؟",
                "تحذير أمني",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;
        }

        var (publicXml, privateXml) = RsaKeyPairService.GenerateNewKeyPair();
        File.WriteAllText(_publicKeyPath, publicXml);
        File.WriteAllText(_privateKeyPath, privateXml);
        UpdateKeyStatusLabel();

        MessageBox.Show(
            $"تم توليد زوج المفاتيح RSA-2048 بنجاح في:\n{_privateKeyPath}\n\nانسخي محتوى ClinicApp_PublicKey.xml وضعيه داخل برنامج العيادة.",
            "تم التوليد",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private async void BtnSignLicense_Click(object? sender, EventArgs e)
    {
        try
        {
            if (!File.Exists(_privateKeyPath))
            {
                MessageBox.Show("يرجى توليد زوج مفاتيح RSA أولاً.", "مفتاح مفقود", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string privateKeyXml = await File.ReadAllTextAsync(_privateKeyPath);
            string licenseType = _cmbLicenseType.SelectedItem?.ToString() ?? "Lifetime";
            DateTime? expiry = licenseType == "Lifetime" ? null : _dtpExpiry.Value.Date;
            int seats = (int)_numSeats.Value;

            string token = RsaKeyPairService.SignLicenseToken(
                _txtHwid.Text,
                _txtClinicName.Text,
                _txtDoctorName.Text,
                licenseType,
                seats,
                expiry,
                privateKeyXml);

            _txtGeneratedKey.Text = token;

            await _repository.InsertAsync(new IssuedLicenseRecord
            {
                DoctorName = _txtDoctorName.Text.Trim(),
                ClinicName = _txtClinicName.Text.Trim(),
                PhoneNumber = _txtPhone.Text.Trim(),
                HardwareId = _txtHwid.Text.Trim().ToUpperInvariant(),
                LicenseType = licenseType,
                MaxAllowedSeats = seats,
                IssueDate = DateTime.UtcNow,
                ExpirationDate = expiry,
                GeneratedLicenseKey = token,
                IsTransfer = _chkTransfer.Checked,
                Notes = _txtNotes.Text.Trim()
            });

            await LoadArchiveAsync();
            MessageBox.Show("تم توقيع مفتاح التفعيل وحفظه في أرشيف العملاء بنجاح.", "نجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"تعذر توليد المفتاح: {ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BtnSendWhatsApp_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_txtPhone.Text) || string.IsNullOrWhiteSpace(_txtGeneratedKey.Text))
        {
            MessageBox.Show("يرجى التأكد من إدخال رقم الهاتف وتوليد المفتاح أولاً.");
            return;
        }

        string phone = new string(_txtPhone.Text.Where(char.IsDigit).ToArray());
        if (phone.StartsWith("07")) phone = "964" + phone[1..];
        string msg = Uri.EscapeDataString($"مرحباً د. {_txtDoctorName.Text}، إليك كود التفعيل الخاص بعيادة ({_txtClinicName.Text}):\n\n{_txtGeneratedKey.Text}");

        Process.Start(new ProcessStartInfo($"https://wa.me/{phone}?text={msg}") { UseShellExecute = true });
    }

    private async Task LoadArchiveAsync()
    {
        var items = await _repository.SearchAsync(_txtSearch.Text);
        _gridArchive.DataSource = items;
    }
}

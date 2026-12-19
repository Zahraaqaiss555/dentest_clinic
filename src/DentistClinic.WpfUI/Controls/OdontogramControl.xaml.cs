using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Enums;

namespace DentistClinic.WpfUI.Controls;

public partial class OdontogramControl : UserControl
{
    public static readonly DependencyProperty TreatmentsProperty =
        DependencyProperty.Register(
            nameof(Treatments),
            typeof(IEnumerable<ToothTreatment>),
            typeof(OdontogramControl),
            new PropertyMetadata(null, OnTreatmentsChanged));

    public IEnumerable<ToothTreatment>? Treatments
    {
        get => (IEnumerable<ToothTreatment>?)GetValue(TreatmentsProperty);
        set => SetValue(TreatmentsProperty, value);
    }

    public event Action<int, string?>? ToothClicked;
    public event Action<int>? ToothDoubleClicked;

    private static readonly int[] AdultUpperFdi = [18, 17, 16, 15, 14, 13, 12, 11, 21, 22, 23, 24, 25, 26, 27, 28];
    private static readonly int[] AdultLowerFdi = [48, 47, 46, 45, 44, 43, 42, 41, 31, 32, 33, 34, 35, 36, 37, 38];

    private static readonly int[] PediatricUpperFdi = [55, 54, 53, 52, 51, 61, 62, 63, 64, 65];
    private static readonly int[] PediatricLowerFdi = [85, 84, 83, 82, 81, 71, 72, 73, 74, 75];

    public OdontogramControl()
    {
        InitializeComponent();
        RenderArch();
    }

    private static void OnTreatmentsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is OdontogramControl control)
            control.RenderArch();
    }

    private void DentitionMode_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) RenderArch();
    }

    private void RenderArch()
    {
        if (UpperArchGrid == null || LowerArchGrid == null) return;

        UpperArchGrid.Children.Clear();
        LowerArchGrid.Children.Clear();

        bool isPediatric = RbPediatric?.IsChecked == true;
        int[] upper = isPediatric ? PediatricUpperFdi : AdultUpperFdi;
        int[] lower = isPediatric ? PediatricLowerFdi : AdultLowerFdi;

        UpperArchGrid.Columns = upper.Length;
        LowerArchGrid.Columns = lower.Length;

        var treatmentLookup = (Treatments ?? Array.Empty<ToothTreatment>())
            .GroupBy(t => t.ToothNumber)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.TreatmentDate).First());

        foreach (int toothNum in upper)
        {
            treatmentLookup.TryGetValue(toothNum, out var tx);
            UpperArchGrid.Children.Add(BuildFiveSurfaceToothTile(toothNum, tx, isUpper: true));
        }

        foreach (int toothNum in lower)
        {
            treatmentLookup.TryGetValue(toothNum, out var tx);
            LowerArchGrid.Children.Add(BuildFiveSurfaceToothTile(toothNum, tx, isUpper: false));
        }
    }

    private UIElement BuildFiveSurfaceToothTile(int toothNumber, ToothTreatment? treatment, bool isUpper)
    {
        ToothStatus status = treatment?.ToothStatus ?? ToothStatus.Healthy;
        Brush statusBrush = GetStatusBrush(status);
        string surfaces = treatment?.SurfacesAffected?.ToUpperInvariant() ?? string.Empty;
        bool hasSpecificSurfaces = surfaces.Length > 0 && status != ToothStatus.Healthy && status != ToothStatus.Extracted;

        var root = new StackPanel
        {
            Margin = new Thickness(2),
            Width = 36,
            Cursor = Cursors.Hand
        };

        var numText = new TextBlock
        {
            Text = toothNumber.ToString(),
            HorizontalAlignment = HorizontalAlignment.Center,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(51, 65, 85))
        };

        // رسم 5 أسطح تشريحية تفاعلية (B=أعلى، L=أسفل، M=يسار، D=يمين، O=وسط)
        var canvas = new Canvas { Width = 32, Height = 32, Margin = new Thickness(2) };
        var stroke = new SolidColorBrush(Color.FromRgb(100, 116, 139));

        Brush SurfaceFill(string code)
        {
            if (status == ToothStatus.Healthy) return Brushes.White;
            if (!hasSpecificSurfaces) return statusBrush;
            return surfaces.Contains(code) ? statusBrush : Brushes.White;
        }

        void AddSurfacePolygon(string code, PointCollection points)
        {
            var poly = new Polygon
            {
                Points = points,
                Fill = SurfaceFill(code),
                Stroke = stroke,
                StrokeThickness = 1,
                ToolTip = $"السن {toothNumber} — السطح ({code})"
            };
            poly.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                if (e.ClickCount == 2)
                    ToothDoubleClicked?.Invoke(toothNumber);
                else
                    ToothClicked?.Invoke(toothNumber, code);
            };
            canvas.Children.Add(poly);
        }

        // Buccal / Facial (Top trapezoid)
        AddSurfacePolygon("B", [new(0, 0), new(32, 0), new(23, 9), new(9, 9)]);
        // Lingual / Palatal (Bottom trapezoid)
        AddSurfacePolygon("L", [new(9, 23), new(23, 23), new(32, 32), new(0, 32)]);
        // Mesial (Left trapezoid)
        AddSurfacePolygon("M", [new(0, 0), new(9, 9), new(9, 23), new(0, 32)]);
        // Distal (Right trapezoid)
        AddSurfacePolygon("D", [new(32, 0), new(32, 32), new(23, 23), new(23, 9)]);
        // Occlusal / Incisal (Center square)
        AddSurfacePolygon("O", [new(9, 9), new(23, 9), new(23, 23), new(9, 23)]);

        if (status == ToothStatus.Extracted)
        {
            canvas.Children.Add(new Line { X1 = 3, Y1 = 3, X2 = 29, Y2 = 29, Stroke = Brushes.DimGray, StrokeThickness = 2 });
            canvas.Children.Add(new Line { X1 = 29, Y1 = 3, X2 = 3, Y2 = 29, Stroke = Brushes.DimGray, StrokeThickness = 2 });
        }

        root.ToolTip = treatment != null
            ? $"السن {toothNumber} (FDI) | الأسطح: {(string.IsNullOrWhiteSpace(surfaces) ? "كامل السن" : surfaces)}\nالإجراء: {treatment.ProcedureDone}\nالتشخيص: {treatment.Diagnosis}\nالكلفة: {treatment.Cost:N0} د.ع"
            : $"السن {toothNumber} (FDI) - سليم (انقر مرتين لتوثيق جلسة)";

        if (isUpper)
        {
            root.Children.Add(numText);
            root.Children.Add(canvas);
        }
        else
        {
            root.Children.Add(canvas);
            root.Children.Add(numText);
        }

        return root;
    }

    private static Brush GetStatusBrush(ToothStatus status) => status switch
    {
        ToothStatus.Decay => new SolidColorBrush(Color.FromRgb(239, 68, 68)),         // أحمر
        ToothStatus.InProgress => new SolidColorBrush(Color.FromRgb(245, 158, 11)),   // أصفر
        ToothStatus.Completed => new SolidColorBrush(Color.FromRgb(16, 185, 129)),    // أخضر
        ToothStatus.Extracted => new SolidColorBrush(Color.FromRgb(148, 163, 184)),   // رمادي
        ToothStatus.CrownOrImplant => new SolidColorBrush(Color.FromRgb(37, 99, 235)),// أزرق
        _ => Brushes.White
    };
}

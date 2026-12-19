using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DentistClinic.Infrastructure.Imaging;
using Microsoft.Win32;

namespace DentistClinic.WpfUI.Controls;

public partial class XRayViewerWindow : Window
{
    private Point _panOrigin;
    private bool _isPanning;
    private readonly string _imagePath;
    private BitmapSource? _originalBitmap;
    private BitmapSource? _invertedBitmap;

    public XRayViewerWindow(string imagePath)
    {
        InitializeComponent();
        _imagePath = imagePath;
        Loaded += async (_, _) => await LoadImageAsync();
    }

    private async Task LoadImageAsync()
    {
        _originalBitmap = await FastImageLoader.LoadXRayImageAsync(_imagePath);
        if (_originalBitmap != null)
            XRayImage.Source = _originalBitmap;
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => ScaleAroundCenter(1.2);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => ScaleAroundCenter(0.8);
    private void ResetZoom_Click(object sender, RoutedEventArgs e) => ImgMatrixTransform.Matrix = Matrix.Identity;

    private void ScaleAroundCenter(double factor)
    {
        var m = ImgMatrixTransform.Matrix;
        m.ScaleAt(factor, factor, XRayImage.ActualWidth / 2, XRayImage.ActualHeight / 2);
        ImgMatrixTransform.Matrix = m;
    }

    private void Canvas_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        double scale = e.Delta > 0 ? 1.15 : 0.87;
        Point pos = e.GetPosition(XRayImage);
        var m = ImgMatrixTransform.Matrix;
        m.ScaleAt(scale, scale, pos.X, pos.Y);
        ImgMatrixTransform.Matrix = m;
    }

    private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isPanning = true;
        _panOrigin = e.GetPosition(this);
        Mouse.Capture((IInputElement)sender);
    }

    private void Canvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isPanning = false;
        Mouse.Capture(null);
    }

    private void Canvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning) return;
        Point current = e.GetPosition(this);
        Vector delta = current - _panOrigin;
        _panOrigin = current;

        var m = ImgMatrixTransform.Matrix;
        m.Translate(delta.X, delta.Y);
        ImgMatrixTransform.Matrix = m;
    }

    private void Invert_Changed(object sender, RoutedEventArgs e)
    {
        if (_originalBitmap == null) return;
        if (ChkInvert.IsChecked == true)
        {
            _invertedBitmap ??= CreateInvertedBitmap(_originalBitmap);
            XRayImage.Source = _invertedBitmap;
        }
        else
        {
            XRayImage.Source = _originalBitmap;
        }
    }

    private void Brightness_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (XRayImage != null)
            XRayImage.Opacity = Math.Clamp(e.NewValue, 0.3, 1.0);
    }

    private async void CompareImage_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "اختيار صورة أشعة للمقارنة (قبل / بعد العلاج)",
            Filter = "صور الأشعة|*.jpg;*.jpeg;*.png;*.bmp"
        };
        if (dlg.ShowDialog() != true) return;

        var bmp = await FastImageLoader.LoadXRayImageAsync(dlg.FileName);
        if (bmp != null)
        {
            CompareXRayImage.Source = bmp;
            CompareColumn.Width = new GridLength(1, GridUnitType.Star);
        }
    }

    private static BitmapSource CreateInvertedBitmap(BitmapSource source)
    {
        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int width = converted.PixelWidth;
        int height = converted.PixelHeight;
        int stride = width * 4;
        byte[] pixels = new byte[height * stride];
        converted.CopyPixels(pixels, stride, 0);

        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = (byte)(255 - pixels[i]);         // B
            pixels[i + 1] = (byte)(255 - pixels[i + 1]); // G
            pixels[i + 2] = (byte)(255 - pixels[i + 2]); // R
        }

        var result = BitmapSource.Create(width, height, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }
}

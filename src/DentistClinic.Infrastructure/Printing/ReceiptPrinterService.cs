using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DentistClinic.Application.Interfaces;
using DentistClinic.Domain.Entities;

namespace DentistClinic.Infrastructure.Printing;

/// <summary>
/// خدمة طباعة وصولات القبض (حراري 80mm أو A5) وتقرير الإغلاق المالي اليومي باستخدام WPF FlowDocument.
/// </summary>
public sealed class ReceiptPrinterService : IReceiptPrinterService
{
    public void PrintPaymentReceipt(
        ClinicSettings settings,
        Patient patient,
        BillingPayment payment,
        decimal remainingPlanBalance,
        bool thermal80mm = true)
    {
        double pageWidth = thermal80mm ? 302.0 : 559.0; // 80mm ~ 302 DIP, A5 ~ 559 DIP
        var doc = new FlowDocument
        {
            FlowDirection = FlowDirection.RightToLeft,
            PageWidth = pageWidth,
            PagePadding = new Thickness(thermal80mm ? 10 : 24),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = thermal80mm ? 11.5 : 13
        };

        AddClinicHeader(doc, settings, thermal80mm);

        doc.Blocks.Add(new Paragraph(new Run("وصل قبض مالي")
        {
            FontWeight = FontWeights.Bold,
            FontSize = thermal80mm ? 14 : 18
        })
        {
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 6, 0, 8)
        });

        var infoPara = new Paragraph { Margin = new Thickness(0, 2, 0, 8) };
        infoPara.Inlines.Add(new Run($"رقم الوصل: {payment.InvoiceNumber}\n"));
        infoPara.Inlines.Add(new Run($"التاريخ: {payment.PaymentDate:yyyy/MM/dd hh:mm tt}\n"));
        infoPara.Inlines.Add(new Run($"المريض: {patient.FullName} (ملف: {patient.FileNumber})\n"));
        infoPara.Inlines.Add(new Run($"طريقة الدفع: {payment.PaymentMethod}\n"));
        doc.Blocks.Add(infoPara);

        var amountBox = new Paragraph
        {
            Background = new SolidColorBrush(Color.FromRgb(240, 253, 250)),
            Padding = new Thickness(8),
            Margin = new Thickness(0, 4, 0, 8)
        };
        amountBox.Inlines.Add(new Run($"المبلغ المدفوع: {payment.AmountPaid:N0} د.ع\n") { FontWeight = FontWeights.Bold });
        amountBox.Inlines.Add(new Run($"المتبقي في الذمة: {Math.Max(0, remainingPlanBalance):N0} د.ع") { FontWeight = FontWeights.SemiBold });
        doc.Blocks.Add(amountBox);

        if (!string.IsNullOrWhiteSpace(payment.Notes))
        {
            doc.Blocks.Add(new Paragraph(new Run($"ملاحظات: {payment.Notes}")) { FontSize = 10.5 });
        }

        doc.Blocks.Add(new Paragraph(new Run("شكراً لزيارتكم — نتمنى لكم دوام الصحة")
        {
            FontSize = 10.5,
            Foreground = Brushes.Gray
        })
        {
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 10, 0, 0)
        });

        ShowPrintDialog(doc, $"وصل قبض {payment.InvoiceNumber}");
    }

    public void PrintDailyClosingReport(
        ClinicSettings settings,
        DateTime reportDate,
        decimal totalReceipts,
        decimal totalExpenses,
        decimal netCashbox,
        IReadOnlyList<BillingPayment> dayPayments,
        IReadOnlyList<DailyExpense> dayExpenses)
    {
        var doc = new FlowDocument
        {
            FlowDirection = FlowDirection.RightToLeft,
            PageWidth = 793.0, // A4
            PagePadding = new Thickness(32),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12.5
        };

        AddClinicHeader(doc, settings, thermal80mm: false);

        doc.Blocks.Add(new Paragraph(new Run($"تقرير الإغلاق المالي اليومي — {reportDate:yyyy/MM/dd}")
        {
            FontSize = 18,
            FontWeight = FontWeights.Bold
        })
        {
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 10, 0, 14)
        });

        var summary = new Paragraph { Margin = new Thickness(0, 0, 0, 12) };
        summary.Inlines.Add(new Run($"إجمالي المقبوضات: {totalReceipts:N0} د.ع   |   ") { FontWeight = FontWeights.Bold });
        summary.Inlines.Add(new Run($"إجمالي المصروفات: {totalExpenses:N0} د.ع   |   ") { FontWeight = FontWeights.Bold });
        summary.Inlines.Add(new Run($"صافي الصندوق: {netCashbox:N0} د.ع") { FontWeight = FontWeights.Bold, Foreground = Brushes.Teal });
        doc.Blocks.Add(summary);

        doc.Blocks.Add(new Paragraph(new Run($"تفاصيل المقبوضات ({dayPayments.Count} حركة):") { FontWeight = FontWeights.Bold }));
        var payList = new List();
        foreach (var p in dayPayments)
        {
            payList.ListItems.Add(new ListItem(new Paragraph(
                new Run($"{p.InvoiceNumber} — مريض #{p.PatientId} — {p.AmountPaid:N0} د.ع ({p.PaymentMethod})"))));
        }
        doc.Blocks.Add(payList);

        doc.Blocks.Add(new Paragraph(new Run($"تفاصيل المصروفات ({dayExpenses.Count} حركة):") { FontWeight = FontWeights.Bold }));
        var expList = new List();
        foreach (var ex in dayExpenses)
        {
            expList.ListItems.Add(new ListItem(new Paragraph(
                new Run($"{ex.Category} — {ex.Amount:N0} د.ع ({ex.Notes})"))));
        }
        doc.Blocks.Add(expList);

        ShowPrintDialog(doc, $"تقرير الإغلاق اليومي {reportDate:yyyy-MM-dd}");
    }

    private static void AddClinicHeader(FlowDocument doc, ClinicSettings settings, bool thermal80mm)
    {
        if (!string.IsNullOrWhiteSpace(settings.LogoPath) && File.Exists(settings.LogoPath))
        {
            try
            {
                var bmp = new BitmapImage(new Uri(settings.LogoPath));
                var img = new Image { Source = bmp, Height = thermal80mm ? 46 : 64, Stretch = Stretch.Uniform };
                doc.Blocks.Add(new BlockUIContainer(img) { TextAlignment = TextAlignment.Center });
            }
            catch
            {
                // تجاهل خطأ تحميل الشعار إن كان معطوباً
            }
        }

        var header = new Paragraph { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 2, 0, 6) };
        header.Inlines.Add(new Run($"{settings.ClinicName}\n") { FontSize = thermal80mm ? 14 : 18, FontWeight = FontWeights.Bold });
        if (!string.IsNullOrWhiteSpace(settings.ClinicPhone))
            header.Inlines.Add(new Run($"هاتف: {settings.ClinicPhone}\n") { FontSize = 11 });
        if (!string.IsNullOrWhiteSpace(settings.ClinicAddress))
            header.Inlines.Add(new Run($"{settings.ClinicAddress}\n") { FontSize = 10.5, Foreground = Brushes.DimGray });
        doc.Blocks.Add(header);
    }

    private static void ShowPrintDialog(FlowDocument doc, string jobTitle)
    {
        var dlg = new PrintDialog();
        if (dlg.ShowDialog() == true)
        {
            IDocumentPaginatorSource paginatorSource = doc;
            dlg.PrintDocument(paginatorSource.DocumentPaginator, jobTitle);
        }
    }
}

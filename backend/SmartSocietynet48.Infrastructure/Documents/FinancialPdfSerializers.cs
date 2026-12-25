using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Payments;
using SmartSociety.Domain.Dates;
using static SmartSocietynet48.Infrastructure.Documents.PdfSerializerHelpers;

namespace SmartSocietynet48.Infrastructure.Documents
{
    public static class InvoicePdfSerializer
    {
        private static readonly float[] ChargeColumnWidths =
            { 87.17f, 87.17f, 87.17f, 87.17f, 87.17f, 87.15f };

        public static byte[] Serialize(
            InvoiceDetail invoice, InvoicePaymentRequestRecord? paymentRequest = null)
        {
            var pdf = new SocietyDocumentPdf();
            DrawHeader(pdf, invoice);
            DrawInvoiceDetails(pdf, invoice);
            pdf.Advance(11);
            DrawChargeTableHeader(pdf);

            var number = 1;
            foreach (var line in invoice.Lines)
            {
                var description = string.IsNullOrWhiteSpace(line.RuleName) ||
                    string.Equals(line.Category, line.RuleName, StringComparison.OrdinalIgnoreCase)
                    ? line.Category : line.Category + " - " + line.RuleName;
                var descriptionLines = SocietyDocumentPdf.Wrap(
                    description, ChargeColumnWidths[1] - 10, 9);
                var rowHeight = Math.Max(24, descriptionLines.Count * 11 + 8);
                if (pdf.WouldOverflow(rowHeight))
                {
                    pdf.StartPage();
                    DrawHeader(pdf, invoice, true);
                    DrawChargeTableHeader(pdf);
                }
                DrawChargeRow(pdf, number++, descriptionLines, line, rowHeight);
            }
            if (invoice.Lines.Count == 0)
            {
                if (pdf.WouldOverflow(24))
                {
                    pdf.StartPage();
                    DrawHeader(pdf, invoice, true);
                    DrawChargeTableHeader(pdf);
                }
                DrawEmptyChargeRow(pdf);
            }

            if (pdf.WouldOverflow(170))
            {
                pdf.StartPage();
                DrawHeader(pdf, invoice, true);
            }
            pdf.Advance(11);
            DrawTotals(pdf, invoice);
            DrawAmountInWords(pdf, invoice);
            if (paymentRequest != null)
                DrawPaymentQr(pdf, invoice, paymentRequest);
            DrawNotesArea(pdf, invoice);
            return pdf.Build();
        }

        private static void DrawHeader(
            SocietyDocumentPdf pdf, InvoiceDetail invoice, bool continued = false)
        {
            pdf.DrawSocietyHeader(
                invoice.SocietyName, invoice.SocietyAddress, "Maintenance Bill", continued);
        }

        private static void DrawInvoiceDetails(
            SocietyDocumentPdf pdf, InvoiceDetail invoice)
        {
            pdf.DrawDetailsRow(Fields(
                "Bill No.", invoice.Id.ToString("D"),
                "Bill date", FormatDate(invoice.IssueDate)), 0.15f);
            pdf.DrawDetailsRow(Fields(
                "Member", invoice.OwnerNames.Count == 0
                    ? "-" : string.Join(", ", invoice.OwnerNames),
                "Flat No.", invoice.FlatIdentifier), 0.15f);
            pdf.DrawDetailsRow(Fields(
                "Due date", FormatDate(invoice.DueDate),
                "Billing period",
                FormatDate(invoice.PeriodStartDate) + " - " + FormatDate(invoice.PeriodEndDate)),
                0.15f);
        }

        private static void DrawChargeTableHeader(SocietyDocumentPdf pdf)
        {
            DrawTableHeader(pdf, ChargeColumnWidths,
                new[] { "Sr. No.", "Description", "Qty.", "Rate", "Amount", "Tax" });
        }

        private static void DrawChargeRow(
            SocietyDocumentPdf pdf, int number, IReadOnlyList<string> descriptionLines,
            InvoiceLineRecord line, float height)
        {
            var widths = ChargeColumnWidths;
            var top = pdf.Y;
            pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
            DrawVerticals(pdf, widths, top, height);
            var baseline = top - 15;
            pdf.DrawText(number.ToString(CultureInfo.InvariantCulture),
                SocietyDocumentPdf.Left + 5, baseline);
            for (var index = 0; index < descriptionLines.Count; index++)
                pdf.DrawText(descriptionLines[index],
                    SocietyDocumentPdf.Left + widths[0] + 5, baseline - index * 11);
            var x = SocietyDocumentPdf.Left + widths[0] + widths[1];
            pdf.DrawRightText(line.Quantity.ToString(
                "0.####", CultureInfo.InvariantCulture), x + widths[2] - 5, baseline);
            x += widths[2];
            pdf.DrawRightText(line.UnitRate.ToString(
                "0.##", CultureInfo.InvariantCulture), x + widths[3] - 5, baseline);
            x += widths[3];
            pdf.DrawRightText(line.Amount.ToString(
                "0.##", CultureInfo.InvariantCulture), x + widths[4] - 5, baseline);
            x += widths[4];
            pdf.DrawRightText(line.TaxAmount.ToString(
                "0.##", CultureInfo.InvariantCulture), x + widths[5] - 5, baseline);
            pdf.Advance(height);
        }

        private static void DrawEmptyChargeRow(SocietyDocumentPdf pdf)
        {
            const float height = 24;
            var top = pdf.Y;
            pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
            pdf.DrawText("No charge lines.", SocietyDocumentPdf.Left + 7, top - 15);
            pdf.Advance(height);
        }

        private static void DrawTotals(SocietyDocumentPdf pdf, InvoiceDetail invoice)
        {
            DrawTotalRow(pdf, "Subtotal", FormatMoney(invoice.Subtotal), invoice.Currency);
            if (invoice.TaxTotal > 0)
                DrawTotalRow(pdf, "Tax", FormatMoney(invoice.TaxTotal), invoice.Currency);
            DrawTotalRow(pdf, "Bill total", FormatMoney(invoice.Total), invoice.Currency);
            DrawTotalRow(pdf, "Outstanding on bill charges",
                FormatMoney(invoice.OriginalOutstanding), invoice.Currency);
            if (invoice.Penalty.Due > 0)
                DrawTotalRow(pdf, "Penalty due (including tax)",
                    FormatMoney(invoice.Penalty.Due), invoice.Currency);
            if (invoice.Penalty.MissedMonths > 0 || invoice.Penalty.Accrued > 0 ||
                invoice.Penalty.Settled > 0 || invoice.Penalty.Tax > 0)
            {
                DrawTotalsNote(pdf,
                    "Penalty: " + invoice.Penalty.MissedMonths.ToString(
                        CultureInfo.InvariantCulture) + " missed month(s), accrued " +
                    FormatMoney(invoice.Penalty.Accrued) + ", settled " +
                    FormatMoney(invoice.Penalty.Settled) + ", tax " +
                    FormatMoney(invoice.Penalty.Tax) + ", as of " +
                    FormatDate(invoice.Penalty.AsOfDate));
            }
            DrawTotalRow(pdf, "Total payable", FormatMoney(invoice.TotalPayable),
                invoice.Currency, true);
        }

        private static void DrawTotalsNote(
            SocietyDocumentPdf pdf, string text)
        {
            var left = SocietyDocumentPdf.Left + SocietyDocumentPdf.Width -
                SocietyDocumentPdf.TotalsWidth;
            var lines = SocietyDocumentPdf.Wrap(
                text, SocietyDocumentPdf.TotalsWidth - 10, 9);
            var height = lines.Count * 12 + 8;
            var top = pdf.Y;
            pdf.DrawRect(left, top, SocietyDocumentPdf.TotalsWidth, height);
            var baseline = top - 15;
            foreach (var line in lines)
            {
                pdf.DrawText(line, left + 5, baseline, 9);
                baseline -= 12;
            }
            pdf.Advance(height);
        }

        private static void DrawAmountInWords(
            SocietyDocumentPdf pdf, InvoiceDetail invoice)
        {
            DrawAmountInWordsBox(pdf, invoice.SocietyName, invoice.SocietyAddress,
                "Maintenance Bill", invoice.AmountInWords);
        }

        private static void DrawPaymentQr(
            SocietyDocumentPdf pdf, InvoiceDetail invoice,
            InvoicePaymentRequestRecord request)
        {
            const float qrSize = 132;
            const float labelHeight = 48;
            var requiredHeight = qrSize + labelHeight + 8;
            if (pdf.WouldOverflow(requiredHeight + 44))
            {
                pdf.StartPage();
                DrawHeader(pdf, invoice, true);
            }
            var top = pdf.Y;
            pdf.DrawText("Pay this invoice with UPI",
                SocietyDocumentPdf.Left, top - 12, 9, true);
            pdf.DrawText("Amount: " + request.Currency + " " + request.Amount,
                SocietyDocumentPdf.Left, top - 26);
            pdf.DrawText("Reference: " + request.Reference,
                SocietyDocumentPdf.Left, top - 40);
            pdf.DrawQrCode(request.UpiUri, SocietyDocumentPdf.Left, top - labelHeight, qrSize);
            pdf.Advance(requiredHeight);
        }

        private static void DrawNotesArea(SocietyDocumentPdf pdf, InvoiceDetail invoice)
        {
            DrawNotesBox(pdf, invoice.SocietyName, invoice.SocietyAddress,
                "Maintenance Bill",
                "Please ensure that the payment is made by the due date to avoid any late " +
                "fees. For any queries, please contact management committe.");
        }

        private static IReadOnlyList<Tuple<string, string>> Fields(
            string label1, string value1, string label2, string value2)
        {
            return new[]
            {
                Tuple.Create(label1, value1),
                Tuple.Create(label2, value2)
            };
        }
    }

    public static class ReceiptPdfSerializer
    {
        private static readonly float[] AllocationColumnWidths =
            { 261.5f, 87.17f, 174.33f };

        public static byte[] Serialize(PaymentReceiptDetail receipt)
        {
            var pdf = new SocietyDocumentPdf();
            DrawHeader(pdf, receipt);
            DrawReceiptDetails(pdf, receipt);
            pdf.Advance(11);
            DrawAllocationTableHeader(pdf);

            foreach (var allocation in receipt.Allocations)
            {
                var rowHeight = Math.Max(25, SocietyDocumentPdf.Wrap(
                    allocation.BillNo, AllocationColumnWidths[0] - 12, 9).Count * 12 + 8);
                if (pdf.WouldOverflow(rowHeight))
                {
                    pdf.StartPage();
                    DrawHeader(pdf, receipt, true);
                    DrawAllocationTableHeader(pdf);
                }
                DrawAllocationRow(pdf, allocation, rowHeight, receipt.Currency);
            }
            if (receipt.Allocations.Count == 0)
            {
                const float rowHeight = 24;
                var top = pdf.Y;
                pdf.DrawRect(
                    SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, rowHeight);
                pdf.DrawText(
                    "No bill allocation.", SocietyDocumentPdf.Left + 6, top - 15, 9);
                pdf.Advance(rowHeight);
            }

            if (pdf.WouldOverflow(150))
            {
                pdf.StartPage();
                DrawHeader(pdf, receipt, true);
            }
            pdf.Advance(11);
            DrawReceiptTotals(pdf, receipt);
            DrawAmountInWords(pdf, receipt);
            DrawNotesArea(pdf, receipt);
            return pdf.Build();
        }

        private static void DrawHeader(
            SocietyDocumentPdf pdf, PaymentReceiptDetail receipt, bool continued = false)
        {
            pdf.DrawSocietyHeader(
                receipt.SocietyName, receipt.SocietyAddress, "Payment Receipt", continued);
        }

        private static void DrawReceiptDetails(
            SocietyDocumentPdf pdf, PaymentReceiptDetail receipt)
        {
            pdf.DrawDetailsRow(Fields(
                "Receipt No.", receipt.Id.ToString("D"),
                "Receipt date", FormatDate(receipt.Date)), 0.15f);
            pdf.DrawDetailsRow(Fields(
                "Member", receipt.OwnerNames.Count == 0
                    ? "-" : string.Join(", ", receipt.OwnerNames),
                "Flat No.", receipt.FlatIdentifier), 0.15f);
            pdf.DrawDetailsRow(Fields(
                "Payer", receipt.PayerReference,
                "Mode of payment", receipt.Mode), 0.15f);
            if (!string.IsNullOrWhiteSpace(receipt.ExternalReference))
                pdf.DrawDetailsRow(new[]
                {
                    Tuple.Create("Payment reference", receipt.ExternalReference)
                }, 0.15f);
        }

        private static void DrawAllocationTableHeader(SocietyDocumentPdf pdf)
        {
            DrawTableHeader(pdf, AllocationColumnWidths,
                new[] { "Bill No.", "Amount adjusted", "Penalty adjusted" });
        }

        private static void DrawAllocationRow(
            SocietyDocumentPdf pdf, PaymentReceiptAllocationRecord allocation,
            float height, string currency)
        {
            var widths = AllocationColumnWidths;
            var top = pdf.Y;
            pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
            DrawVerticals(pdf, widths, top, height);
            var baseline = top - 15;
            var billLines = SocietyDocumentPdf.Wrap(allocation.BillNo, widths[0] - 12, 9);
            for (var index = 0; index < billLines.Count; index++)
                pdf.DrawText(billLines[index], SocietyDocumentPdf.Left + 6,
                    baseline - index * 12, 9);
            var amountColumn = SocietyDocumentPdf.Left + widths[0];
            pdf.DrawRightCurrencyText(allocation.Amount, currency,
                amountColumn + widths[1] - 6, baseline, 9);
            var penaltyColumn = amountColumn + widths[1];
            pdf.DrawRightCurrencyText(allocation.PenaltySettled, currency,
                penaltyColumn + widths[2] - 6, baseline, 9);
            pdf.Advance(height);
        }

        private static void DrawReceiptTotals(
            SocietyDocumentPdf pdf, PaymentReceiptDetail receipt)
        {
            DrawTotalRow(pdf, "Amount received", receipt.Amount, receipt.Currency, true);
            decimal penalty;
            if (decimal.TryParse(receipt.PenaltySettled, NumberStyles.Number,
                    CultureInfo.InvariantCulture, out penalty) && penalty > 0)
                DrawTotalRow(pdf, "Penalty adjusted", receipt.PenaltySettled, receipt.Currency);
            decimal outstanding;
            if (decimal.TryParse(receipt.ResultingBalance, NumberStyles.Number,
                    CultureInfo.InvariantCulture, out outstanding) && outstanding > 0)
                DrawTotalRow(pdf, "Outstanding after payment",
                    receipt.ResultingBalance, receipt.Currency);
            decimal advance;
            if (decimal.TryParse(receipt.Advance, NumberStyles.Number,
                    CultureInfo.InvariantCulture, out advance) && advance > 0)
                DrawTotalRow(pdf, "Advance retained", receipt.Advance, receipt.Currency);
        }

        private static void DrawAmountInWords(
            SocietyDocumentPdf pdf, PaymentReceiptDetail receipt)
        {
            DrawAmountInWordsBox(pdf, receipt.SocietyName, receipt.SocietyAddress,
                "Payment Receipt", receipt.AmountInWords);
        }

        private static void DrawNotesArea(
            SocietyDocumentPdf pdf, PaymentReceiptDetail receipt)
        {
            DrawNotesBox(pdf, receipt.SocietyName, receipt.SocietyAddress,
                "Payment Receipt",
                "Please retain this receipt for your records. For any queries, please " +
                "contact management committe.");
        }

        private static IReadOnlyList<Tuple<string, string>> Fields(
            string label1, string value1, string label2, string value2)
        {
            return new[]
            {
                Tuple.Create(label1, value1),
                Tuple.Create(label2, value2)
            };
        }
    }

    internal static class PdfSerializerHelpers
    {
        internal static void DrawTableHeader(
            SocietyDocumentPdf pdf, IReadOnlyList<float> widths, IReadOnlyList<string> labels)
        {
            var top = pdf.Y;
            const float height = 24;
            pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
            DrawVerticals(pdf, widths, top, height);
            var x = SocietyDocumentPdf.Left;
            for (var index = 0; index < labels.Count; index++)
            {
                pdf.DrawText(labels[index], x + 4, top - 15, 9, true);
                x += widths[index];
            }
            pdf.Advance(height);
        }

        internal static void DrawVerticals(
            SocietyDocumentPdf pdf, IReadOnlyList<float> widths, float top, float height)
        {
            var x = SocietyDocumentPdf.Left;
            foreach (var width in widths.Take(widths.Count - 1))
            {
                x += width;
                pdf.DrawLine(x, top, x, top - height);
            }
        }

        internal static void DrawTotalRow(
            SocietyDocumentPdf pdf, string label, string amount,
            string currency, bool bold = false)
        {
            var top = pdf.Y;
            const float height = 21;
            var left = SocietyDocumentPdf.Left + SocietyDocumentPdf.Width -
                SocietyDocumentPdf.TotalsWidth;
            var amountColumn = left + SocietyDocumentPdf.TotalsLabelWidth;
            pdf.DrawRect(left, top, SocietyDocumentPdf.TotalsWidth, height);
            pdf.DrawLine(amountColumn, top, amountColumn, top - height);
            pdf.DrawText(label, left + 7, top - 14, 9, bold);
            pdf.DrawRightCurrencyText(amount, currency,
                left + SocietyDocumentPdf.TotalsWidth - 7, top - 14, 9, bold);
            pdf.Advance(height);
        }

        internal static void DrawAmountInWordsBox(
            SocietyDocumentPdf pdf, string societyName, string societyAddress,
            string documentTitle, string amountInWords)
        {
            var lines = SocietyDocumentPdf.Wrap(
                amountInWords, SocietyDocumentPdf.Width - 95, 9);
            var height = Math.Max(28, lines.Count * 12 + 12);
            if (pdf.WouldOverflow(height + 45))
            {
                pdf.StartPage();
                pdf.DrawSocietyHeader(
                    societyName, societyAddress, documentTitle, true);
            }
            var top = pdf.Y;
            pdf.DrawRect(
                SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
            pdf.DrawText("Amount in words:",
                SocietyDocumentPdf.Left + 6, top - 15, 9, true);
            var lineY = top - 15;
            foreach (var line in lines)
            {
                pdf.DrawText(line, SocietyDocumentPdf.Left + 92, lineY, 9);
                lineY -= 12;
            }
            pdf.Advance(height);
        }

        internal static void DrawNotesBox(
            SocietyDocumentPdf pdf, string societyName, string societyAddress,
            string documentTitle, string notes)
        {
            var lines = SocietyDocumentPdf.Wrap(
                notes, SocietyDocumentPdf.Width - 12, 9);
            var height = Math.Max(44, 21 + lines.Count * 12);
            if (pdf.WouldOverflow(height))
            {
                pdf.StartPage();
                pdf.DrawSocietyHeader(
                    societyName, societyAddress, documentTitle, true);
            }
            var top = pdf.Y;
            pdf.DrawRect(
                SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
            pdf.DrawText("Notes", SocietyDocumentPdf.Left + 6, top - 15, 9, true);
            var baseline = top - 29;
            foreach (var line in lines)
            {
                pdf.DrawText(line, SocietyDocumentPdf.Left + 6, baseline, 9);
                baseline -= 12;
            }
            pdf.Advance(height);
        }

        internal static string FormatDate(CivilDate date)
        {
            return date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
        }

        internal static string FormatDate(string value)
        {
            CivilDate date;
            return CivilDate.TryParseExact(value, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
                ? date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)
                : value;
        }

        internal static string FormatMoney(decimal value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}

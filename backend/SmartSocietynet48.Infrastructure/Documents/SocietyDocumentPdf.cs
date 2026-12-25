using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using QRCoder;

namespace SmartSocietynet48.Infrastructure.Documents
{
    internal sealed class SocietyDocumentPdf
    {
        public const float Left = 36;
        public const float Width = 523;
        public const float TotalsWidth = Width * 0.58f;
        public const float TotalsLabelWidth = TotalsWidth * 0.65f;
        public const float Bottom = 42;

        private readonly List<byte[]> _pages = new List<byte[]>();
        private StringBuilder _content = new StringBuilder();
        private float _y = 804;

        public float Y
        {
            get { return _y; }
        }

        public void DrawSocietyHeader(
            string societyName, string societyAddress, string title, bool continued = false)
        {
            var nameLines = Wrap(societyName, Width - 20, 16);
            var addressLines = Wrap(societyAddress, Width - 20, 9);
            var boxHeight = 11 + nameLines.Count * 19 + addressLines.Count * 13 + 5 + 17 + 9;
            var top = _y;
            DrawRect(Left, top, Width, boxHeight, 1);

            var textY = top - 18;
            foreach (var line in nameLines)
            {
                DrawCenteredText(line, textY, 16, true);
                textY -= 19;
            }
            foreach (var line in addressLines)
            {
                DrawCenteredText(line, textY, 9);
                textY -= 13;
            }
            textY -= 5;
            DrawCenteredText(continued ? title + " (Continued)" : title, textY, 12, true);
            _y = top - boxHeight - 14;
        }

        public void DrawDetailsRow(
            IReadOnlyList<Tuple<string, string>> fields, float labelWidthRatio = 0.16f)
        {
            var labelWidth = Width * labelWidthRatio;
            var valueWidth = Width * 0.5f - labelWidth;
            var widths = fields.Count == 1
                ? new[] { labelWidth, Width - labelWidth }
                : new[] { labelWidth, valueWidth, labelWidth, valueWidth };
            var cells = fields.SelectMany(field => new[]
            {
                new DetailCell(field.Item1, true),
                new DetailCell(field.Item2, false)
            }).Select((cell, index) => Wrap(cell.Text, widths[index] - 10, 9)).ToList();
            var height = Math.Max(25, cells.Max(lines => lines.Count) * 11 + 10);
            var top = _y;
            DrawRect(Left, top, Width, height);
            var x = Left;
            for (var index = 0; index < cells.Count; index++)
            {
                if (index > 0)
                    DrawLine(x, top, x, top - height);
                var baseline = top - 14;
                foreach (var line in cells[index])
                {
                    DrawText(line, x + 5, baseline, 9, index % 2 == 0);
                    baseline -= 11;
                }
                x += widths[index];
            }
            Advance(height);
        }

        public void DrawText(
            string value, float x, float baseline, float size = 9, bool bold = false)
        {
            _content.Append("BT /").Append(bold ? "F2" : "F1").Append(' ')
                .Append(Number(size)).Append(" Tf 1 0 0 1 ").Append(Number(x)).Append(' ')
                .Append(Number(baseline)).Append(" Tm (").Append(Escape(value))
                .Append(") Tj ET\n");
        }

        public void DrawCenteredText(
            string value, float baseline, float size = 9, bool bold = false)
        {
            var width = Math.Min(Width, (value ?? string.Empty).Length * size * 0.52f);
            DrawText(value, Left + (Width - width) / 2, baseline, size, bold);
        }

        public void DrawRightText(
            string value, float right, float baseline, float size = 9, bool bold = false)
        {
            var text = value ?? string.Empty;
            DrawText(text, right - Math.Min(right - Left, text.Length * size * 0.52f),
                baseline, size, bold);
        }

        public void DrawRightCurrencyText(
            string amount, string currency, float right, float baseline,
            float size = 9, bool bold = false)
        {
            var value = amount ?? string.Empty;
            if (!string.Equals(currency, "INR", StringComparison.OrdinalIgnoreCase))
            {
                DrawRightText(value + " " + currency, right, baseline, size, bold);
                return;
            }

            var symbolWidth = size * 0.72f;
            var gap = size * 0.18f;
            var amountWidth = value.Length * size * 0.52f;
            var x = right - Math.Min(right - Left, symbolWidth + gap + amountWidth);
            DrawRupeeSymbol(x, baseline, size, bold);
            DrawText(value, x + symbolWidth + gap, baseline, size, bold);
        }

        public void DrawLine(
            float x1, float y1, float x2, float y2, float lineWidth = 0.6f)
        {
            _content.Append(Number(lineWidth)).Append(" w ")
                .Append(Number(x1)).Append(' ').Append(Number(y1)).Append(" m ")
                .Append(Number(x2)).Append(' ').Append(Number(y2)).Append(" l S\n");
        }

        public void DrawRect(
            float x, float top, float width, float height, float lineWidth = 0.6f)
        {
            _content.Append(Number(lineWidth)).Append(" w ")
                .Append(Number(x)).Append(' ').Append(Number(top - height)).Append(' ')
                .Append(Number(width)).Append(' ').Append(Number(height)).Append(" re S\n");
        }

        public void DrawQrCode(string payload, float x, float top, float size)
        {
            using (var generator = new QRCodeGenerator())
            using (var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M))
            {
                const int quietZone = 4;
                var matrix = data.ModuleMatrix;
                var moduleSize = size / (matrix.Count + quietZone * 2);
                _content.Append("q 1 g ").Append(Number(x)).Append(' ')
                    .Append(Number(top - size)).Append(' ').Append(Number(size)).Append(' ')
                    .Append(Number(size)).Append(" re f 0 g\n");
                for (var row = 0; row < matrix.Count; row++)
                {
                    var runStart = -1;
                    for (var column = 0; column <= matrix[row].Length; column++)
                    {
                        var dark = column < matrix[row].Length && matrix[row][column];
                        if (dark && runStart < 0)
                            runStart = column;
                        if (!dark && runStart >= 0)
                        {
                            var left = x + (runStart + quietZone) * moduleSize;
                            var moduleTop = top - (row + quietZone) * moduleSize;
                            var width = (column - runStart) * moduleSize;
                            _content.Append(Number(left)).Append(' ')
                                .Append(Number(moduleTop - moduleSize)).Append(' ')
                                .Append(Number(width)).Append(' ').Append(Number(moduleSize))
                                .Append(" re f\n");
                            runStart = -1;
                        }
                    }
                }
                _content.Append("Q\n");
            }
        }

        public void Advance(float amount)
        {
            _y -= amount;
        }

        public bool WouldOverflow(float height)
        {
            return _y - height < Bottom;
        }

        public void StartPage()
        {
            _pages.Add(Encoding.GetEncoding(1252).GetBytes(_content.ToString()));
            _content = new StringBuilder();
            _y = 804;
        }

        public byte[] Build()
        {
            _pages.Add(Encoding.GetEncoding(1252).GetBytes(_content.ToString()));
            var objects = new List<byte[]>
            {
                Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
                Encoding.ASCII.GetBytes(
                    "<< /Type /Pages /Kids [" +
                    string.Join(" ", Enumerable.Range(0, _pages.Count)
                        .Select(index => (5 + index * 2).ToString(CultureInfo.InvariantCulture) + " 0 R")) +
                    "] /Count " + _pages.Count.ToString(CultureInfo.InvariantCulture) + " >>"),
                Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"),
                Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>")
            };
            for (var index = 0; index < _pages.Count; index++)
            {
                var pageNumber = 5 + index * 2;
                objects.Add(Encoding.ASCII.GetBytes(
                    "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] " +
                    "/Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> " +
                    "/Contents " + (pageNumber + 1).ToString(CultureInfo.InvariantCulture) + " 0 R >>"));
                objects.Add(Encoding.ASCII.GetBytes(
                    "<< /Length " + _pages[index].Length.ToString(CultureInfo.InvariantCulture) +
                    " >>\nstream\n").Concat(_pages[index]).Concat(
                    Encoding.ASCII.GetBytes("\nendstream")).ToArray());
            }

            using (var output = new MemoryStream())
            {
                Write(output, "%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");
                var offsets = new List<long> { 0 };
                for (var index = 0; index < objects.Count; index++)
                {
                    offsets.Add(output.Position);
                    Write(output, (index + 1).ToString(CultureInfo.InvariantCulture) + " 0 obj\n");
                    output.Write(objects[index], 0, objects[index].Length);
                    Write(output, "\nendobj\n");
                }
                var xrefOffset = output.Position;
                Write(output, "xref\n0 " + (objects.Count + 1).ToString(CultureInfo.InvariantCulture) +
                    "\n0000000000 65535 f \n");
                foreach (var offset in offsets.Skip(1))
                    Write(output, offset.ToString("0000000000", CultureInfo.InvariantCulture) + " 00000 n \n");
                Write(output, "trailer\n<< /Size " +
                    (objects.Count + 1).ToString(CultureInfo.InvariantCulture) +
                    " /Root 1 0 R >>\nstartxref\n" +
                    xrefOffset.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");
                return output.ToArray();
            }
        }

        public static IReadOnlyList<string> Wrap(string value, float width, float size)
        {
            var maxLength = Math.Max(1, (int)(width / (size * 0.52f)));
            var words = SafeText(value).Split(
                new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var lines = new List<string>();
            var line = new StringBuilder();
            foreach (var word in words)
            {
                if (word.Length > maxLength)
                {
                    if (line.Length > 0)
                    {
                        lines.Add(line.ToString());
                        line.Clear();
                    }
                    for (var index = 0; index < word.Length; index += maxLength)
                        lines.Add(word.Substring(index, Math.Min(maxLength, word.Length - index)));
                    continue;
                }
                if (line.Length > 0 && line.Length + word.Length + 1 > maxLength)
                {
                    lines.Add(line.ToString());
                    line.Clear();
                }
                if (line.Length > 0)
                    line.Append(' ');
                line.Append(word);
            }
            if (line.Length > 0 || lines.Count == 0)
                lines.Add(line.ToString());
            return lines;
        }

        private void DrawRupeeSymbol(float x, float baseline, float size, bool bold)
        {
            var scale = size / 10;
            var strokeWidth = bold ? 0.85f : 0.7f;
            _content.Append("q ").Append(Number(strokeWidth)).Append(" w 1 J 1 j ")
                .Append(Number(scale)).Append(" 0 0 ").Append(Number(scale)).Append(' ')
                .Append(Number(x)).Append(' ').Append(Number(baseline)).Append(" cm ")
                .Append("0.3 8.6 m 6.8 8.6 l ")
                .Append("0.6 6.6 m 6.4 6.6 l ")
                .Append("1.5 8.6 m 4.4 8.6 l ")
                .Append("5.3 8.6 5.9 8 5.9 7.3 c ")
                .Append("5.9 6.7 5.3 6.2 4.5 6.2 c ")
                .Append("2.1 6.2 l 2.1 5.3 2.5 4.5 3.4 4.5 c ")
                .Append("4.7 4.1 5.9 3.5 5.4 2.4 c ")
                .Append("5.1 1.5 4.2 0.7 3.2 0.1 c ")
                .Append("0.3 4.5 m 5.2 4.5 l S Q\n");
        }

        private static string SafeText(string value)
        {
            return new string((value ?? string.Empty).Normalize(NormalizationForm.FormKC)
                .Select(character => character >= ' ' && character <= '\u00ff'
                    ? character : '?').ToArray());
        }

        private static string Escape(string value)
        {
            return SafeText(value).Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
        }

        private static string Number(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static void Write(Stream stream, string value)
        {
            var bytes = Encoding.ASCII.GetBytes(value);
            stream.Write(bytes, 0, bytes.Length);
        }

        private sealed class DetailCell
        {
            public DetailCell(string text, bool bold)
            {
                Text = text;
                Bold = bold;
            }

            public string Text { get; }
            public bool Bold { get; }
        }
    }
}

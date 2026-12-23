using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Linq;
using SmartSociety.Application.Reports;

namespace SmartSocietynet48.Infrastructure.Reports
{
    public static class SimplePdfSerializer
    {
        public static byte[] Create(string title, ReportPage report)
        {
            var lines = new List<string>();
            lines.Add(string.Join(" | ", report.Columns.Select(
                column => column.Label)));
            foreach (var row in report.Items)
                lines.Add(string.Join(" | ", report.Columns.Select(column =>
                    row.ContainsKey(column.Key) ? row[column.Key] : string.Empty)));
            return Create(title, lines);
        }

        public static byte[] Create(string title, IEnumerable<string> lines)
        {
            if (title == null)
                throw new ArgumentNullException(nameof(title));
            var content = new StringBuilder();
            content.Append("BT /F1 14 Tf 50 790 Td (")
                .Append(Escape(title)).Append(") Tj 0 -24 Td /F1 10 Tf ");
            foreach (var line in lines ?? new string[0])
            {
                content.Append("(").Append(Escape(line ?? string.Empty))
                    .Append(") Tj 0 -14 Td ");
            }
            content.Append("ET");
            var contentBytes = Encoding.ASCII.GetBytes(content.ToString());
            var offsets = new List<int>();
            var document = new StringBuilder("%PDF-1.4\n");
            offsets.Add(document.Length);
            document.Append("1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n");
            offsets.Add(document.Length);
            document.Append("2 0 obj << /Type /Pages /Kids [3 0 R] /Count 1 >> endobj\n");
            offsets.Add(document.Length);
            document.Append("3 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] ");
            document.Append("/Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >> endobj\n");
            offsets.Add(document.Length);
            document.Append("4 0 obj << /Length ")
                .Append(contentBytes.Length.ToString(CultureInfo.InvariantCulture))
                .Append(" >> stream\n").Append(Encoding.ASCII.GetString(contentBytes))
                .Append("\nendstream endobj\n");
            offsets.Add(document.Length);
            document.Append("5 0 obj << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> endobj\n");
            var startXref = Encoding.ASCII.GetByteCount(document.ToString());
            document.Append("xref\n0 6\n0000000000 65535 f \n");
            foreach (var offset in offsets)
                document.Append(offset.ToString("D10", CultureInfo.InvariantCulture))
                    .Append(" 00000 n \n");
            document.Append("trailer << /Size 6 /Root 1 0 R >>\nstartxref\n")
                .Append(startXref.ToString(CultureInfo.InvariantCulture))
                .Append("\n%%EOF");
            return Encoding.ASCII.GetBytes(document.ToString());
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty)
                .Replace("\\", "\\\\")
                .Replace("(", "\\(")
                .Replace(")", "\\)");
        }
    }

    public static class SimpleXlsxSerializer
    {
        public static byte[] Create(ReportPage report)
        {
            var worksheets = report.Worksheets != null &&
                report.Worksheets.Count > 0
                ? report.Worksheets.ToList()
                : new List<ReportWorksheet>
                {
                    new ReportWorksheet("Report", report.Items)
                };
            var columns = report.Columns.Select(column => column.Label).ToList();
            var streams = new Dictionary<string, byte[]>();
            var workbookSheets = new StringBuilder();
            var relationships = new StringBuilder();
            for (var index = 0; index < worksheets.Count; index++)
            {
                var sheetNumber = index + 1;
                var sheetName = NormalizeSheetName(
                    worksheets[index].Name, sheetNumber);
                workbookSheets.Append("<sheet name=\"")
                    .Append(System.Security.SecurityElement.Escape(sheetName))
                    .Append("\" sheetId=\"").Append(sheetNumber)
                    .Append("\" r:id=\"rId").Append(sheetNumber)
                    .Append("\"/>");
                relationships.Append("<Relationship Id=\"rId")
                    .Append(sheetNumber)
                    .Append("\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet")
                    .Append(sheetNumber).Append(".xml\"/>");
                var sheet = new StringBuilder(
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
                var rowNumber = 1;
                if (report.FinancialYears != null)
                    AddRow(sheet, new[]
                    {
                        "Annual Maintenance Collection Summary - YEAR " +
                        (report.FinancialYears.SelectedYear.ToString(
                            CultureInfo.InvariantCulture)) + " - " +
                        sheetName
                    }, rowNumber++);
                AddRow(sheet, columns, rowNumber++);
                foreach (var row in worksheets[index].Items)
                    AddRow(sheet, report.Columns.Select(column =>
                        row.ContainsKey(column.Key) ? row[column.Key] :
                            string.Empty), rowNumber++);
                sheet.Append("</sheetData></worksheet>");
                streams["xl/worksheets/sheet" + sheetNumber + ".xml"] =
                    Encoding.UTF8.GetBytes(sheet.ToString());
            }
            streams["xl/workbook.xml"] = Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
                "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                "<sheets>" + workbookSheets + "</sheets></workbook>");
            streams["xl/_rels/workbook.xml.rels"] = Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                relationships + "</Relationships>");
            var contentTypes = new StringBuilder(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>");
            for (var index = 0; index < worksheets.Count; index++)
                contentTypes.Append(
                    "<Override PartName=\"/xl/worksheets/sheet")
                    .Append(index + 1)
                    .Append(".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            contentTypes.Append("</Types>");
            streams["[Content_Types].xml"] =
                Encoding.UTF8.GetBytes(contentTypes.ToString());
            streams["_rels/.rels"] = Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            return Zip.Serialize(streams);
        }

        public static byte[] Create(
            IEnumerable<string> columns, IEnumerable<IEnumerable<string>> rows)
        {
            var streams = new Dictionary<string, byte[]>();
            var sheet = new StringBuilder(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
            AddRow(sheet, columns);
            foreach (var row in rows)
                AddRow(sheet, row);
            sheet.Append("</sheetData></worksheet>");
            streams["xl/worksheets/sheet1.xml"] = Encoding.UTF8.GetBytes(sheet.ToString());
            streams["xl/workbook.xml"] = Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
                "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                "<sheets><sheet name=\"Report\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            streams["xl/_rels/workbook.xml.rels"] = Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            streams["[Content_Types].xml"] = Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            streams["_rels/.rels"] = Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            return Zip.Serialize(streams);
        }

        private static void AddRow(StringBuilder sheet, IEnumerable<string> values)
        {
            AddRow(sheet, values, 0);
        }

        private static void AddRow(
            StringBuilder sheet, IEnumerable<string> values, int rowNumber)
        {
            sheet.Append("<row");
            if (rowNumber > 0)
                sheet.Append(" r=\"").Append(rowNumber).Append("\"");
            sheet.Append(">");
            foreach (var value in values ?? new string[0])
                sheet.Append("<c t=\"inlineStr\"><is><t>")
                    .Append(System.Security.SecurityElement.Escape(value ?? string.Empty))
                    .Append("</t></is></c>");
            sheet.Append("</row>");
        }

        private static string NormalizeSheetName(string value, int index)
        {
            var invalid = "[]:*?/\\";
            var normalized = new string((value ?? string.Empty)
                    .Select(character => invalid.IndexOf(character) >= 0
                        ? '-' : character).ToArray()).Trim('\'');
            if (string.IsNullOrWhiteSpace(normalized))
                    normalized = "Sheet " + index;
            return normalized.Substring(
                    0, Math.Min(31, normalized.Length));
        }

        private static class Zip
        {
            public static byte[] Serialize(
                IDictionary<string, byte[]> streams)
            {
                var output = new System.IO.MemoryStream();
                using (var archive = new System.IO.Compression.ZipArchive(
                    output, System.IO.Compression.ZipArchiveMode.Create, true))
                {
                    foreach (var stream in streams)
                    {
                        var entry = archive.CreateEntry(
                            stream.Key, System.IO.Compression.CompressionLevel.Optimal);
                        using (var writer = entry.Open())
                            writer.Write(stream.Value, 0, stream.Value.Length);
                    }
                }
                return output.ToArray();
            }
        }
    }
}

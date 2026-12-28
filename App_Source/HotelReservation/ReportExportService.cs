using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HotelReservation
{
    // Dışa aktarılacak her bir rapor tablosunu (ör. özet ve kırılım) temsil eder.
    internal sealed class ReportExportSection
    {
        public ReportExportSection(string title, DataTable table)
        {
            Title = title ?? "";
            Table = table ?? throw new ArgumentNullException(nameof(table));
        }

        public string Title { get; }
        public DataTable Table { get; }
    }

    // Rapor verilerini Excel (.xlsx), PDF (.pdf) ve Word (.doc) biçimlerinde dışa aktarır.
    internal static class ReportExportService
    {
        private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

        static ReportExportService()
        {
            // QuestPDF topluluk lisansı (ücretsiz, çevrimdışı çalışır).
            QuestPDF.Settings.License = LicenseType.Community;
        }

        // Tek tablo için Excel dışa aktarma.
        public static void ExportToExcel(string reportTitle, DataTable table, string filePath)
        {
            ExportToExcel(reportTitle, new[] { new ReportExportSection(reportTitle, table) }, filePath);
        }

        // Birden fazla bölüm destekli Excel (.xlsx) dışa aktarma.
        public static void ExportToExcel(
            string reportTitle,
            IReadOnlyList<ReportExportSection> sections,
            string filePath)
        {
            List<ReportExportSection> nonEmpty = GetNonEmptySections(sections);
            EnsureDirectoryExists(filePath);

            using XLWorkbook workbook = new XLWorkbook();
            HashSet<string> usedSheetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < nonEmpty.Count; i++)
            {
                ReportExportSection section = nonEmpty[i];
                string sheetTitle = nonEmpty.Count > 1 && !string.IsNullOrWhiteSpace(section.Title)
                    ? section.Title
                    : reportTitle;

                string sheetName = BuildUniqueSheetName(sheetTitle, i + 1, usedSheetNames);
                IXLWorksheet sheet = workbook.Worksheets.Add(sheetName);

                string heading = nonEmpty.Count > 1 && !string.IsNullOrWhiteSpace(section.Title)
                    ? reportTitle + " - " + section.Title
                    : reportTitle;

                sheet.Cell(1, 1).Value = heading;
                sheet.Cell(1, 1).Style.Font.Bold = true;
                sheet.Cell(1, 1).Style.Font.FontSize = 14;
                sheet.Cell(1, 1).Style.Font.FontColor = XLColor.FromHtml("#1F4E79");

                sheet.Cell(2, 1).Value = "Oluşturulma Tarihi: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                sheet.Cell(2, 1).Style.Font.FontSize = 9;
                sheet.Cell(2, 1).Style.Font.FontColor = XLColor.Gray;

                IXLTable xlTable = sheet.Cell(4, 1).InsertTable(
                    section.Table,
                    "ReportTable_" + (i + 1),
                    true);
                xlTable.Theme = XLTableTheme.TableStyleMedium2;

                int dataStartRow = 5;
                int dataEndRow = dataStartRow + section.Table.Rows.Count - 1;

                for (int colIndex = 0; colIndex < section.Table.Columns.Count; colIndex++)
                {
                    DataColumn col = section.Table.Columns[colIndex];
                    IXLRange colRange = sheet.Range(dataStartRow, colIndex + 1, dataEndRow, colIndex + 1);

                    if (col.DataType == typeof(decimal) ||
                        col.DataType == typeof(double) ||
                        col.DataType == typeof(float))
                    {
                        colRange.Style.NumberFormat.Format = "#,##0.00";
                        colRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                    }
                    else if (IsIntegerType(col.DataType))
                    {
                        colRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                    }
                    else if (col.DataType == typeof(DateTime))
                    {
                        bool hasTime = HasTimePart(section.Table, col.ColumnName);
                        colRange.Style.NumberFormat.Format = hasTime ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd";
                    }
                }

                sheet.Columns().AdjustToContents();
            }

            workbook.SaveAs(filePath);
        }

        // Tek tablo için PDF dışa aktarma.
        public static void ExportToPdf(string reportTitle, DataTable table, string filePath)
        {
            ExportToPdf(reportTitle, new[] { new ReportExportSection(reportTitle, table) }, filePath);
        }

        // Birden fazla bölüm destekli PDF (.pdf) dışa aktarma.
        public static void ExportToPdf(
            string reportTitle,
            IReadOnlyList<ReportExportSection> sections,
            string filePath)
        {
            List<ReportExportSection> nonEmpty = GetNonEmptySections(sections);
            EnsureDirectoryExists(filePath);

            string generatedAt = "Oluşturulma Tarihi: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm");

            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(20);
                    page.DefaultTextStyle(x => x.FontFamily("Segoe UI").FontSize(9));

                    page.Header().Column(col =>
                    {
                        col.Item().Text(reportTitle)
                            .FontSize(13)
                            .Bold()
                            .FontColor("#1F4E79");

                        col.Item().PaddingBottom(6).Text(generatedAt)
                            .FontSize(8)
                            .FontColor(Colors.Grey.Darken1);

                        col.Item().PaddingBottom(8).LineHorizontal(1).LineColor("#D0D7DE");
                    });

                    page.Content().Column(col =>
                    {
                        for (int s = 0; s < nonEmpty.Count; s++)
                        {
                            ReportExportSection section = nonEmpty[s];
                            DataTable table = section.Table;

                            if (nonEmpty.Count > 1 && !string.IsNullOrWhiteSpace(section.Title))
                            {
                                col.Item()
                                    .PaddingTop(s > 0 ? 12 : 0)
                                    .PaddingBottom(4)
                                    .Text(section.Title)
                                    .FontSize(10.5f)
                                    .Bold()
                                    .FontColor("#1F4E79");
                            }

                            int colCount = table.Columns.Count;
                            float fontSize = colCount > 14 ? 6.5f
                                : colCount > 10 ? 7.5f
                                : colCount > 6 ? 8.5f
                                : 9.5f;

                            bool[] hasTime = new bool[colCount];
                            for (int c = 0; c < colCount; c++)
                            {
                                DataColumn dataCol = table.Columns[c];
                                hasTime[c] = dataCol.DataType == typeof(DateTime) &&
                                    HasTimePart(table, dataCol.ColumnName);
                            }

                            col.Item().Table(pdfTable =>
                            {
                                pdfTable.ColumnsDefinition(columns =>
                                {
                                    for (int c = 0; c < colCount; c++)
                                    {
                                        columns.RelativeColumn(GetColumnWeight(table.Columns[c].ColumnName));
                                    }
                                });

                                pdfTable.Header(header =>
                                {
                                    for (int c = 0; c < colCount; c++)
                                    {
                                        DataColumn dataCol = table.Columns[c];
                                        var cell = header.Cell()
                                            .Background("#1F4E79")
                                            .Border(0.5f)
                                            .BorderColor("#163A59")
                                            .PaddingVertical(4)
                                            .PaddingHorizontal(3);

                                        if (IsNumericType(dataCol.DataType))
                                        {
                                            cell.AlignRight()
                                                .Text(dataCol.ColumnName)
                                                .FontSize(fontSize)
                                                .Bold()
                                                .FontColor(Colors.White);
                                        }
                                        else
                                        {
                                            cell.Text(dataCol.ColumnName)
                                                .FontSize(fontSize)
                                                .Bold()
                                                .FontColor(Colors.White);
                                        }
                                    }
                                });

                                for (int r = 0; r < table.Rows.Count; r++)
                                {
                                    DataRow row = table.Rows[r];
                                    string bgColor = r % 2 == 1 ? "#F5F7FA" : "#FFFFFF";

                                    for (int c = 0; c < colCount; c++)
                                    {
                                        DataColumn dataCol = table.Columns[c];
                                        string textValue = FormatDisplayValue(row[c], dataCol.DataType, hasTime[c]);

                                        var cell = pdfTable.Cell()
                                            .Background(bgColor)
                                            .BorderBottom(0.5f)
                                            .BorderLeft(0.5f)
                                            .BorderRight(0.5f)
                                            .BorderColor("#D0D7DE")
                                            .PaddingVertical(3)
                                            .PaddingHorizontal(3);

                                        if (IsNumericType(dataCol.DataType))
                                        {
                                            cell.AlignRight()
                                                .Text(textValue)
                                                .FontSize(fontSize);
                                        }
                                        else
                                        {
                                            cell.Text(textValue)
                                                .FontSize(fontSize);
                                        }
                                    }
                                }
                            });
                        }
                    });

                    page.Footer().AlignRight().Text(text =>
                    {
                        text.DefaultTextStyle(x => x.FontSize(8).FontColor(Colors.Grey.Darken1));
                        text.Span("Sayfa ");
                        text.CurrentPageNumber();
                        text.Span(" / ");
                        text.TotalPages();
                    });
                });
            }).GeneratePdf(filePath);
        }

        // Tek tablo için Word (.doc) dışa aktarma.
        public static void ExportToWord(string reportTitle, DataTable table, string filePath)
        {
            ExportToWord(reportTitle, new[] { new ReportExportSection(reportTitle, table) }, filePath);
        }

        // Birden fazla bölüm destekli HTML tabanlı Word (.doc) dışa aktarma.
        public static void ExportToWord(
            string reportTitle,
            IReadOnlyList<ReportExportSection> sections,
            string filePath)
        {
            List<ReportExportSection> nonEmpty = GetNonEmptySections(sections);
            EnsureDirectoryExists(filePath);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<html xmlns:o=\"urn:schemas-microsoft-com:office:office\"");
            sb.AppendLine("      xmlns:w=\"urn:schemas-microsoft-com:office:word\"");
            sb.AppendLine("      xmlns=\"http://www.w3.org/TR/REC-html40\">");
            sb.AppendLine("<head>");
            sb.AppendLine("<meta charset=\"utf-8\" />");
            sb.AppendLine("<meta http-equiv=\"Content-Type\" content=\"text/html; charset=utf-8\" />");
            sb.Append("<title>").Append(WebUtility.HtmlEncode(reportTitle)).AppendLine("</title>");
            sb.AppendLine("<!--[if gte mso 9]><xml>");
            sb.AppendLine("<w:WordDocument><w:View>Print</w:View><w:Zoom>100</w:Zoom></w:WordDocument>");
            sb.AppendLine("</xml><![endif]-->");
            sb.AppendLine("<style>");
            sb.AppendLine("@page Section1 { size: 29.7cm 21.0cm; mso-page-orientation: landscape; margin: 1.5cm; }");
            sb.AppendLine("div.Section1 { page: Section1; }");
            sb.AppendLine("body { font-family: 'Segoe UI', Calibri, Arial, sans-serif; font-size: 9pt; color: #222222; }");
            sb.AppendLine("h1 { font-size: 14pt; color: #1F4E79; margin: 0 0 4pt 0; }");
            sb.AppendLine("h2 { font-size: 11pt; color: #1F4E79; margin: 14pt 0 5pt 0; }");
            sb.AppendLine("p.meta { font-size: 8.5pt; color: #666666; margin: 0 0 10pt 0; }");
            sb.AppendLine("table { width: 100%; border-collapse: collapse; margin-bottom: 10pt; }");
            sb.AppendLine("th { background-color: #1F4E79; color: #FFFFFF; font-weight: bold; text-align: left; padding: 5pt 6pt; border: 1px solid #163A59; font-size: 8.5pt; }");
            sb.AppendLine("td { padding: 4pt 6pt; border: 1px solid #D0D7DE; font-size: 8.5pt; }");
            sb.AppendLine("tr.alt td { background-color: #F5F7FA; }");
            sb.AppendLine(".num { text-align: right; }");
            sb.AppendLine("</style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            sb.AppendLine("<div class=\"Section1\">");
            sb.Append("<h1>").Append(WebUtility.HtmlEncode(reportTitle)).AppendLine("</h1>");
            sb.Append("<p class=\"meta\">Oluşturulma Tarihi: ")
              .Append(WebUtility.HtmlEncode(DateTime.Now.ToString("yyyy-MM-dd HH:mm")))
              .AppendLine("</p>");

            for (int s = 0; s < nonEmpty.Count; s++)
            {
                ReportExportSection section = nonEmpty[s];
                DataTable table = section.Table;

                if (nonEmpty.Count > 1 && !string.IsNullOrWhiteSpace(section.Title))
                {
                    sb.Append("<h2>").Append(WebUtility.HtmlEncode(section.Title)).AppendLine("</h2>");
                }

                bool[] hasTime = new bool[table.Columns.Count];
                for (int c = 0; c < table.Columns.Count; c++)
                {
                    DataColumn dataCol = table.Columns[c];
                    hasTime[c] = dataCol.DataType == typeof(DateTime) &&
                        HasTimePart(table, dataCol.ColumnName);
                }

                sb.AppendLine("<table>");
                sb.AppendLine("<thead><tr>");
                for (int c = 0; c < table.Columns.Count; c++)
                {
                    DataColumn dataCol = table.Columns[c];
                    string thClass = IsNumericType(dataCol.DataType) ? " class=\"num\"" : "";
                    sb.Append("<th").Append(thClass).Append(">")
                      .Append(WebUtility.HtmlEncode(dataCol.ColumnName))
                      .AppendLine("</th>");
                }
                sb.AppendLine("</tr></thead>");
                sb.AppendLine("<tbody>");

                for (int r = 0; r < table.Rows.Count; r++)
                {
                    DataRow row = table.Rows[r];
                    sb.AppendLine(r % 2 == 1 ? "<tr class=\"alt\">" : "<tr>");

                    for (int c = 0; c < table.Columns.Count; c++)
                    {
                        DataColumn dataCol = table.Columns[c];
                        string textValue = FormatDisplayValue(row[c], dataCol.DataType, hasTime[c]);
                        string tdClass = IsNumericType(dataCol.DataType) ? " class=\"num\"" : "";

                        sb.Append("<td").Append(tdClass).Append(">")
                          .Append(WebUtility.HtmlEncode(textValue))
                          .AppendLine("</td>");
                    }

                    sb.AppendLine("</tr>");
                }

                sb.AppendLine("</tbody>");
                sb.AppendLine("</table>");
            }

            sb.AppendLine("</div>");
            sb.AppendLine("</body>");
            sb.AppendLine("</html>");

            // BOM'lu UTF-8, Microsoft Word'ün Türkçe karakterleri bozmadan açmasını sağlar.
            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static List<ReportExportSection> GetNonEmptySections(IReadOnlyList<ReportExportSection>? sections)
        {
            List<ReportExportSection> result = new List<ReportExportSection>();

            if (sections != null)
            {
                foreach (ReportExportSection section in sections)
                {
                    if (section?.Table != null &&
                        section.Table.Columns.Count > 0 &&
                        section.Table.Rows.Count > 0)
                    {
                        result.Add(section);
                    }
                }
            }

            if (result.Count == 0)
            {
                throw new InvalidOperationException("Dışa aktarılacak rapor verisi bulunamadı.");
            }

            return result;
        }

        private static void EnsureDirectoryExists(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("Dosya yolu boş olamaz.", nameof(filePath));
            }

            string? directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        private static string BuildUniqueSheetName(string title, int index, HashSet<string> usedNames)
        {
            char[] invalidChars = { ':', '\\', '/', '?', '*', '[', ']' };
            string cleaned = new string((title ?? "")
                .Select(ch => invalidChars.Contains(ch) ? '_' : ch)
                .ToArray())
                .Trim();

            if (string.IsNullOrWhiteSpace(cleaned))
            {
                cleaned = "Rapor_" + index;
            }

            string candidate = cleaned.Length > 31 ? cleaned.Substring(0, 31) : cleaned;
            int suffix = 2;

            while (!usedNames.Add(candidate))
            {
                string tag = "_" + suffix;
                int maxLen = 31 - tag.Length;
                string prefix = cleaned.Length > maxLen ? cleaned.Substring(0, maxLen) : cleaned;
                candidate = prefix + tag;
                suffix++;
            }

            return candidate;
        }

        private static float GetColumnWeight(string columnName)
        {
            if (columnName.EndsWith("Id", StringComparison.OrdinalIgnoreCase) ||
                columnName.Equals("Nights", StringComparison.OrdinalIgnoreCase) ||
                columnName.Equals("DayCount", StringComparison.OrdinalIgnoreCase) ||
                columnName.Equals("TotalRooms", StringComparison.OrdinalIgnoreCase) ||
                columnName.Equals("RoomCount", StringComparison.OrdinalIgnoreCase) ||
                columnName.Equals("PreferenceRank", StringComparison.OrdinalIgnoreCase))
            {
                return 0.8f;
            }

            if (columnName.IndexOf("Email", StringComparison.OrdinalIgnoreCase) >= 0 ||
                columnName.IndexOf("Name", StringComparison.OrdinalIgnoreCase) >= 0 ||
                columnName.IndexOf("RoomType", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1.3f;
            }

            return 1.0f;
        }

        private static bool IsIntegerType(Type type)
        {
            return type == typeof(byte)
                || type == typeof(short)
                || type == typeof(int)
                || type == typeof(long);
        }

        private static bool IsNumericType(Type type)
        {
            return IsIntegerType(type)
                || type == typeof(decimal)
                || type == typeof(double)
                || type == typeof(float);
        }

        private static bool HasTimePart(DataTable table, string columnName)
        {
            foreach (DataRow row in table.Rows)
            {
                if (row[columnName] is DateTime value && value.TimeOfDay != TimeSpan.Zero)
                {
                    return true;
                }
            }

            return false;
        }

        private static string FormatDisplayValue(object? value, Type columnType, bool hasTime)
        {
            if (value == null || value == DBNull.Value)
            {
                return "";
            }

            if (value is DateTime dt)
            {
                return dt.ToString(hasTime ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd", TurkishCulture);
            }

            if (columnType == typeof(decimal) || columnType == typeof(double) || columnType == typeof(float))
            {
                return string.Format(TurkishCulture, "{0:N2}", value);
            }

            return Convert.ToString(value, TurkishCulture) ?? "";
        }
    }
}

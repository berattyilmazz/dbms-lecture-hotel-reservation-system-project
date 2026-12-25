using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using ClosedXML.Excel;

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

    // Rapor verilerini Excel (.xlsx) biçiminde dışa aktarır.
    internal static class ReportExportService
    {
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

                sheet.Cell(2, 1).Value = "Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm");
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

        private static bool IsIntegerType(Type type)
        {
            return type == typeof(byte)
                || type == typeof(short)
                || type == typeof(int)
                || type == typeof(long);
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

    }
}

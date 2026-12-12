using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using ClosedXML.Excel;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic.FileIO;

namespace HotelReservation
{
    // İçe aktarma sonucunu ekrana taşımak için kullanılır.
    internal class ImportResult
    {
        public int AddedCount { get; set; }

        // Atlanan satırlar ve sebepleri. Örnek: "Line 4: ..."
        public List<string> SkippedLines { get; } = new List<string>();
    }

    // Dosyadan okunan bir satır.
    // Satır bozuksa ve okunamadıysa Fields null olur.
    internal class FileRow
    {
        public long LineNumber { get; set; }
        public string[]? Fields { get; set; }
    }

    // .csv, .txt ve .xlsx dosyalarını okuma ve yazma işlemleri.
    internal static class CustomerFileService
    {
        // Dosyadaki müşterileri okur ve Customers tablosuna kaydeder.
        // İlk satır sütun adlarını içermelidir:
        // FirstName, LastName, NationalId, PassportNo, Phone, Email
        public static ImportResult Import(string path)
        {
            ImportResult result = new ImportResult();

            // Dosya türü ne olursa olsun satırlar aynı biçimde gelir.
            List<FileRow> rows = IsExcel(path) ? ReadExcel(path) : ReadText(path);

            string[] headers = rows.Count > 0
                ? rows[0].Fields ?? Array.Empty<string>()
                : Array.Empty<string>();

            // Sütunların sırası önemli değil, adlarına göre buluyoruz.
            int firstName = FindColumn(headers, "FirstName");
            int lastName = FindColumn(headers, "LastName");
            int nationalId = FindColumn(headers, "NationalId");
            int passportNo = FindColumn(headers, "PassportNo");
            int phone = FindColumn(headers, "Phone");
            int email = FindColumn(headers, "Email");

            if (firstName < 0 || lastName < 0 || (nationalId < 0 && passportNo < 0))
            {
                throw new InvalidDataException(
                    "The first line must contain the column names: " +
                    "FirstName, LastName, NationalId, PassportNo, Phone, Email"
                );
            }

            using SqlConnection connection = Db.Open();

            // İlk satır başlık olduğu için atlanır.
            foreach (FileRow row in rows.Skip(1))
            {
                if (row.Fields == null)
                {
                    result.SkippedLines.Add(
                        "Line " + row.LineNumber + ": The line could not be read."
                    );
                    continue;
                }

                string[] fields = row.Fields;

                // Excel bazen dosyanın sonuna ";;;;;" gibi boş satırlar ekler.
                if (fields.All(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                // Satırı veritabanına kaydet.
                // Bütün kontroller sp_ImportCustomer içinde yapılıyor.
                using SqlCommand command =
                    new SqlCommand("sp_ImportCustomer", connection);
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.AddWithValue("@FirstName", GetField(fields, firstName));
                command.Parameters.AddWithValue("@LastName", GetField(fields, lastName));
                command.Parameters.AddWithValue("@NationalId", GetField(fields, nationalId));
                command.Parameters.AddWithValue("@PassportNo", GetField(fields, passportNo));
                command.Parameters.AddWithValue("@Phone", GetField(fields, phone));
                command.Parameters.AddWithValue("@Email", GetField(fields, email));

                // OUTPUT parametresi: procedure sonucu buraya yazar.
                SqlParameter output =
                    command.Parameters.Add("@Result", SqlDbType.NVarChar, 200);
                output.Direction = ParameterDirection.Output;

                command.ExecuteNonQuery();

                string message = Convert.ToString(output.Value) ?? "";

                if (message == "Added")
                {
                    result.AddedCount++;
                }
                else
                {
                    result.SkippedLines.Add("Line " + row.LineNumber + ": " + message);
                }
            }

            return result;
        }

        // Tablodaki bütün satırları dosyaya yazar.
        // .txt için sekme, .csv için noktalı virgül kullanılır.
        // Türkçe Excel .csv dosyalarında noktalı virgül bekler.
        public static void Export(DataTable table, string path)
        {
            if (IsExcel(path))
            {
                WriteExcel(table, path);
                return;
            }

            bool isText = Path.GetExtension(path).ToLowerInvariant() == ".txt";
            string separator = isText ? "\t" : ";";

            StringBuilder builder = new StringBuilder();

            // İlk satır: sütun adları.
            builder.AppendLine(string.Join(
                separator,
                table.Columns.Cast<DataColumn>()
                    .Select(column => FormatValue(column.ColumnName, separator))
            ));

            foreach (DataRow row in table.Rows)
            {
                builder.AppendLine(string.Join(
                    separator,
                    row.ItemArray.Select(value => FormatValue(value, separator))
                ));
            }

            // BOM'lu UTF-8, Excel'in Türkçe karakterleri doğru açmasını sağlar.
            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(true));
        }

        private static bool IsExcel(string path)
        {
            return Path.GetExtension(path).ToLowerInvariant() == ".xlsx";
        }

        // .csv ve .txt dosyasının satırlarını okur.
        private static List<FileRow> ReadText(string path)
        {
            List<FileRow> rows = new List<FileRow>();
            string text = DecodeText(path);

            // Sütun ayırıcısını ilk satıra bakarak bul.
            string separator = FindSeparator(text.Split('\n')[0]);

            // TextFieldParser, tırnak içindeki ayırıcıları doğru okur.
            // Örnek: "Yılmaz, Ayşe" tek bir değerdir.
            using TextFieldParser parser =
                new TextFieldParser(new StringReader(text));
            parser.TextFieldType = FieldType.Delimited;
            parser.SetDelimiters(separator);
            parser.HasFieldsEnclosedInQuotes = true;

            while (!parser.EndOfData)
            {
                FileRow row = new FileRow();
                row.LineNumber = parser.LineNumber;

                try
                {
                    row.Fields = parser.ReadFields();
                }
                catch (MalformedLineException)
                {
                    // Bozuk satır: Fields null kalır, diğer satırlara devam et.
                }

                rows.Add(row);
            }

            return rows;
        }

        // .xlsx dosyasının ilk sayfasındaki satırları okur.
        private static List<FileRow> ReadExcel(string path)
        {
            List<FileRow> rows = new List<FileRow>();

            // Dosya Excel'de açık olsa bile okunabilsin.
            using FileStream stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite
            );
            using XLWorkbook workbook = new XLWorkbook(stream);

            IXLWorksheet sheet = workbook.Worksheet(1);
            int lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;

            foreach (IXLRow excelRow in sheet.RowsUsed())
            {
                FileRow row = new FileRow();
                row.LineNumber = excelRow.RowNumber();

                // Hücrenin görünen halini değil asıl değerini alıyoruz.
                // Böylece 1E+10 gibi görünen kimlik numarası doğru okunur.
                row.Fields = Enumerable.Range(1, lastColumn)
                    .Select(column => excelRow.Cell(column).GetString())
                    .ToArray();

                rows.Add(row);
            }

            return rows;
        }

        // Tabloyu .xlsx dosyasına yazar.
        private static void WriteExcel(DataTable table, string path)
        {
            using XLWorkbook workbook = new XLWorkbook();

            // Tabloyu başlıklarıyla birlikte yeni bir sayfaya ekler.
            // Metinler metin olarak yazılır, kimlik numaraları bozulmaz.
            IXLWorksheet sheet = workbook.Worksheets.Add(table, "Data");
            sheet.Columns().AdjustToContents();

            workbook.SaveAs(path);
        }

        // Dosyayı önce UTF-8 olarak okumayı dener.
        // Olmazsa Excel'in Türkçe Windows'ta kullandığı 1254 ile okur.
        private static string DecodeText(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);

            try
            {
                // true: geçersiz karakter görürse hata fırlat.
                UTF8Encoding strictUtf8 = new UTF8Encoding(false, true);

                // Dosya başındaki görünmez BOM karakterini temizle.
                return strictUtf8.GetString(bytes).TrimStart('﻿');
            }
            catch (DecoderFallbackException)
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(1254).GetString(bytes);
            }
        }

        // İlk satırda en çok geçen ayırıcıyı seçer.
        private static string FindSeparator(string headerLine)
        {
            string[] separators = { ";", ",", "\t" };

            return separators
                .OrderByDescending(separator => headerLine.Split(separator).Length)
                .First();
        }

        // Sütunun kaçıncı sırada olduğunu bulur. Yoksa -1 döndürür.
        private static int FindColumn(string[] headers, string name)
        {
            return Array.FindIndex(
                headers,
                header => header.Trim().Equals(name, StringComparison.OrdinalIgnoreCase)
            );
        }

        // Sütun dosyada yoksa ya da satır kısaysa boş metin döndürür.
        private static string GetField(string[] fields, int index)
        {
            if (index < 0 || index >= fields.Length)
            {
                return "";
            }

            return fields[index].Trim();
        }

        // Değeri dosyaya yazılacak metne çevirir.
        private static string FormatValue(object? value, string separator)
        {
            string text = value is DateTime date
                ? date.ToString("yyyy-MM-dd")
                : Convert.ToString(value) ?? "";

            // İçinde ayırıcı, tırnak ya da satır sonu varsa tırnağa al.
            if (text.Contains(separator) || text.Contains('"') ||
                text.Contains('\n') || text.Contains('\r'))
            {
                text = "\"" + text.Replace("\"", "\"\"") + "\"";
            }

            return text;
        }
    }
}

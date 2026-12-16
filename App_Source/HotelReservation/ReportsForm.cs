using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // 06_reports.sql içindeki 5 raporun görüntülendiği ekran.
    // Rapor seçilir, gerekiyorsa filtreler doldurulur ve "Get Report" ile
    // sonuçlar tabloya getirilir. Ekran sadece okuma yapar.
    internal class ReportsForm : Form
    {
        // Açılır listedeki raporların sırası.
        private const int ReportCustomerHistory = 0;
        private const int ReportOccupancyRevenue = 1;
        private const int ReportPreferredRoomTypes = 2;
        private const int ReportPaymentStatus = 3;
        private const int ReportDailyCheckInOut = 4;

        private ComboBox cmbReport;
        private Label lblDescription;
        private TextBox txtFirstName;
        private TextBox txtLastName;
        private DateTimePicker dtStart;
        private DateTimePicker dtEnd;
        private Label lblResult;
        private DataGridView gridResult;
        private Label lblDetail;
        private DataGridView gridDetail;

        public ReportsForm()
        {
            Text = "Reports";
            Size = new Size(1100, 720);
            StartPosition = FormStartPosition.CenterParent;

            // ---------- Rapor seçimi ----------
            Label lblReport = new Label();
            lblReport.Text = "Report:";
            lblReport.Location = new Point(25, 25);
            lblReport.AutoSize = true;

            cmbReport = new ComboBox();
            cmbReport.Location = new Point(110, 22);
            cmbReport.Width = 400;
            cmbReport.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbReport.Items.Add("1 - Reservation history by customer");
            cmbReport.Items.Add("2 - Occupancy rate and revenue by date range");
            cmbReport.Items.Add("3 - Most preferred room types");
            cmbReport.Items.Add("4 - Reservations by payment status");
            cmbReport.Items.Add("5 - Today's check-ins and check-outs");
            cmbReport.SelectedIndexChanged += (sender, e) => UpdateFilters();

            // Seçili raporun kısa açıklaması.
            lblDescription = new Label();
            lblDescription.Location = new Point(530, 25);
            lblDescription.Size = new Size(530, 40);
            lblDescription.ForeColor = Color.DimGray;

            // ---------- Rapor 1 filtreleri: ad / soyad ----------
            Label lblFirstName = new Label();
            lblFirstName.Text = "First name:";
            lblFirstName.Location = new Point(25, 68);
            lblFirstName.AutoSize = true;

            txtFirstName = new TextBox();
            txtFirstName.Location = new Point(110, 65);
            txtFirstName.Width = 150;
            txtFirstName.MaxLength = 100;

            Label lblLastName = new Label();
            lblLastName.Text = "Last name:";
            lblLastName.Location = new Point(280, 68);
            lblLastName.AutoSize = true;

            txtLastName = new TextBox();
            txtLastName.Location = new Point(360, 65);
            txtLastName.Width = 150;
            txtLastName.MaxLength = 100;

            // ---------- Rapor 2 filtreleri: tarih aralığı ----------
            // Varsayılan olarak içinde bulunulan ay seçilir.
            DateTime firstDayOfMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

            Label lblStart = new Label();
            lblStart.Text = "Start date:";
            lblStart.Location = new Point(25, 103);
            lblStart.AutoSize = true;

            dtStart = new DateTimePicker();
            dtStart.Location = new Point(110, 100);
            dtStart.Width = 150;
            dtStart.Format = DateTimePickerFormat.Short;
            dtStart.Value = firstDayOfMonth;

            Label lblEnd = new Label();
            lblEnd.Text = "End date:";
            lblEnd.Location = new Point(280, 103);
            lblEnd.AutoSize = true;

            dtEnd = new DateTimePicker();
            dtEnd.Location = new Point(360, 100);
            dtEnd.Width = 150;
            dtEnd.Format = DateTimePickerFormat.Short;
            dtEnd.Value = firstDayOfMonth.AddMonths(1).AddDays(-1);

            Button btnRun = new Button();
            btnRun.Text = "Get Report";
            btnRun.Location = new Point(530, 75);
            btnRun.Width = 180;
            btnRun.Height = 35;
            btnRun.Enabled = UserSession.CanRead;
            btnRun.Click += RunReport_Click;

            // Ad / soyad kutusunda Enter'a basınca da rapor gelsin.
            AcceptButton = btnRun;

            // ---------- Sonuçlar ----------
            lblResult = new Label();
            lblResult.Text = "Results:";
            lblResult.Location = new Point(25, 145);
            lblResult.AutoSize = true;

            gridResult = CreateGrid();

            // Sadece rapor 2'de kullanılan ikinci tablo (oda tiplerine göre).
            lblDetail = new Label();
            lblDetail.Text = "By room type:";
            lblDetail.AutoSize = true;

            gridDetail = CreateGrid();

            Button btnExportExcel = new Button();
            btnExportExcel.Text = "Excel'e Aktar (XLSX)";
            btnExportExcel.Location = new Point(25, 632);
            btnExportExcel.Width = 175;
            btnExportExcel.Height = 35;
            btnExportExcel.Enabled = UserSession.CanRead;
            btnExportExcel.Click += (sender, e) => ExportReport(
                "Excel (XLSX)",
                "Excel Dosyası (*.xlsx)|*.xlsx",
                "xlsx",
                ReportExportService.ExportToExcel);

            Button btnExportPdf = new Button();
            btnExportPdf.Text = "PDF'e Aktar";
            btnExportPdf.Location = new Point(212, 632);
            btnExportPdf.Width = 150;
            btnExportPdf.Height = 35;
            btnExportPdf.Enabled = UserSession.CanRead;
            btnExportPdf.Click += (sender, e) => ExportReport(
                "PDF",
                "PDF Dosyası (*.pdf)|*.pdf",
                "pdf",
                ReportExportService.ExportToPdf);

            Button btnExportWord = new Button();
            btnExportWord.Text = "Word'e Aktar (DOC)";
            btnExportWord.Location = new Point(374, 632);
            btnExportWord.Width = 175;
            btnExportWord.Height = 35;
            btnExportWord.Enabled = UserSession.CanRead;
            btnExportWord.Click += (sender, e) => ExportReport(
                "Word (DOC)",
                "Word Belgesi (*.doc)|*.doc",
                "doc",
                ReportExportService.ExportToWord);

            Controls.Add(lblReport);
            Controls.Add(cmbReport);
            Controls.Add(lblDescription);
            Controls.Add(lblFirstName);
            Controls.Add(txtFirstName);
            Controls.Add(lblLastName);
            Controls.Add(txtLastName);
            Controls.Add(lblStart);
            Controls.Add(dtStart);
            Controls.Add(lblEnd);
            Controls.Add(dtEnd);
            Controls.Add(btnRun);
            Controls.Add(lblResult);
            Controls.Add(gridResult);
            Controls.Add(lblDetail);
            Controls.Add(gridDetail);
            Controls.Add(btnExportExcel);
            Controls.Add(btnExportPdf);
            Controls.Add(btnExportWord);

            // İlk rapor seçili gelir; filtreler buna göre ayarlanır.
            cmbReport.SelectedIndex = ReportCustomerHistory;

            Shown += (sender, e) =>
            {
                if (!UserSession.CanRead)
                {
                    MessageBox.Show("You do not have permission to view reports.");
                }
            };
        }

        // İki tablo da aynı ayarları kullandığı için tek yerden oluşturuyoruz.
        private static DataGridView CreateGrid()
        {
            DataGridView grid = new DataGridView();
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            return grid;
        }

        // Seçilen rapora göre ilgili filtreleri açar, diğerlerini kapatır.
        private void UpdateFilters()
        {
            int report = cmbReport.SelectedIndex;

            // Rapor 1: ad ve soyad kutuları.
            txtFirstName.Enabled = report == ReportCustomerHistory;
            txtLastName.Enabled = report == ReportCustomerHistory;

            // Rapor 2: başlangıç ve bitiş tarihi.
            dtStart.Enabled = report == ReportOccupancyRevenue;
            dtEnd.Enabled = report == ReportOccupancyRevenue;

            lblDescription.Text = report switch
            {
                ReportCustomerHistory =>
                    "Enter a first name, a last name or both. Leave both empty to list all reservations.",
                ReportOccupancyRevenue =>
                    "Occupancy rate and revenue between the two dates (both dates included).",
                ReportPreferredRoomTypes =>
                    "Room types ordered by number of reservations. Cancelled reservations are not counted.",
                ReportPaymentStatus =>
                    "Reservations waiting for payment (Pending) and fully paid ones (Completed).",
                ReportDailyCheckInOut =>
                    "Guests checking in or checking out today.",
                _ => ""
            };

            // Önceki raporun sonuçlarını temizle.
            gridResult.DataSource = null;
            gridDetail.DataSource = null;
            lblResult.Text = "Results:";
            ArrangeGrids(report == ReportOccupancyRevenue);
        }

        // Rapor 2'de üstte özet, altta oda tipi tablosu gösterilir.
        // Diğer raporlarda tek bir büyük tablo vardır.
        private void ArrangeGrids(bool showDetail)
        {
            if (showDetail)
            {
                gridResult.Location = new Point(25, 170);
                gridResult.Size = new Size(1035, 90);

                lblDetail.Location = new Point(25, 275);
                gridDetail.Location = new Point(25, 300);
                gridDetail.Size = new Size(1035, 320);
            }
            else
            {
                gridResult.Location = new Point(25, 170);
                gridResult.Size = new Size(1035, 450);
            }

            lblDetail.Visible = showDetail;
            gridDetail.Visible = showDetail;
        }

        // Seçili raporu veritabanından getirir.
        private void RunReport_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanRead)
            {
                MessageBox.Show("You do not have permission to view reports.");
                return;
            }

            int report = cmbReport.SelectedIndex;

            if (report == ReportOccupancyRevenue && dtEnd.Value.Date < dtStart.Value.Date)
            {
                MessageBox.Show("End date cannot be earlier than start date.");
                return;
            }

            Cursor = Cursors.WaitCursor;

            try
            {
                switch (report)
                {
                    case ReportCustomerHistory:
                        ShowResult(ReportService.SearchReservationsByCustomer(
                            txtFirstName.Text, txtLastName.Text));
                        break;

                    case ReportOccupancyRevenue:
                        var occupancy = ReportService.GetOccupancyAndRevenue(
                            dtStart.Value.Date, dtEnd.Value.Date);
                        ShowResult(occupancy.Summary);
                        ShowTable(gridDetail, occupancy.ByRoomType);
                        break;

                    case ReportPreferredRoomTypes:
                        ShowResult(ReportService.GetMostPreferredRoomTypes());
                        break;

                    case ReportPaymentStatus:
                        ShowResult(ReportService.GetPaymentStatusReservations());
                        break;

                    case ReportDailyCheckInOut:
                        ShowResult(ReportService.GetDailyCheckInOutList());
                        break;

                    default:
                        MessageBox.Show("Please select a report.");
                        break;
                }
            }
            catch (SqlException ex)
            {
                // Stored procedure'den gelen mesajı göster.
                MessageBox.Show(ex.Message);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load report:\n" + ex.Message);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        // Ana tabloyu doldurur ve kayıt sayısını yazar.
        private void ShowResult(DataTable table)
        {
            ShowTable(gridResult, table);
            lblResult.Text = "Results: " + table.Rows.Count + " row(s)";

            if (table.Rows.Count == 0)
            {
                MessageBox.Show("No records found for this report.");
            }
        }

        // Tabloyu doldurur ve sütunları okunabilir biçime getirir.
        private static void ShowTable(DataGridView grid, DataTable table)
        {
            grid.DataSource = table;

            // Sütun çoksa ekrana sığdırmak yerine yatay kaydırma kullan.
            grid.AutoSizeColumnsMode = table.Columns.Count > 8
                ? DataGridViewAutoSizeColumnsMode.AllCells
                : DataGridViewAutoSizeColumnsMode.Fill;

            foreach (DataGridViewColumn column in grid.Columns)
            {
                Type? type = table.Columns[column.DataPropertyName]?.DataType;

                if (type == typeof(decimal))
                {
                    // Tutarlar ve yüzdeler iki basamaklı gösterilir.
                    column.DefaultCellStyle.Format = "N2";
                    column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
                else if (type == typeof(DateTime))
                {
                    // Saat bilgisi olmayan sütunlarda (DATE) sadece tarih gösterilir.
                    column.DefaultCellStyle.Format =
                        HasTimePart(table, column.DataPropertyName) ? "g" : "d";
                }
            }
        }

        // Tabloda o an görüntülenen raporu seçilen biçimde dosyaya aktarır.
        private void ExportReport(
            string formatName,
            string filter,
            string defaultExt,
            Action<string, IReadOnlyList<ReportExportSection>, string> exporter)
        {
            if (!UserSession.CanRead)
            {
                MessageBox.Show("You do not have permission to export reports.");
                return;
            }

            List<ReportExportSection> sections = CollectDisplayedSections();
            if (sections.Count == 0)
            {
                MessageBox.Show(
                    "Dışa aktarılacak rapor verisi bulunamadı. Lütfen önce bir rapor getirin.",
                    "Uyarı",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            using SaveFileDialog dialog = new SaveFileDialog();
            dialog.Title = "Raporu Dışa Aktar - " + formatName;
            dialog.Filter = filter;
            dialog.DefaultExt = defaultExt;
            dialog.AddExtension = true;
            dialog.FileName = BuildDefaultFileName(cmbReport.SelectedIndex);

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            Cursor = Cursors.WaitCursor;

            try
            {
                string reportTitle = cmbReport.SelectedItem?.ToString() ?? "Rapor";
                exporter(reportTitle, sections, dialog.FileName);

                MessageBox.Show(
                    "Rapor başarıyla dışa aktarıldı:\n" + dialog.FileName,
                    "Başarılı",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Rapor dışa aktarılamadı:\n" + ex.Message,
                    "Hata",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        // DataGridView içinde o an yüklü ve satır içeren tabloları toplar.
        private List<ReportExportSection> CollectDisplayedSections()
        {
            List<ReportExportSection> sections = new List<ReportExportSection>();
            int report = cmbReport.SelectedIndex;

            if (gridResult.DataSource is DataTable mainTable && mainTable.Rows.Count > 0)
            {
                string title = report == ReportOccupancyRevenue
                    ? "Genel Özet"
                    : (cmbReport.SelectedItem?.ToString() ?? "Rapor");
                sections.Add(new ReportExportSection(title, mainTable));
            }

            if (report == ReportOccupancyRevenue &&
                gridDetail.DataSource is DataTable detailTable &&
                detailTable.Rows.Count > 0)
            {
                sections.Add(new ReportExportSection("Oda Tiplerine Göre Kırılım", detailTable));
            }

            return sections;
        }

        private static string BuildDefaultFileName(int reportIndex)
        {
            string prefix = reportIndex switch
            {
                ReportCustomerHistory => "ReservationHistory",
                ReportOccupancyRevenue => "OccupancyAndRevenue",
                ReportPreferredRoomTypes => "MostPreferredRoomTypes",
                ReportPaymentStatus => "PaymentStatusReservations",
                ReportDailyCheckInOut => "DailyCheckInOutList",
                _ => "Report"
            };

            return prefix + "_" + DateTime.Today.ToString("yyyyMMdd");
        }

        // Sütundaki tarihlerden herhangi birinde saat bilgisi var mı?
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

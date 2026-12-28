using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace HotelReservation
{
    // 06_reports.sql içindeki 5 raporun görüntülendiği ve Excel/PDF/Word olarak dışa aktarıldığı ekran.
    internal class ReportsForm : DeskForm
    {
        private const int ReportCustomerHistory = 0;
        private const int ReportOccupancyRevenue = 1;
        private const int ReportPreferredRoomTypes = 2;
        private const int ReportPaymentStatus = 3;
        private const int ReportDailyCheckInOut = 4;

        private readonly DeskChoice cmbReport;
        private readonly Label lblDescription;
        private readonly TextBox txtFirstName;
        private readonly TextBox txtLastName;
        private readonly DeskDate dtStart;
        private readonly DeskDate dtEnd;
        private readonly DataGridView gridResult;
        private readonly DataGridView gridDetail;

        public ReportsForm()
        {
            cmbReport = Choice();
            cmbReport.Items.Add("1 - Reservation history by customer");
            cmbReport.Items.Add("2 - Occupancy rate and revenue by date range");
            cmbReport.Items.Add("3 - Most preferred room types");
            cmbReport.Items.Add("4 - Reservations by payment status");
            cmbReport.Items.Add("5 - Today's check-ins and check-outs");
            cmbReport.SelectedIndexChanged += (_, _) => UpdateFilters();

            Group(-1, 1, 280, 66, false, Field("Report", cmbReport));

            lblDescription = Caption("", 9.5f);
            lblDescription.ForeColor = Color.FromArgb(100, 84, 68);
            Row(lblDescription, 28);

            // Rapor 1 filtreleri (tab 0)
            txtFirstName = Input(100);
            txtLastName = Input(100);
            txtFirstName.KeyDown += FilterBox_KeyDown;
            txtLastName.KeyDown += FilterBox_KeyDown;
            Group(ReportCustomerHistory, 2, 166, 66, false,
                Field("First name", txtFirstName),
                Field("Last name", txtLastName));

            // Rapor 2 filtreleri (tab 1) — varsayılan olarak içinde bulunulan ay
            DateTime firstDayOfMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            dtStart = new DeskDate { Value = firstDayOfMonth };
            dtEnd = new DeskDate { Value = firstDayOfMonth.AddMonths(1).AddDays(-1) };
            Group(ReportOccupancyRevenue, 2, 166, 66, false,
                Field("Start date", dtStart),
                Field("End date", dtEnd));

            Actions(
                ActionButton("Get report", RunReport_Click, UserSession.CanRead, primary: true),
                ActionButton("Export Excel (XLSX)", (_, _) => ExportReport(
                    "Excel (XLSX)",
                    "Excel (*.xlsx)|*.xlsx",
                    "xlsx",
                    ReportExportService.ExportToExcel), UserSession.CanRead),
                ActionButton("Export PDF", (_, _) => ExportReport(
                    "PDF",
                    "PDF (*.pdf)|*.pdf",
                    "pdf",
                    ReportExportService.ExportToPdf), UserSession.CanRead),
                ActionButton("Export Word (DOC)", (_, _) => ExportReport(
                    "Word (DOC)",
                    "Word (*.doc)|*.doc",
                    "doc",
                    ReportExportService.ExportToWord), UserSession.CanRead));

            gridResult = Table("Results", -1, 165, "Select a report and choose Get report.", horizontalScroll: true);
            gridDetail = Table("By room type", ReportOccupancyRevenue, 195, "Select dates and choose Get report.", horizontalScroll: true);

            cmbReport.SelectedIndex = ReportCustomerHistory;
            Finish("Reports", 1120, 720);

            Shown += (_, _) =>
            {
                if (!UserSession.CanRead)
                {
                    HotelNotice.Warning(this, "You do not have permission to view reports.");
                }
            };
        }

        private void FilterBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                RunReport_Click(sender, EventArgs.Empty);
            }
        }

        private void UpdateFilters()
        {
            int report = cmbReport.SelectedIndex;
            ShowTab(report);

            string description = report switch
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

            Ui.Write(lblDescription, description);

            if (gridResult != null)
            {
                gridResult.DataSource = null;
            }

            if (gridDetail != null)
            {
                gridDetail.DataSource = null;
            }
        }

        private void RunReport_Click(object? sender, EventArgs e)
        {
            if (!UserSession.CanRead)
            {
                HotelNotice.Warning(this, "You do not have permission to view reports.");
                return;
            }

            int report = cmbReport.SelectedIndex;

            if (report == ReportOccupancyRevenue && dtEnd.Value.Date < dtStart.Value.Date)
            {
                HotelNotice.Warning(this, "End date cannot be earlier than start date.");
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
                        gridDetail.DataSource = occupancy.ByRoomType;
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
                        HotelNotice.Warning(this, "Please select a report.");
                        break;
                }
            }
            catch (SqlException ex)
            {
                HotelNotice.Error(this, ex.Message);
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not load report:\n" + ex.Message);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void ShowResult(DataTable table)
        {
            gridResult.DataSource = table;

            if (table.Rows.Count == 0)
            {
                HotelNotice.Info(this, "No records found for this report.");
            }
        }

        private void ExportReport(
            string formatName,
            string filter,
            string defaultExt,
            Action<string, IReadOnlyList<ReportExportSection>, string> exporter)
        {
            if (!UserSession.CanRead)
            {
                HotelNotice.Warning(this, "You do not have permission to export reports.");
                return;
            }

            List<ReportExportSection> sections = CollectDisplayedSections();
            if (sections.Count == 0)
            {
                HotelNotice.Warning(this, "No report data to export. Please run a report first.");
                return;
            }

            using SaveFileDialog dialog = new SaveFileDialog();
            dialog.Title = Ui.T("Export " + formatName);
            dialog.Filter = filter;
            dialog.DefaultExt = defaultExt;
            dialog.AddExtension = true;
            dialog.FileName = BuildDefaultFileName(cmbReport.SelectedIndex);

            IWin32Window owner = FindForm() ?? (IWin32Window)this;
            if (dialog.ShowDialog(owner) != DialogResult.OK)
            {
                return;
            }

            Cursor = Cursors.WaitCursor;

            try
            {
                string rawTitle = cmbReport.SelectedItem?.ToString() ?? "Report";
                string reportTitle = Ui.T(rawTitle);
                exporter(reportTitle, sections, dialog.FileName);

                HotelNotice.Success(this, "Report exported successfully:\n" + dialog.FileName);
            }
            catch (Exception ex)
            {
                HotelNotice.Error(this, "Could not export report:\n" + ex.Message);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private List<ReportExportSection> CollectDisplayedSections()
        {
            List<ReportExportSection> sections = new List<ReportExportSection>();
            int report = cmbReport.SelectedIndex;

            if (gridResult.DataSource is DataTable mainTable && mainTable.Rows.Count > 0)
            {
                string title = report == ReportOccupancyRevenue
                    ? (Ui.Turkish ? "Genel Özet" : "Summary")
                    : Ui.T(cmbReport.SelectedItem?.ToString() ?? "Report");
                sections.Add(new ReportExportSection(title, mainTable));
            }

            if (report == ReportOccupancyRevenue &&
                gridDetail.DataSource is DataTable detailTable &&
                detailTable.Rows.Count > 0)
            {
                sections.Add(new ReportExportSection(Ui.T("By room type"), detailTable));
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
    }
}

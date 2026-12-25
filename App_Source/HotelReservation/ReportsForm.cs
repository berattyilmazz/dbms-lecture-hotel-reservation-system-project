using System.Data;

namespace HotelReservation;

// Read-only reporting page, using the same layout and permissions as the front desk.
internal sealed class ReportsForm : DeskForm
{
    private readonly TextBox firstName = Input(100);
    private readonly TextBox lastName = Input(100);
    private readonly DeskDate from = new() { Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1) };
    private readonly DeskDate to = new() { Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1).AddDays(-1) };

    public ReportsForm()
    {
        Tabs("Customer history", "Occupancy and revenue", "Preferred room types", "Payment status", "Daily arrivals and departures");

        Group(0, 2, 166, 66, false, Field("First name", firstName), Field("Last name", lastName));
        var history = Table("Customer history", 0, 300, "Run the report to view records.");
        var resetHistory = AddReport(0, "Customer history", new[] { history },
            () => new[] { ReportService.SearchReservationsByCustomer(firstName.Text, lastName.Text) });
        firstName.TextChanged += (_, _) => resetHistory();
        lastName.TextChanged += (_, _) => resetHistory();

        Group(1, 2, 166, 66, false, Field("Start date", from), Field("End date", to));
        var summary = Table("Overall summary", 1, 145, "Run the report to view records.");
        var breakdown = Table("By room type", 1, 225, "Run the report to view records.");
        var resetOccupancy = AddReport(1, "Occupancy and revenue", new[] { summary, breakdown },
            () =>
            {
                var result = ReportService.GetOccupancyAndRevenue(from.Value, to.Value);
                return new[] { result.Summary, result.ByRoomType };
            }, () => from.Value <= to.Value,
            new[] { "Overall summary", "By room type" });
        from.ValueChanged += (_, _) => resetOccupancy();
        to.ValueChanged += (_, _) => resetOccupancy();

        var preference = Table("Preferred room types", 2, 300, "Run the report to view records.");
        AddReport(2, "Preferred room types", new[] { preference }, () => new[] { ReportService.GetMostPreferredRoomTypes() });

        var payments = Table("Payment status", 3, 300, "Run the report to view records.");
        AddReport(3, "Payment status", new[] { payments }, () => new[] { ReportService.GetPaymentStatusReservations() });

        var daily = Table("Daily arrivals and departures", 4, 300, "Run the report to view records.");
        AddReport(4, "Daily arrivals and departures", new[] { daily }, () => new[] { ReportService.GetDailyCheckInOutList() });
        Finish("Reports", 1160, 700);
    }

    // Each tab keeps only its own latest successful query; changed filters clear old data.
    private Action AddReport(int tab, string title, DataGridView[] grids,
        Func<DataTable[]> query, Func<bool>? valid = null, string[]? sectionTitles = null)
    {
        DataTable[]? results = null;
        var export = ActionButton("Export Excel", (_, _) =>
        {
            if (!UserSession.CanRead || results is null || !results.Any(t => t.Rows.Count > 0)) return;
            using var dialog = new SaveFileDialog
            {
                Title = Ui.T("Export Excel"),
                Filter = "Excel (*.xlsx)|*.xlsx",
                DefaultExt = "xlsx",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = title.Replace(" ", "_") + "_" + DateTime.Today.ToString("yyyyMMdd") + ".xlsx"
            };
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
            try
            {
                ReportExportService.ExportToExcel(title,
                    results.Select((table, i) => new ReportExportSection(sectionTitles?[i] ?? title, table)).ToArray(),
                    dialog.FileName);
                HotelNotice.Success(this, "Report exported successfully.");
            }
            catch (Exception ex) { HotelNotice.Error(this, "Could not export report:\n" + ex.Message); }
        }, false);

        void Reset()
        {
            results = null;
            export.Enabled = false;
            foreach (var grid in grids) grid.DataSource = null;
        }

        var run = ActionButton("Run report", (_, _) =>
        {
            Reset();
            if (!UserSession.CanRead)
            {
                HotelNotice.Warning(this, "You do not have permission to view reports.");
                return;
            }
            if (valid != null && !valid())
            {
                HotelNotice.Warning(this, "End date must not be earlier than start date.");
                return;
            }
            try
            {
                var tables = query();
                for (int i = 0; i < grids.Length; i++) grids[i].DataSource = tables[i];
                results = tables;
                export.Enabled = tables.Any(t => t.Rows.Count > 0);
                if (!export.Enabled) HotelNotice.Info(this, "No records found.");
            }
            catch (Exception ex)
            {
                Reset();
                HotelNotice.Error(this, "Could not load report:\n" + ex.Message);
            }
        }, UserSession.CanRead, true);

        Buttons(tab, run, export);
        return Reset;
    }
}

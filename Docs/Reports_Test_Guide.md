# Reports integration – presentation verification

This branch extends the redesigned front-desk interface with the original five SQL reports.
No seed data or existing database tables are modified. The Excel export uses the existing
ClosedXML dependency. The PDF and HTML-based Word exporters on main are not integrated
into this branch.

## LocalDB setup (Windows PowerShell)

From the repository root, with the database already initialized:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -d HotelReservationDb -E -b -i ".\Database_Scripts\06_reports.sql"
$env:HOTEL_DB_CONNECTION = 'Server=(localdb)\MSSQLLocalDB;Database=HotelReservationDb;Integrated Security=True;TrustServerCertificate=True;'
dotnet build .\App_Source\HotelReservation\HotelReservation.csproj
dotnet run --project .\App_Source\HotelReservation\HotelReservation.csproj
```

The SQL file creates or alters only report procedures and views; it is safe to rerun.

## Manual verification checklist

- Sign in as Admin (or another account with Read permission). Open Reports.
- Customer history: enter Demo / Guest, run, check reservation 1192 if the original demo data is still present.
- Occupancy and revenue: choose 1–31 December 2026; run; verify the summary and room-type breakdown.
- Preferred room types, Payment status and Daily arrivals and departures: run each and compare with the corresponding SQL view.
- Export the occupancy report to a new .xlsx file. Open it in Excel: both populated result sections should appear as separate worksheets.
- Change an input after running a report. Old results should clear and Excel export should be disabled until the report is rerun.
- Choose an end date earlier than the start date. Confirm a warning is displayed.
- As a read-only account, confirm Reports is available but customer insert/update/delete is blocked. As an account without Read permission, confirm Reports is hidden. Use disposable test accounts and do not change Admin permissions.
- From Customers, test Export customers/Export reservations to new files and open them in Excel.
- Verify the backup file without overwriting the live database. A full restore is a separate recovery test and must be performed against a disposable database; do not restore over the active demo database for this checklist.

These are verification steps, not claims of completed tests.

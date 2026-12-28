# Team presentation copy

Windows, .NET 8 SDK + Desktop Runtime and SQL Server LocalDB (MSSQLLocalDB) are required.
From the repository root run ` .\Start-Demo.ps1 ` in PowerShell. Use this command every time.
Do not run 06_demo_data.sql for this copy. It is a separate small example.

Start-Demo opens Overview directly as a read-only guest without a password.
To show the Admin screens, run ` .\Start-Demo.ps1 -Admin `. It asks for a new password for the
demo Admin account and then opens the normal login screen (username: Admin).
The copy includes the reports, sample payments and a few deleted records.
Staff accounts are preserved as data. New copies use random credentials that are never displayed.
The normal application still requires login and uses its usual database.
A snapshot-specific HotelDemo_ database is created. Later runs reuse it, including any local edits.
The overview uses the computer date. A snapshot freezes records, not the calendar or future changes.
Never run the backup/restore feature against a database you intend to keep without verifying the target.

Maintainer only: dotnet run --project Demo/TeamDemo.csproj -- export
Run only against the synthetic 120-room classroom dataset. Review Hotel.json before committing.
Re-export after rolling the presentation dates if a new snapshot is needed.

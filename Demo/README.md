# Team presentation copy

Windows, .NET 8 SDK + Desktop Runtime and SQL Server LocalDB (MSSQLLocalDB) are required.
From the repository root run ` .\Start-Demo.ps1 ` in PowerShell. Use this command every time.
Do not run 06_demo_data.sql for this copy. It is a separate small example.

First run: set a disposable password (10-128 characters) for the eight accounts in your local
demo only. Sign in as Admin or with one of the exported usernames. Do not use a real password.
The original database, credentials and permissions are not changed.
A snapshot-specific HotelDemo_ database is created. Later runs reuse it, including any local edits.
The overview uses the computer date. A snapshot freezes records, not the calendar or future changes.
Never run the backup/restore feature against a database you intend to keep without verifying the target.

Maintainer only: dotnet run --project Demo/TeamDemo.csproj -- export
Run only against the synthetic 120-room classroom dataset. Review Hotel.json before committing.
Re-export after rolling the presentation dates if a new snapshot is needed.

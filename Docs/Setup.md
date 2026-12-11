# Hotel Reservation System - Setup

## Requirements

- Windows
- .NET 8 SDK and .NET 8 Desktop Runtime
- SQL Server or SQL Server LocalDB
- Visual Studio or VS Code

## Database

1. Create a database named `HotelReservationDb`.
2. Open and run `Database_Scripts/01_schema.sql` once.
3. Check that the seven tables were created.

Run the schema script only on a new database. It creates tables and
will report errors if the tables already exist.

## Connection and Run

For LocalDB, open PowerShell in the project folder and run:

```powershell
$env:HOTEL_DB_CONNECTION = 'Server=(localdb)\MSSQLLocalDB;Database=HotelReservationDb;Integrated Security=True;TrustServerCertificate=True;'
```

Then start the application:

```powershell
dotnet run --project .\App_Source\HotelReservation\HotelReservation.csproj
```

This connection setting applies only to the current terminal session.
For another SQL Server instance, change the server name accordingly.

## First Admin Account

1. Enter a password of at least 10 characters in the password field.
2. Click **Initial Admin Setup**.
3. Log in with the username `Admin` and the password you chose.

The initial setup is available only when the `AppUsers` table is empty.
Do not share or commit passwords.

## Backup and Restore

Log in as `Admin` and open **Backup and Restore**. The selected file
path must be accessible from the computer running SQL Server.

Backup can overwrite an existing file. Restore replaces the current
database with the selected backup and closes active connections.
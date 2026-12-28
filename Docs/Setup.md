# Hotel Reservation System - Setup

## Requirements

- Windows
- .NET 8 SDK and .NET 8 Desktop Runtime
- SQL Server or SQL Server LocalDB
- Visual Studio or VS Code

## Database

1. Create a database named `HotelReservationDb`.
2. Open and run `Database_Scripts/01_schema.sql` once.
3. Check that the seven tables were created (script 05 adds the eighth).
4. Open and run `Database_Scripts/04_rooms_reservations.sql`.
5. Open and run `Database_Scripts/05_customers_archive_import.sql`.
6. Open and run `Database_Scripts/06_reports.sql`.

Run the schema script only on a new database. It creates tables and
will report errors if the tables already exist.

The `04` script adds the sample room types, the triggers and the
stored procedures for rooms and reservations. It can be run again
after a change.

The `05` script adds the `DeletedCustomerRecords` table, extra columns
for the reservation archive, and the stored procedures for deleting and
importing. Run it after `04`. It can also be run again.

The `06_reports.sql` script adds the two stored procedures and three views
used by the **Reports** screen. Without it the reports cannot be opened.
It can also be run again.

## Room types and optional presentation data

Opening Rooms as Admin or with Insert permission fills in missing Single,
Double and Suite types. Existing types, prices and capacities are preserved.
Read-only users do not create data. This is not a substitute for the initial
schema and procedure setup above. On an existing installation with the schema
already present, run 04, 05 and 06_reports if procedures, triggers or views are missing.

For an empty local demo only, run Database_Scripts/06_demo_data.sql once
after 01, 04 and 05, before entering rooms or customers. It skips nonempty
hotel data and never creates or changes accounts. Each computer uses its
own Admin login. Dates are relative to the SQL Server date on installation.
Expect 12 rooms, 16 customers, 13 bookings, 10 payments and two archive
examples. On that day Overview should show 5 free, 6 occupied, 3 arrivals
and 2 departures. The demo does not reset itself or shift dates on later runs.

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
For SQL Server Express, use `Server=localhost\SQLEXPRESS`.

## First Admin Account

1. Enter a password of at least 10 characters in the password field.
2. Click **Initial Admin Setup**.
3. Log in with the username `Admin` and the password you chose.

The initial setup is available only when the `AppUsers` table is empty.
Do not share or commit passwords.

## User Management

Log in as `Admin` and open **User management** to add users, set their Read,
Insert, Update and Delete permissions, activate or deactivate an account,
change a password, or delete a user. The Admin account itself cannot be
deactivated, deleted or restricted; only its password can be changed.

## Customer Import and Export

Open **Customers** and click **Import Customers** to load an `.xlsx`,
`.csv` or `.txt` file into the `Customers` table. The first line must
contain the column names:

`FirstName, LastName, NationalId, PassportNo, Phone, Email`

In `.csv` and `.txt` files, columns can be separated by semicolons,
commas or tabs. In `.xlsx` files, the first sheet is read. Rows with
missing or duplicate information are skipped and listed with the reason.

`Docs/Samples/customers_sample.csv` is an example with made-up data.
Its last three rows are wrong on purpose: five rows are added to an empty
table and three are skipped.

## Backup and Restore

Log in as `Admin` and open **Backup and Restore**. The selected file
path must be accessible from the computer running SQL Server.

Backup can overwrite an existing file. Restore replaces the current
database with the selected backup and closes active connections.
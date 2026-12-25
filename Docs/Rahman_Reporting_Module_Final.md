**Düzce University — Department of Computer Engineering | Database Management Systems**

# Reporting Module — Hotel Reservation System

- **Author:** Rahman
- **Course:** Database Management Systems (Term Project)
- **Date:** December 2026
- **Repository:** `dbms-lecture-hotel-reservation-system-project` (`rahman` branch, commit `49fc91a`)
- **Course Specification Scope:** Items **4c** (five reports, at least two implemented as stored procedures with user-input filters), **4d** (exporting the currently displayed report to PDF, DOC, or XLS/XLSX), and **9** (ER/schema documentation, SQL objects, sample report screens, and DVD submission readiness)

---

## 1. Module Scope and Requirement Coverage

On 25 December 2026, reservation `1191` (Murat Günay) is scheduled to leave room `310`, and reservation `1009` (Esra Bulut) is scheduled to check in to the same room. A receptionist needs both records on the daily list so neither handover task is missed. A manager counting occupancy for the night of 25 December must count room `310` only once, because the departing guest does not stay overnight. That single room illustrates why the reporting module separates operational, financial, and analytical questions into dedicated SQL objects rather than relying on one generic query.

This module implements five reports in `Database_Scripts/06_reports.sql` (two stored procedures accepting parameters and three views with fixed business rules) and exposes them through a read-only Windows Forms screen (`ReportsForm.cs`). It also exports the exact tables currently loaded on screen to Excel (`.xlsx`), PDF (`.pdf`), and Word (`.doc`).

**Table 1. Reporting module coverage (Course Items 4c and 4d)**

| Report | SQL Object & Type | User Input / Scope | Course Requirement | Question Answered |
|---|---|---|---|---|
| 1. Customer history | `sp_SearchReservationsByCustomer` (Stored Procedure) | First name, last name, or both (optional `@FullName` in T-SQL) | 4c (SP + text-box search) | Which stays belong to this guest and how much balance remains? |
| 2. Occupancy and revenue | `sp_GetOccupancyAndRevenueReport` (Stored Procedure) | Start date and end date (inclusive) | 4c (SP + date parameters) | How many room-nights are booked and what revenue falls in this period? |
| 3. Room preferences | `vw_MostPreferredRoomTypes` (View) | All non-cancelled reservations | 4c (5 reports) | Which room type and specific room receive the most bookings? |
| 4. Payment status | `vw_PaymentStatusReservations` (View) | All non-cancelled reservations | 4c (5 reports) | Which bookings are fully paid and which still carry an unpaid balance? |
| 5. Daily movements | `vw_DailyCheckInOutList` (View) | SQL Server host date (`SYSDATETIME()`) | 4c (5 reports) | Who is due to check in or check out today, and is the task done? |
| Export displayed report | `ReportExportService.cs` + `ReportsForm.cs` | Currently displayed `DataGridView` table(s) | 4d (PDF / DOC / XLSX) | Can the visible report be saved cleanly as `.xlsx`, `.pdf`, or `.doc`? |

### 1.1 Demonstration Dataset and Verification Boundaries

All worked examples in this document come from the project demonstration snapshot:

- **350** customers
- **120** rooms (**64** Double, **34** Single, **22** Suite; **2** rooms marked `Maintenance`)
- **190** non-cancelled reservations
- **0** payment transactions recorded in the snapshot
- **Reference dates:** `25 December 2026` for the daily movement walkthrough and `28–30 December 2026` for the occupancy and revenue window

Because the snapshot contains no rows in `Payments`, it directly verifies unpaid balances and zero-payment edge cases. Partial and completed payment scenarios are presented separately as worked examples in Section 7 so they are not confused with the saved snapshot.

**Verification status:** The numeric values in Tables 2–6 were computed from the saved demonstration snapshot, and Excel (`.xlsx`) and Word (`.doc`) file generation was verified in isolation without launching the full desktop app or PDF engine. Live SQL Server execution, real `Payments` table updates, `SaveFileDialog` interaction, QuestPDF (`.pdf`) generation, and desktop rendering in Excel, Word, and PDF viewers are explicitly marked **To be verified in live test**.

---

## 2. Schema Dependencies and Application Data Flow

Most reporting queries start from `Reservations`, which links each stay to a guest (`Customers`) and a physical room (`Rooms`). `Rooms` connects to `RoomTypes` for category names and capacity, while `Payments` attaches zero or more payment records to a reservation. Figure 1 summarizes the five tables used by `06_reports.sql` (based on `Database_Scripts/01_schema.sql`).

```mermaid
erDiagram
    RoomTypes ||--o{ Rooms : "categorizes (RoomTypeId)"
    Rooms ||--o{ Reservations : "booked in (RoomId)"
    Customers ||--o{ Reservations : "makes (CustomerId)"
    Reservations ||--o{ Payments : "settled by (ReservationId)"

    RoomTypes {
        int RoomTypeId PK
        nvarchar Name UK
        int Capacity
        decimal BasePrice
    }

    Rooms {
        int RoomId PK
        int RoomTypeId FK
        nvarchar RoomNumber UK
        int FloorNumber
        decimal NightlyPrice
        nvarchar Status
    }

    Customers {
        int CustomerId PK
        nvarchar FirstName
        nvarchar LastName
        nvarchar NationalId UK
        nvarchar PassportNo UK
        nvarchar Phone
        nvarchar Email
    }

    Reservations {
        int ReservationId PK
        int CustomerId FK
        int RoomId FK
        date CheckInDate
        date CheckOutDate
        decimal TotalAmount
        nvarchar Status
        datetime2 CreatedAt
    }

    Payments {
        int PaymentId PK
        int ReservationId FK
        decimal Amount
        datetime2 PaymentDate
        nvarchar PaymentMethod
        nvarchar Status
    }
```

> **Live Screenshot Note (Figure 1 — SSMS Database Diagram, Item 9):** Before final Word/PDF submission, open SQL Server Management Studio (SSMS) → `HotelReservationDb` → `Database Diagrams` → `New Database Diagram`, add all seven core tables (`RoomTypes`, `Rooms`, `Customers`, `Reservations`, `Payments`, `AppUsers`, `DeletedReservationRecords`), arrange the relationships without overlapping lines, and insert the screenshot here. (Include `DeletedCustomerRecords` as well if `05_customers_archive_import.sql` has been applied.)

### 2.1 Preventing Join Fan-Out with `APPLY` Subqueries

A customer can hold multiple reservations, and a reservation can receive multiple payment records. Joining `Payments` directly to `Reservations` before summing `TotalAmount` causes row multiplication: two payments against a TRY 6,000 booking produce two rows with `TotalAmount = 6,000`, inflating the summed charge to TRY 12,000.

To avoid join fan-out, the reporting queries aggregate payments per `ReservationId` inside `OUTER APPLY` or `CROSS APPLY` subqueries (`ISNULL(SUM(...), 0)`). This guarantees one summary row per reservation before outer joins or totals are computed, preserves bookings with zero payments (and room types with zero bookings in `vw_MostPreferredRoomTypes`), and allows `TOP (1)` tie-breaking inside `OUTER APPLY` to pick the most frequently booked room per category.

### 2.2 ADO.NET and WinForms Pipeline (`Db.cs`, `ReportService.cs`, `ReportsForm.cs`)

The reporting screen operates strictly in read-only mode and enforces `UserSession.CanRead` in four places inside `ReportsForm.cs`: the `Shown` event, button `Enabled` properties (`Get Report` and the three export buttons), `RunReport_Click`, and `ExportReport`.

1. **Form layer (`ReportsForm.cs`):** Maps the selected `ComboBox` item (`DropDownList`) to one of five report constants, toggles filter inputs via `UpdateFilters()`, clears previous grids when switching reports, and calls `ReportService`.
2. **Service layer (`ReportService.cs`):** Calls stored procedures with `CommandType.StoredProcedure` and typed `SqlParameter` values, and executes fixed `SELECT` queries against the three views.
3. **Connection factory (`Db.cs`):** `Db.Open()` reads the `HOTEL_DB_CONNECTION` environment variable; if unset or blank, it falls back to `Server=localhost;Database=HotelReservationDb;Integrated Security=True;TrustServerCertificate=True;`. If `connection.Open()` throws, the `catch` block disposes the `SqlConnection` before rethrowing.
4. **Result loading (`ReportService.ReadTables`):** Uses `SqlDataReader` and `DataTable.Load(reader)` in a `while (!reader.IsClosed)` loop. `DataTable.Load` advances to the next result set after reading one and closes the reader after the last set. View helpers return `ReadTables(command)[0]`; `GetOccupancyAndRevenue` returns two separate `DataTable` objects so the hotel-wide summary never mixes into the room-type breakdown.

```csharp
private static DataTable GetView(string query)
{
    using SqlConnection connection = Db.Open();
    using SqlCommand command = new SqlCommand(query, connection);
    return ReadTables(command)[0];
}

private static List<DataTable> ReadTables(SqlCommand command)
{
    List<DataTable> tables = new List<DataTable>();
    using SqlDataReader reader = command.ExecuteReader();

    while (!reader.IsClosed)
    {
        DataTable table = new DataTable();
        table.Load(reader);
        tables.Add(table);
    }

    if (tables.Count == 0)
    {
        tables.Add(new DataTable());
    }

    return tables;
}
```

In `ReportsForm.ShowTable`, grids with more than 8 columns switch to `DataGridViewAutoSizeColumnsMode.AllCells` (horizontal scroll instead of cramped columns), while tables with 8 or fewer columns use `Fill`. Decimal columns are right-aligned with format `N2`; `DateTime` columns use `d` (date only) unless `HasTimePart()` detects a non-zero time component, in which case `g` is used.

---

## 3. Report 1: Customer Reservation History (`sp_SearchReservationsByCustomer`)

Front-desk staff frequently receive calls where a guest gives only a surname, a first name, or both. `sp_SearchReservationsByCustomer` handles all three cases from the same screen without requiring separate lookup forms.

### 3.1 Parameter Passing and Wildcard Escaping

In `ReportsForm.cs`, `txtFirstName` and `txtLastName` are active only when Report 1 is selected (`MaxLength = 100`, matching the stored procedure parameter sizes). `AcceptButton = btnRun` lets the user trigger the query by pressing Enter. `ReportService.SearchReservationsByCustomer` passes both fields as typed `SqlDbType.NVarChar(100)` parameters:

```csharp
command.CommandType = CommandType.StoredProcedure;
command.Parameters.Add("@FirstName", SqlDbType.NVarChar, 100).Value =
    ToLikeValue(firstName);
command.Parameters.Add("@LastName", SqlDbType.NVarChar, 100).Value =
    ToLikeValue(lastName);
```

Because the SQL query builds `LIKE N'%' + @Param + N'%'`, `ToLikeValue` trims whitespace, converts blank inputs to `DBNull.Value` (disabling that filter), and escapes literal SQL pattern characters in a specific order—`[` first, then `%` and `_`:

```csharp
private static object ToLikeValue(string? text)
{
    if (string.IsNullOrWhiteSpace(text))
    {
        return DBNull.Value;
    }

    return text.Trim()
        .Replace("[", "[[]")
        .Replace("%", "[%]")
        .Replace("_", "[_]");
}
```

Replacing `[` before `%` and `_` prevents the brackets added around `%` and `_` from being escaped a second time. All user text travels strictly as SQL parameters, blocking SQL injection.

### 3.2 Procedure Logic (`06_reports.sql`)

Inside `sp_SearchReservationsByCustomer`:

- Inputs are normalized with `NULLIF(LTRIM(RTRIM(...)), N'')` so direct SSMS calls with empty strings behave like `NULL`.
- A third optional parameter, `@FullName NVARCHAR(201) = NULL`, supports combined-name searches in direct T-SQL calls (the WinForms UI uses the separate first-name and last-name fields).
- Active filters combine with `AND`; omitting all parameters returns the full reservation history.
- `OUTER APPLY` computes `PaidAmount` strictly from `Payments` rows where `Status = N'Completed'`, and a `CASE` expression floors `RemainingAmount` at `0`.
- `Cancelled` reservations remain in the output so reception can answer questions about past cancellations.
- Results are sorted by `c.LastName, c.FirstName, r.CheckInDate DESC` and include **19 columns** (`ReservationId`, `CustomerId`, `FirstName`, `LastName`, `CustomerName`, `NationalId`, `PassportNo`, `Phone`, `Email`, `RoomNumber`, `RoomType`, `CheckInDate`, `CheckOutDate`, `Nights`, `TotalAmount`, `PaidAmount`, `RemainingAmount`, `ReservationStatus`, `CreatedAt`).
- The query ends with `OPTION (RECOMPILE)` so SQL Server builds an execution plan tailored to whichever combination of parameters is non-`NULL` on each call instead of reusing a cached plan optimized for a different parameter pattern.

```sql
EXEC sp_SearchReservationsByCustomer
    @FirstName = N'Esra',
    @LastName  = N'Bulut';
```

**Table 2. Expected matches on the demonstration dataset (`sp_SearchReservationsByCustomer`)**

| First name | Last name | Rows | Example output |
|---|---|---:|---|
| `Esra` | Blank | 3 | `Esra Bulut` and two other guests |
| Blank | `Bulut` | 2 | `Esra Bulut` and `Meltem Bulut` |
| `Esra` | `Bulut` | 1 | Reservation `1009` (Room `310`, Single, `2026-12-25` to `2026-12-28`, 3 nights, TRY 6,000, Remaining TRY 6,000) |
| Blank | Blank | 190 | Full reservation history |

Esra Bulut's stay (`1009`) spans 25–28 December, so `DATEDIFF(DAY, CheckInDate, CheckOutDate)` returns `3` nights and `TotalAmount` is TRY `6,000`. With zero completed payments in the snapshot, `RemainingAmount` is also TRY `6,000`.

> **Live Screenshot Note (Figure 2 — Report 1 in `ReportsForm`):** Select `1 - Reservation history by customer`, enter `Esra` in **First name** and `Bulut` in **Last name**, and click **Get Report**. Confirm the label displays `Results: 1 row(s)` and scroll horizontally to verify `ReservationId = 1009`, `RoomNumber = 310`, `Nights = 3`, `TotalAmount = 6,000.00`, `PaidAmount = 0.00`, and `RemainingAmount = 6,000.00`.

---

## 4. Report 2: Occupancy Rate and Revenue by Date Range (`sp_GetOccupancyAndRevenueReport`)

Counting reservations that overlap a date window cannot measure true occupancy: a six-night stay with only three nights inside the selected period should contribute three room-nights, not six, and not one flat booking count. `sp_GetOccupancyAndRevenueReport` measures occupancy in **room-nights** (one room booked for one night) and prorates reservation charges across the nights falling inside the period.

### 4.1 Date Validation and Inclusive Range Boundary

The form checks `dtEnd.Value.Date < dtStart.Value.Date` before opening a connection, and `dtStart`/`dtEnd` default to the first and last day of the current month. `ReportService.GetOccupancyAndRevenue` passes both dates as `SqlDbType.Date`. The stored procedure repeats validation with `RAISERROR` for `NULL` or reversed dates so direct SSMS calls obey the same rules:

```sql
EXEC sp_GetOccupancyAndRevenueReport
    @StartDate = '2026-12-28',
    @EndDate   = '2026-12-30';
```

To treat both endpoints as inclusive (28, 29, and 30 December = 3 nights), the procedure computes an exclusive upper bound one day after `@EndDate`, matching how hotel checkout dates work:

```sql
DECLARE @PeriodEnd  DATE = DATEADD(DAY, 1, @EndDate);
DECLARE @DayCount   INT  = DATEDIFF(DAY, @StartDate, @PeriodEnd);
DECLARE @TotalRooms INT  = (SELECT COUNT(*) FROM Rooms);

WHERE r.Status <> N'Cancelled'
  AND r.CheckInDate  < @PeriodEnd
  AND r.CheckOutDate > @StartDate;
```

### 4.2 Materializing `#PeriodReservations`

For every non-cancelled reservation overlapping `[StartDate, PeriodEnd)`, two `CASE` expressions clamp the stay to the requested window (`max(CheckInDate, @StartDate)` and `min(CheckOutDate, @PeriodEnd)`), and `DATEDIFF` calculates `NightsInPeriod`. The procedure inserts these rows into a local temporary table `#PeriodReservations`, uses it for both result sets, and drops it at the end:

1. **Result Set 1 — Hotel Summary (11 columns):** `StartDate`, `EndDate`, `DayCount`, `TotalRooms`, `AvailableRoomNights`, `OccupiedRoomNights`, `OccupancyRatePercent`, `ReservationCount`, `RoomRevenue`, `CollectedRevenue`, `PendingPayments`.
2. **Result Set 2 — By Room Type (8 columns):** `RoomTypeId`, `RoomType`, `RoomCount`, `AvailableRoomNights`, `OccupiedRoomNights`, `OccupancyRatePercent`, `ReservationCount`, `RoomRevenue`, using `LEFT JOIN Rooms` and `LEFT JOIN #PeriodReservations` so room categories with zero bookings still appear with `0` values. Ordered by `OccupancyRatePercent DESC, RoomRevenue DESC`.

Storing the clamped stays once in `#PeriodReservations` avoids repeating the date-clamping logic and ensures the hotel-wide totals and room-type breakdown are always derived from the exact same set of rows.

### 4.3 Consecutive Bookings on Room 310 and Charge Proration

**Table 3. Consecutive reservations for room 310 (28–30 December 2026)**

| Booking | Arrival | Departure | Total nights | Nights in period |
|---|---|---|---:|---:|
| `1009` | 25 Dec 2026 | 28 Dec 2026 | 3 | 0 |
| `1105` | 28 Dec 2026 | 3 Jan 2027 | 6 | 3 |

Booking `1009` checks out on the morning of 28 December (`CheckOutDate` is not `> @StartDate`), so it is excluded and contributes `0` nights. Booking `1105` checks in on 28 December for six nights at TRY `12,000`. Its prorated charge for the three nights in the window is:

$$\text{RoomRevenue} = 12{,}000 \times \frac{3}{6} = \text{TRY } 6{,}000$$

Because the formula reads `Reservations.TotalAmount` rather than the current `Rooms.NightlyPrice`, later room price edits do not alter historical revenue reports.

---

## 5. Interpreting Occupancy and Revenue Results (28–30 December 2026)

In `ReportsForm`, selecting Report 2 switches the screen into a dual-grid layout (`ArrangeGrids(true)`): `gridResult` (top, 11 columns, horizontal scroll) displays the hotel summary, and `gridDetail` (bottom, 8 columns, `Fill` mode) displays the room-type breakdown.

**Table 4. Capacity, occupied room-nights, and allocated charges (28–30 December 2026)**

| Type | Rooms | Capacity (room-nights) | Booked (room-nights) | Rate | Reservations | Charge (TRY) |
|---|---:|---:|---:|---:|---:|---:|
| Single | 34 | 102 | 84 | 82.35% | 46 | 168,750 |
| Suite | 22 | 66 | 54 | 81.82% | 29 | 354,750 |
| Double | 64 | 192 | 150 | 78.13% | 81 | 501,000 |
| **Total** | **120** | **360** | **288** | **80.00%** | **156** | **1,024,500** |

*Note:* Capacity = `Rooms × 3 days`. Occupancy rate is rounded to two decimal places (`DECIMAL(5,2)`).

### 5.1 Checking the Hotel Total

Across 120 rooms and 3 nights, total capacity is $120 \times 3 = 360$ room-nights. Each night in the demonstration dataset has 96 booked rooms, totaling $96 \times 3 = 288$ booked room-nights across 156 overlapping reservations:

$$\text{OccupancyRatePercent} = \frac{288}{360} \times 100 = 80.00\%$$

Two design rules explain why this figure can differ from a live front-desk count:

1. **Maintenance rooms remain in the denominator:** `@TotalRooms` counts all 120 rows in `Rooms`, including the 2 rooms marked `Maintenance`.
2. **Booked occupancy includes future stays:** `Reserved` bookings count alongside `CheckedIn` and `Completed` stays; only `Cancelled` rows are excluded.

### 5.2 Revenue vs. Payment Totals

`sp_GetOccupancyAndRevenueReport` returns three financial metrics so stay value is never confused with cash received:

- **`RoomRevenue` (TRY 1,024,500):** Sum of prorated `Reservations.TotalAmount` for nights falling inside 28–30 December.
- **`CollectedRevenue` (TRY 0 in snapshot):** Sum of `Payments.Amount` where `Status = N'Completed'` and `PaymentDate >= @StartDate AND PaymentDate < @PeriodEnd`.
- **`PendingPayments` (TRY 0 in snapshot):** Sum of `Payments.Amount` where `Status = N'Pending'` and `PaymentDate` falls inside the same window.

Because the demonstration snapshot contains no rows in `Payments`, both payment totals are `0` even though TRY `1,024,500` of room nights are booked.

> **Live Screenshot Note (Figure 3 — Report 2 in `ReportsForm`):** Select `2 - Occupancy rate and revenue by date range`, set **Start date** to `28.12.2026` and **End date** to `30.12.2026`, and click **Get Report**. Capture both grids together so the upper summary (`360`, `288`, `80.00`, `1,024,500.00`) and lower room-type table (`Single`, `Suite`, `Double`) are legible.

---

## 6. Report 3: Most Preferred Room Types (`vw_MostPreferredRoomTypes`)

Looking only at Table 4, Single rooms appear to lead because their three-day occupancy rate is highest (`82.35%`). `vw_MostPreferredRoomTypes` answers a different question: across all non-cancelled bookings in the database, which category generates the highest booking volume and revenue?

### 6.1 Ranking and Tie-Breaking Logic

Because SQL Server views cannot enforce a final `ORDER BY` without `TOP`, `vw_MostPreferredRoomTypes` exposes a `PreferenceRank` column and `ReportService.GetMostPreferredRoomTypes()` applies `ORDER BY PreferenceRank, RoomType`. Inside the view (`06_reports.sql`):

- `CROSS APPLY` (`rc`) counts physical rooms per `RoomTypeId`.
- `CROSS APPLY` (`st`) aggregates non-cancelled `ReservationCount`, `TotalNights`, and `TotalRevenue` for that room type.
- `OUTER APPLY (SELECT TOP (1) ... ORDER BY COUNT(*) DESC, ro.RoomNumber)` retrieves `MostPreferredRoomNumber` and `MostPreferredRoomReservationCount`, keeping room types with zero bookings and breaking ties by selecting the lowest room number.
- Window functions compute share and rank without an extra self-join:

```sql
CAST(ISNULL(100.0 * st.ReservationCount
            / NULLIF(SUM(st.ReservationCount) OVER (), 0), 0)
     AS DECIMAL(5,2)) AS ReservationSharePercent,

RANK() OVER (ORDER BY st.ReservationCount DESC) AS PreferenceRank
```

`SUM(...) OVER ()` sums across all room types, while `NULLIF(..., 0)` prevents division by zero on an empty database.

### 6.2 Snapshot Results (190 Non-Cancelled Reservations)

Across all 12 columns returned by `vw_MostPreferredRoomTypes`, the demonstration snapshot produces:

- **Double — Rank 1:** `64` rooms | **98 reservations (51.58%)** | `563` nights | TRY `1,887,250` total revenue | most preferred room `317` (tie broken by lowest room number)
- **Single — Rank 2:** `34` rooms | **57 reservations (30.00%)** | `319` nights | TRY `640,250` total revenue
- **Suite — Rank 3:** `22` rooms | **35 reservations (18.42%)** | `207` nights | TRY `1,376,000` total revenue

Comparing Reports 2 and 3 highlights why capacity matters: Single leads the three-day occupancy percentage (`82.35%`) because only 34 rooms need to be filled (`84/102`), whereas Double accounts for over half of total bookings (`98/190`) and the largest revenue share across the dataset because it has 64 rooms.

> **Live Screenshot Note (Figure 4 — Report 3 in `ReportsForm`):** Select `3 - Most preferred room types` (all filter inputs should become disabled) and click **Get Report**. Capture the table showing `Double`, `Single`, and `Suite` ordered by `PreferenceRank, RoomType`, including `MostPreferredRoomNumber` (scroll right if needed or show in export).

---

## 7. Report 4: Payment Status by Reservation (`vw_PaymentStatusReservations`)

Check-in status (`Reserved` / `CheckedIn` / `Completed`) and billing status are tracked separately. A guest may already be checked in without settling the bill, or a future guest may have paid a deposit in advance. `vw_PaymentStatusReservations` provides one row per non-cancelled reservation with computed paid, pending, and remaining amounts.

### 7.1 Balance Calculation and Ordering

Inside `vw_PaymentStatusReservations` (`06_reports.sql`), a `CROSS APPLY` subquery scans `Payments` rows where `Status <> N'Cancelled'` for each `ReservationId`, summing `Completed` and `Pending` payments separately alongside `PaymentCount` and `LastPaymentDate`:

```sql
ISNULL(SUM(CASE WHEN p.Status = N'Completed' THEN p.Amount ELSE 0 END), 0) AS PaidAmount,
ISNULL(SUM(CASE WHEN p.Status = N'Pending'   THEN p.Amount ELSE 0 END), 0) AS PendingPaymentAmount,
...
CASE WHEN pay.PaidAmount >= r.TotalAmount
     THEN N'Completed'
     ELSE N'Pending'
END AS PaymentStatus
```

`RemainingAmount` is floored at `0`. `ReportService.GetPaymentStatusReservations()` orders rows so `PaymentStatus = N'Pending'` appears at the top (`CASE PaymentStatus WHEN N'Pending' THEN 0 ELSE 1 END, CheckInDate, ReservationId`), letting staff review unpaid bookings first.

### 7.2 Snapshot Baseline and Worked Payment Progression

In the demonstration snapshot, all **190** non-cancelled bookings have `PaymentStatus = Pending`, with unpaid balances totaling **TRY 3,903,500**. The earliest unpaid rows returned by the view include:

- Reservation `1012` — Nisa Erdem, Room `302`, Check-in `2026-12-21`, Total TRY `21,000`, Paid `0`, Remaining TRY `21,000`, `Pending`
- Reservation `1016` — İrem Tekin, Room `304`, Check-in `2026-12-21`, Total TRY `45,500`, Paid `0`, Remaining TRY `45,500`, `Pending`
- Reservation `1020` — Beril Sarı, Room `323`, Check-in `2026-12-21`, Total TRY `43,750`, Paid `0`, Remaining TRY `43,750`, `Pending`

A reservation can show `PaymentStatus = Pending` even when `PendingPaymentAmount = 0`: the first column reports whether the booking balance is settled, while the second reports whether a pending payment record exists.

**Table 5. Expected payment progression for booking 1009 (TRY 6,000)**

| Case | Completed | Pending | Balance | `PaymentStatus` | Verification status |
|---|---:|---:|---:|---|---|
| No payment entry | 0 | 0 | 6,000 | `Pending` | Verified on snapshot |
| Partial payment | 2,000 | 0 | 4,000 | `Pending` | Worked example — To be verified in live test |
| Transfer requested | 2,000 | 4,000 | 4,000 | `Pending` | Worked example — To be verified in live test |
| Transfer completed | 6,000 | 0 | 0 | `Completed` | Worked example — To be verified in live test |

Note that requesting a TRY `4,000` bank transfer (`Status = 'Pending'`) increases `PendingPaymentAmount` without reducing `RemainingAmount`; only a `Completed` payment lowers the balance and flips `PaymentStatus` to `Completed`.

> **Live Screenshot Note (Figure 5 — Report 4 in `ReportsForm`):** Select `4 - Reservations by payment status` and click **Get Report**. Capture the initial `Pending` rows (including bookings `1012`, `1016`, `1020`). During live testing, insert the payments from Table 5 on a test booking and capture a second screenshot confirming `RemainingAmount` drops to `0.00` and `PaymentStatus` switches to `Completed`.

---

## 8. Report 5: Daily Arrivals and Departures (`vw_DailyCheckInOutList`)

At shift start, reception needs a list of today's arrivals and departures along with each task's completion status and any balance still owed. `vw_DailyCheckInOutList` filters on the SQL Server host date (`CAST(SYSDATETIME() AS DATE)`) and combines two `SELECT` statements with `UNION ALL`.

### 8.1 Movement Status Rules and Room 310 Turnover

```sql
-- Check-in branch (MovementStatus: Reserved -> Waiting, CheckedIn -> Done)
WHERE r.CheckInDate = CAST(SYSDATETIME() AS DATE)
  AND r.Status IN (N'Reserved', N'CheckedIn')

-- Check-out branch (MovementStatus: CheckedIn -> Waiting, Completed -> Done)
WHERE r.CheckOutDate = CAST(SYSDATETIME() AS DATE)
  AND r.Status IN (N'CheckedIn', N'Completed')
```

Each branch uses `CROSS APPLY` to calculate `RemainingAmount` from `Completed` payments. In `ReportService.GetDailyCheckInOutList()`, rows are ordered by `MovementType, MovementStatus DESC, RoomNumber`. Sorting `MovementStatus` descending places `Waiting` ahead of `Done` alphabetically so unfinished front-desk tasks appear at the top of each group.

For the 25 December 2026 reference day, the first three arrivals are:

- Reservation `1003` — Sarp Ekinci, Room `307` (Single, 3 nights), `Check-in / Waiting`, Remaining TRY `6,000`
- Reservation `1007` — Funda Demirtaş, Room `308` (Single, 3 nights), `Check-in / Waiting`, Remaining TRY `6,000`
- Reservation `1005` — Manon Petit, Room `309` (Single, 3 nights), `Check-in / Waiting`, Remaining TRY `6,000`

Because the two branches are combined with `UNION ALL` rather than grouped by room number, room `310` produces **two separate rows** on 25 December: reservation `1191` (Murat Günay, `Check-out`) and reservation `1009` (Esra Bulut, `Check-in`).

### 8.2 Why Eight Departures Are Missing on 28 December

Evaluating the view's exact status predicates across four dates in the saved snapshot produces Table 6:

**Table 6. Planned movements vs. view-eligible rows under saved statuses (25–30 December 2026)**

| Date in 2026 | Due in | Due out | View in | View out |
|---|---:|---:|---:|---:|
| 25 December | 8 | 8 | 8 | 8 |
| 28 December | 26 | 26 | 26 | **18** |
| 29 December | 32 | 32 | 32 | 32 |
| 30 December | 28 | 28 | 28 | 28 |

On 28 December, 26 guests are scheduled to depart, yet the view returns only **18**. The 8 missing departures are the 8 guests who arrived on 25 December (including reservation `1009` in room `310`): in the saved snapshot their status is still `Reserved`, whereas the check-out branch only accepts `CheckedIn` or `Completed`. During live operation this prevents listing a guest for checkout before they have been checked in. For a live demonstration, earlier arrivals must be checked in first, and the SQL Server date must match the test date because the view always evaluates `SYSDATETIME()`.

> **Live Screenshot Note (Figure 6 — Report 5 in `ReportsForm`):** On a live SQL Server instance with reservations scheduled for the current server date (including a same-room turnover pair and a mix of `Reserved`/`CheckedIn` rows), select `5 - Today's check-ins and check-outs` and click **Get Report**. Capture `Waiting` rows appearing before `Done` and both rows for the turnover room.

---

## 9. Exporting the Displayed Report (`ReportExportService.cs`)

To satisfy Course Item 4d, `ReportsForm` exports the `DataTable` instances already bound to the grids rather than re-running SQL queries. That guarantees the exported file matches what the user saw on screen, even if another user edits the database before `SaveFileDialog` is confirmed.

### 9.1 Collecting Sections and Handling Guards

When any export button (`Excel'e Aktar (XLSX)`, `PDF'e Aktar`, or `Word'e Aktar (DOC)`) is clicked, `ReportsForm.ExportReport`:

1. Verifies `UserSession.CanRead`.
2. Calls `CollectDisplayedSections()`: adds `gridResult.DataSource` if it contains rows, and for Report 2 adds `gridDetail.DataSource` as a second section. Section titles passed into the exporter are `"Genel Özet"` and `"Oda Tiplerine Göre Kırılım"` for Report 2, or the selected `ComboBox` label for single-grid reports.
3. Shows a `MessageBoxIcon.Warning` alert if no rows are loaded (forcing the user to click **Get Report** first).
4. Opens `SaveFileDialog` (`AddExtension = true`) with a report-specific default filename from `BuildDefaultFileName()` (e.g., `OccupancyAndRevenue_20261230.xlsx`, `ReservationHistory_20261225.pdf`).
5. Invokes the selected `ReportExportService` method, catches errors with `MessageBoxIcon.Error`, and displays the saved file path on success.

**Table 7. Output formats implemented by `ReportExportService.cs`**

| Format | Library / Approach | Layout & Formatting Details |
|---|---|---|
| Excel (`.xlsx`) | `ClosedXML` (`0.105.1`) | One worksheet per section; `BuildUniqueSheetName()` strips invalid chars (`: \ / ? * [ ]`), caps names at 31 chars, and appends `_2`, `_3` on collision. Adds title + timestamp header, `TableStyleMedium2`, `#,##0.00` decimals (right-aligned), `yyyy-MM-dd` / `yyyy-MM-dd HH:mm` dates, and `AdjustToContents()`. |
| PDF (`.pdf`) | `QuestPDF` (`2025.7.2`, `LicenseType.Community`) | A4 landscape (`Margin(20)`), `Segoe UI` font (Turkish character support), adaptive table font size (`6.5pt` for > 14 cols, `7.5pt` for > 10, `8.5pt` for > 6, `9.5pt` otherwise), weighted relative column widths (`GetColumnWeight`), `tr-TR` numeric formatting, alternating row shading (`#F5F7FA`), and `Sayfa X / Y` footer. |
| Word (`.doc`) | HTML 4.0 + Office/Word XML + UTF-8 BOM | No extra NuGet dependency. Uses `@page Section1` (29.7 × 21.0 cm landscape), `WebUtility.HtmlEncode` on all titles/cells, `<meta charset="utf-8" />`, and `new UTF8Encoding(true)` (UTF-8 BOM) so Microsoft Word opens Turkish characters without mojibake. |

### 9.2 Export Verification Checklist

- [x] **Isolated `.xlsx` generation (Report 2 sample data):** Reopening the generated workbook confirmed two worksheets (`Genel Özet` and `Oda Tiplerine Göre Kırılım`), `288` booked nights out of `360`, and the `Single`, `Suite`, and `Double` detail rows.
- [x] **Isolated `.doc` generation (Report 2 sample data):** Inspecting the generated HTML confirmed two tables containing `288` and the Double-room charge of TRY `501,000`.
- [ ] **Permission guard (`CanRead = false`):** Log in as a user without read permission and confirm all three export buttons are disabled. *(To be verified in live test)*
- [ ] **Empty-grid warning:** Open `ReportsForm`, select any report without clicking **Get Report**, click an export button, and confirm `MessageBoxIcon.Warning` appears without opening `SaveFileDialog`. *(To be verified in live test)*
- [ ] **`SaveFileDialog` behavior:** Verify default filenames (`<ReportPrefix>_yyyyMMdd`), extension filters (`.xlsx`, `.pdf`, `.doc`), directory creation via `EnsureDirectoryExists()`, and clean abort on **Cancel**. *(To be verified in live test)*
- [ ] **Desktop Excel visual check:** Open exported `.xlsx` files in Microsoft Excel; verify Turkish characters, `#,##0.00` alignment, date formatting, column widths, and Excel table styling for both single-sheet and two-sheet reports. *(To be verified in live test)*
- [ ] **Desktop Word visual check:** Open exported `.doc` files in Microsoft Word; verify landscape page orientation, borders, shading, numeric right-alignment, and Turkish characters (`ş`, `ğ`, `ı`, `İ`, `ö`, `ü`, `ç`). *(To be verified in live test)*
- [ ] **QuestPDF `.pdf` generation & visual check:** Export Report 2 (dual table), Report 1 (19 columns), and Report 5 (19 columns); verify `6.5pt` column fitting without clipping, `Sayfa X / Y` pagination footer, and Turkish characters in a desktop PDF viewer. *(To be verified in live test)*

> **Live Screenshot Notes (Figures 7–8 — Export Outputs, Item 4d & Item 9):**
> - **Figure 7:** Capture the export confirmation `MessageBox` alongside the Report 2 `.xlsx` file opened in Microsoft Excel showing both worksheet tabs (`Genel Özet` and `Oda Tiplerine Göre Kırılım`).
> - **Figure 8:** Capture a side-by-side (or consecutive) view of the QuestPDF `.pdf` landscape page and the `.doc` file opened in Microsoft Word.

---

## 10. Live Verification Plan, Integration Prerequisites, and Conclusion

### 10.1 Integration Prerequisites (Before Live Testing & DVD Packaging)

The reporting files live on the `rahman` branch (`commit 49fc91a`) without modifying other team members' files. Before running live tests against the full WinForms app and burning the submission DVD (Course Item 9):

1. **Merge reporting files** with the team integration branch (`ibrahim` / `main`): `Database_Scripts/06_reports.sql`, `App_Source/HotelReservation/ReportsForm.cs`, `ReportService.cs`, and `ReportExportService.cs`.
2. **Add `QuestPDF` to `App_Source/HotelReservation/HotelReservation.csproj`:** `Microsoft.Data.SqlClient` (`5.2.2`) and `ClosedXML` (`0.105.1`) are already present on `ibrahim`. Add:
   ```xml
   <PackageReference Include="QuestPDF" Version="2025.7.2" />
   ```
3. **Wire the `Reports` button in `App_Source/HotelReservation/MainForm.cs`:** Increase form height to `Size = new Size(500, 380);`, add `btnReports` at `(30, 280)` with `Enabled = UserSession.CanRead`, and open `new ReportsForm().ShowDialog(this)` in `ReportsButton_Click`.
4. **Execute database scripts in order:** `01_schema.sql` → `04_rooms_reservations.sql` → `05_customers_archive_import.sql` → `06_reports.sql` (re-runnable via `CREATE OR ALTER`).
5. **Confirm connection string:** Ensure SQL Server is reachable at `localhost` with `HotelReservationDb` (Windows Authentication) or set the `HOTEL_DB_CONNECTION` environment variable.

### 10.2 Reproducible Live Verification Checklist

**Table 8. Live verification checks for SQL Server and WinForms**

| Check | Test Steps (WinForms & SSMS) | Expected Result | Status |
|---|---|---|---|
| 1. Customer search | Run Report 1 with `Esra`, then `Bulut`, then `Esra` + `Bulut`, then blank; also run `EXEC sp_SearchReservationsByCustomer @FullName = N'Esra Bulut'` in SSMS and test literal inputs containing `%`, `_`, or `[`. | Counts match Table 2 (`3`, `2`, `1` = booking `1009`, `190` blank). Special characters are treated literally rather than matching all rows. | Snapshot verified; live SQL check: **To be verified in live test** |
| 2. Occupancy & revenue | Run Report 2 in WinForms and `EXEC sp_GetOccupancyAndRevenueReport '2026-12-28', '2026-12-30'` in SSMS. | Two result sets returned; Summary shows `DayCount = 3`, `TotalRooms = 120`, `AvailableRoomNights = 360`, `OccupiedRoomNights = 288`, `OccupancyRatePercent = 80.00`, `RoomRevenue = 1,024,500.00`; breakdown matches Table 4. | Snapshot verified; live SQL check: **To be verified in live test** |
| 3. Invalid dates | Set `End date < Start date` in `ReportsForm`; run `sp_GetOccupancyAndRevenueReport` in SSMS with `NULL` and reversed dates. | UI blocks the call with a message box; SSMS raises `RAISERROR` (`End date cannot be earlier than start date.` / `Start date and end date are required.`). | Logic verified in code; **To be verified in live test** |
| 4. Room preferences | Run Report 3 in `ReportsForm` and `SELECT * FROM vw_MostPreferredRoomTypes ORDER BY PreferenceRank, RoomType` in SSMS. | Double ranks first (`98` bookings, `51.58%`, room `317`); Single `57` (`30.00%`); Suite `35` (`18.42%`). | Snapshot verified; live SQL check: **To be verified in live test** |
| 5. Payment balance | Inspect booking `1009` (TRY `6,000`) in Report 4; on a separate test booking (or after backing up), insert `Completed` `2,000`, `Pending` `4,000`, then update the `4,000` row to `Completed`. | Balance moves `6,000 → 4,000 → 4,000 → 0`; `PaymentStatus` flips from `Pending` to `Completed` only when `PaidAmount >= TotalAmount`. | Snapshot baseline verified; live payment updates: **To be verified in live test** |
| 6. Daily list | Compare `CAST(SYSDATETIME() AS DATE)` and reservation statuses against `vw_DailyCheckInOutList` and Report 5. Check a same-day turnover room and verify a `Reserved` guest appears in `Check-out` only after check-in. | Only eligible rows appear; `Waiting` rows precede `Done`; turnover rooms show both `Check-out` and `Check-in` rows. | Logic verified on snapshot; **To be verified in live test** |
| 7. Role permissions | Log in with a user where `CanRead = 0` and verify `Reports` access. | `MainForm` button, `Get Report`, and export buttons are disabled; direct open shows permission denied. | Logic verified in code; **To be verified in live test** |
| 8. Multi-format exports | Export Report 2 (`.xlsx`, `.doc`, `.pdf`) and Report 1/5 (`.pdf`) via `SaveFileDialog`. Open each file in Excel, Word, and a PDF viewer. | Dual sections agree with grids (`288/360`, `501,000`), wide 19-column PDF fits in landscape with `Sayfa X / Y`, and Turkish characters render properly in all formats. | Isolated `.xlsx`/`.doc` generation verified; UI dialog, QuestPDF, and desktop apps: **To be verified in live test** |

### 10.3 Conclusion and DVD Submission Readiness (Item 9)

Tracing room `310` through consecutive reservations captures the core design of this module: checkout dates cannot count as extra occupied nights, same-room turnovers cannot be collapsed into one row, `APPLY` subqueries prevent payment join fan-out, and pending transfer requests cannot be treated as collected revenue. Separating those rules across two stored procedures and three views keeps each report focused and consistent with the underlying schema.

**Files delivered by this module:**
- `Database_Scripts/06_reports.sql`
- `App_Source/HotelReservation/ReportsForm.cs`
- `App_Source/HotelReservation/ReportService.cs`
- `App_Source/HotelReservation/ReportExportService.cs`
- `Docs/Rahman_Reporting_Module_Final.md` (ready for Word/PDF export after inserting Figures 1–8)

Before final DVD packaging, the team still needs to complete the integration steps in Section 10.1, execute Table 8 against a live SQL Server instance, replace the screenshot notes (Figures 1–8) with actual captures, and include the populated `HotelReservationDb.bak` backup alongside the source code and SQL scripts.

---

## References

1. Düzce University, *SQL Server Project Details Document*, 2026, Items 4c, 4d, and 9.
2. Hotel Reservation System, `Database_Scripts/06_reports.sql`, `rahman` branch, commit `49fc91a`.
3. Hotel Reservation System, `App_Source/HotelReservation/ReportsForm.cs`, `ReportService.cs`, and `ReportExportService.cs`, `rahman` branch, commit `49fc91a`.
4. Hotel Reservation System, `Database_Scripts/01_schema.sql`, `App_Source/HotelReservation/Db.cs`, `MainForm.cs`, and `HotelReservation.csproj`, team integration branches (`ibrahim` / `arda` / `berat`).
5. Project demonstration dataset snapshot (350 customers, 120 rooms, 190 non-cancelled reservations; 25 December 2026 reference day and 28–30 December 2026 test window).

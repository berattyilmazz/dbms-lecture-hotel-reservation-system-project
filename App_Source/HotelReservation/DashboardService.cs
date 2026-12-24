using Microsoft.Data.SqlClient;

namespace HotelReservation;

internal sealed record DailyOverview(DateTime Day, int Free, int Occupied, List<DeskVisit> Visits);
internal sealed record DeskVisit(string Guest, string Room, string Movement, string Status, DateTime CheckIn, DateTime CheckOut);

internal static class DashboardService
{
    // Use the same half-open date range as sp_GetAvailableRooms.
    private const string Query = """
        DECLARE @today date = CONVERT(date, GETDATE());
        SELECT @today,
          (SELECT COUNT(*) FROM dbo.Rooms AS rm
           WHERE rm.Status <> N'Maintenance'
             AND NOT EXISTS (SELECT 1 FROM dbo.Reservations AS r
                 WHERE r.RoomId = rm.RoomId
                   AND r.Status IN (N'Reserved', N'CheckedIn')
                   AND r.CheckInDate < DATEADD(day, 1, @today)
                   AND r.CheckOutDate > @today)),
          (SELECT COUNT(DISTINCT RoomId) FROM dbo.Reservations WHERE Status = N'CheckedIn');

        SELECT CONCAT(c.FirstName, N' ', c.LastName), rm.RoomNumber,
               CASE WHEN r.CheckInDate = @today THEN N'Arrival' ELSE N'Departure' END,
               CASE r.Status WHEN N'CheckedIn' THEN N'Checked in'
                             WHEN N'Completed' THEN N'Completed' ELSE N'Reserved' END,
               r.CheckInDate, r.CheckOutDate
        FROM dbo.Reservations AS r
        JOIN dbo.Customers AS c ON c.CustomerId = r.CustomerId
        JOIN dbo.Rooms AS rm ON rm.RoomId = r.RoomId
        WHERE r.Status <> N'Cancelled'
          AND (r.CheckInDate = @today OR r.CheckOutDate = @today)
        ORDER BY CASE WHEN r.CheckInDate = @today THEN 0 ELSE 1 END, rm.RoomNumber, r.ReservationId;
        """;

    internal static async Task<DailyOverview> LoadAsync(CancellationToken token)
    {
        if (!UserSession.CanRead) throw new UnauthorizedAccessException();
        using var connection = new SqlConnection(Db.ConnectionString);
        await connection.OpenAsync(token).ConfigureAwait(false);
        using var command = new SqlCommand(Query, connection) { CommandTimeout = 12 };
        using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        if (!await reader.ReadAsync(token).ConfigureAwait(false)) throw new InvalidOperationException();
        var day = reader.GetDateTime(0);
        int free = reader.GetInt32(1), occupied = reader.GetInt32(2);
        if (!await reader.NextResultAsync(token).ConfigureAwait(false)) throw new InvalidOperationException();
        var visits = new List<DeskVisit>();
        while (await reader.ReadAsync(token).ConfigureAwait(false))
            visits.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetDateTime(4), reader.GetDateTime(5)));
        return new(day, free, occupied, visits);
    }
}

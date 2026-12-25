-- Otel Rezervasyon Sistemi
-- Raporlar: rapor stored procedure'leri ve view'lar
--
-- Önce 01_schema.sql ve 04_rooms_reservations.sql çalıştırılmış olmalı.
-- Bu dosya tekrar çalıştırılabilir (CREATE OR ALTER kullanıyor).
--
-- İçerik:
--   1) sp_SearchReservationsByCustomer  -> Müşteri adına göre rezervasyon geçmişi
--   2) sp_GetOccupancyAndRevenueReport  -> Tarih aralığında doluluk oranı ve ciro
--   3) vw_MostPreferredRoomTypes        -> En çok tercih edilen oda tipleri
--   4) vw_PaymentStatusReservations     -> Ödemesi bekleyen / tamamlanan rezervasyonlar
--   5) vw_DailyCheckInOutList           -> Bugün giriş / çıkış yapacak müşteriler

USE HotelReservationDb;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


-- =====================================================
-- RAPOR 1: Müşteriye göre rezervasyon geçmişi
-- =====================================================
-- Parametrelerin hepsi isteğe bağlıdır (NULL olabilir).
--   @FirstName : Müşterinin adı (içinde geçen kısım yeterli)
--   @LastName  : Müşterinin soyadı (içinde geçen kısım yeterli)
--   @FullName  : Ad + Soyad birlikte, örn. N'Ahmet Yılmaz'
-- Birden fazla parametre verilirse hepsine uyan kayıtlar gelir.
-- Hiçbir parametre verilmezse tüm rezervasyon geçmişi listelenir.
-- Örnekler:
--   EXEC sp_SearchReservationsByCustomer @FirstName = N'Ahmet';
--   EXEC sp_SearchReservationsByCustomer @LastName  = N'Yılmaz';
--   EXEC sp_SearchReservationsByCustomer @FullName  = N'Ahmet Yılmaz';
CREATE OR ALTER PROCEDURE sp_SearchReservationsByCustomer
    @FirstName NVARCHAR(100) = NULL,
    @LastName  NVARCHAR(100) = NULL,
    @FullName  NVARCHAR(201) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Baştaki ve sondaki boşlukları sil, boş metinleri NULL yap.
    SET @FirstName = NULLIF(LTRIM(RTRIM(@FirstName)), N'');
    SET @LastName  = NULLIF(LTRIM(RTRIM(@LastName)), N'');
    SET @FullName  = NULLIF(LTRIM(RTRIM(@FullName)), N'');

    SELECT
        r.ReservationId,
        c.CustomerId,
        c.FirstName,
        c.LastName,
        c.FirstName + N' ' + c.LastName AS CustomerName,
        c.NationalId,
        c.PassportNo,
        c.Phone,
        c.Email,
        ro.RoomNumber,
        t.Name AS RoomType,
        r.CheckInDate,
        r.CheckOutDate,
        DATEDIFF(DAY, r.CheckInDate, r.CheckOutDate) AS Nights,
        r.TotalAmount,
        pay.PaidAmount,
        CASE WHEN r.TotalAmount - pay.PaidAmount > 0
             THEN r.TotalAmount - pay.PaidAmount
             ELSE 0
        END AS RemainingAmount,
        r.Status AS ReservationStatus,
        r.CreatedAt
    FROM Reservations r
    INNER JOIN Customers c  ON c.CustomerId  = r.CustomerId
    INNER JOIN Rooms ro     ON ro.RoomId     = r.RoomId
    INNER JOIN RoomTypes t  ON t.RoomTypeId  = ro.RoomTypeId
    -- Rezervasyon için tamamlanmış ödemelerin toplamı.
    OUTER APPLY (SELECT ISNULL(SUM(p.Amount), 0) AS PaidAmount
                 FROM Payments p
                 WHERE p.ReservationId = r.ReservationId
                   AND p.Status = N'Completed') pay
    WHERE (@FirstName IS NULL OR c.FirstName LIKE N'%' + @FirstName + N'%')
      AND (@LastName  IS NULL OR c.LastName  LIKE N'%' + @LastName  + N'%')
      AND (@FullName  IS NULL OR (c.FirstName + N' ' + c.LastName) LIKE N'%' + @FullName + N'%')
    ORDER BY c.LastName, c.FirstName, r.CheckInDate DESC
    -- Parametreler her çağrıda değiştiği için her seferinde
    -- en uygun planın oluşturulmasını sağlar.
    OPTION (RECOMPILE);
END
GO


-- =====================================================
-- RAPOR 2: Tarih aralığında doluluk oranı ve ciro
-- =====================================================
-- Tarih aralığı iki ucu da dahil olacak şekilde ele alınır.
-- Örneğin 2026-12-01 ile 2026-12-31 arası = 31 gece.
--
-- Doluluk oranı = Dolu oda-gece / (Toplam oda x Gün sayısı) x 100
--   * İptal (Cancelled) rezervasyonlar hesaba katılmaz.
--   * Aralığın dışına taşan rezervasyonların sadece aralık
--     içinde kalan geceleri sayılır.
--
-- Ciro:
--   RoomRevenue      : Rezervasyon ücretinin, aralığa düşen gecelere
--                      oranlanmış kısmı (konaklama geliri).
--   CollectedRevenue : Aralıkta tahsil edilen (Completed) ödemeler.
--   PendingPayments  : Aralıkta kaydı açılmış, bekleyen (Pending) ödemeler.
--
-- İki sonuç kümesi döner:
--   1) Genel özet   2) Oda tiplerine göre kırılım
-- Örnek:
--   EXEC sp_GetOccupancyAndRevenueReport '2026-12-01', '2026-12-31';
CREATE OR ALTER PROCEDURE sp_GetOccupancyAndRevenueReport
    @StartDate DATE,
    @EndDate   DATE
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL
    BEGIN
        RAISERROR('Start date and end date are required.', 16, 1);
        RETURN;
    END

    IF @EndDate < @StartDate
    BEGIN
        RAISERROR('End date cannot be earlier than start date.', 16, 1);
        RETURN;
    END

    -- Bitiş gününü dahil etmek için aralığın sonunu bir gün ileri alıyoruz.
    -- (CheckOutDate gibi "hariç" bir sınır olarak kullanılır.)
    DECLARE @PeriodEnd  DATE = DATEADD(DAY, 1, @EndDate);
    DECLARE @DayCount   INT  = DATEDIFF(DAY, @StartDate, @PeriodEnd);
    DECLARE @TotalRooms INT  = (SELECT COUNT(*) FROM Rooms);

    -- Aralıkla çakışan rezervasyonlar ve aralık içindeki gece sayıları.
    -- Çakışma: rezervasyon aralık bitmeden başlıyor ve aralık başladıktan sonra bitiyor.
    SELECT
        r.ReservationId,
        r.RoomId,
        r.TotalAmount,
        DATEDIFF(DAY, r.CheckInDate, r.CheckOutDate) AS TotalNights,
        DATEDIFF(DAY,
                 CASE WHEN r.CheckInDate  > @StartDate THEN r.CheckInDate  ELSE @StartDate END,
                 CASE WHEN r.CheckOutDate < @PeriodEnd THEN r.CheckOutDate ELSE @PeriodEnd END
        ) AS NightsInPeriod
    INTO #PeriodReservations
    FROM Reservations r
    WHERE r.Status <> N'Cancelled'
      AND r.CheckInDate  < @PeriodEnd
      AND r.CheckOutDate > @StartDate;

    -- 1) GENEL ÖZET
    SELECT
        @StartDate                     AS StartDate,
        @EndDate                       AS EndDate,
        @DayCount                      AS DayCount,
        @TotalRooms                    AS TotalRooms,
        @TotalRooms * @DayCount        AS AvailableRoomNights,
        ISNULL(SUM(pr.NightsInPeriod), 0) AS OccupiedRoomNights,
        CAST(ISNULL(100.0 * SUM(pr.NightsInPeriod)
                    / NULLIF(@TotalRooms * @DayCount, 0), 0)
             AS DECIMAL(5,2))          AS OccupancyRatePercent,
        COUNT(pr.ReservationId)        AS ReservationCount,
        CAST(ISNULL(SUM(pr.TotalAmount * pr.NightsInPeriod / pr.TotalNights), 0)
             AS DECIMAL(14,2))         AS RoomRevenue,
        (SELECT ISNULL(SUM(p.Amount), 0)
         FROM Payments p
         WHERE p.Status = N'Completed'
           AND p.PaymentDate >= @StartDate
           AND p.PaymentDate <  @PeriodEnd) AS CollectedRevenue,
        (SELECT ISNULL(SUM(p.Amount), 0)
         FROM Payments p
         WHERE p.Status = N'Pending'
           AND p.PaymentDate >= @StartDate
           AND p.PaymentDate <  @PeriodEnd) AS PendingPayments
    FROM #PeriodReservations pr;

    -- 2) ODA TİPLERİNE GÖRE KIRILIM
    SELECT
        t.RoomTypeId,
        t.Name AS RoomType,
        COUNT(DISTINCT ro.RoomId)             AS RoomCount,
        COUNT(DISTINCT ro.RoomId) * @DayCount AS AvailableRoomNights,
        ISNULL(SUM(pr.NightsInPeriod), 0)     AS OccupiedRoomNights,
        CAST(ISNULL(100.0 * SUM(pr.NightsInPeriod)
                    / NULLIF(COUNT(DISTINCT ro.RoomId) * @DayCount, 0), 0)
             AS DECIMAL(5,2))                 AS OccupancyRatePercent,
        COUNT(pr.ReservationId)               AS ReservationCount,
        CAST(ISNULL(SUM(pr.TotalAmount * pr.NightsInPeriod / pr.TotalNights), 0)
             AS DECIMAL(14,2))                AS RoomRevenue
    FROM RoomTypes t
    LEFT JOIN Rooms ro               ON ro.RoomTypeId = t.RoomTypeId
    LEFT JOIN #PeriodReservations pr ON pr.RoomId     = ro.RoomId
    GROUP BY t.RoomTypeId, t.Name
    ORDER BY OccupancyRatePercent DESC, RoomRevenue DESC;

    DROP TABLE #PeriodReservations;
END
GO


-- =====================================================
-- RAPOR 3: En çok tercih edilen oda tipleri
-- =====================================================
-- Her oda tipi için rezervasyon sayısı, toplam gece, toplam gelir
-- ve o tipte en çok rezerve edilen oda gösterilir.
-- İptal (Cancelled) rezervasyonlar sayılmaz.
--
-- View içinde ORDER BY kullanılamadığı için sıralamayı
-- PreferenceRank sütunu ile veriyoruz.
-- Örnek:
--   SELECT * FROM vw_MostPreferredRoomTypes ORDER BY PreferenceRank;
CREATE OR ALTER VIEW vw_MostPreferredRoomTypes
AS
SELECT
    t.RoomTypeId,
    t.Name AS RoomType,
    t.Capacity,
    t.BasePrice,
    rc.RoomCount,
    st.ReservationCount,
    ISNULL(st.TotalNights, 0)  AS TotalNights,
    ISNULL(st.TotalRevenue, 0) AS TotalRevenue,

    -- Tüm rezervasyonlar içindeki payı (yüzde).
    CAST(ISNULL(100.0 * st.ReservationCount
                / NULLIF(SUM(st.ReservationCount) OVER (), 0), 0)
         AS DECIMAL(5,2)) AS ReservationSharePercent,

    -- Bu tipte en çok rezerve edilen oda.
    topRoom.RoomNumber AS MostPreferredRoomNumber,
    ISNULL(topRoom.ReservationCount, 0) AS MostPreferredRoomReservationCount,

    -- 1 = en çok tercih edilen oda tipi.
    RANK() OVER (ORDER BY st.ReservationCount DESC) AS PreferenceRank
FROM RoomTypes t

-- Bu tipteki oda sayısı.
CROSS APPLY (SELECT COUNT(*) AS RoomCount
             FROM Rooms ro
             WHERE ro.RoomTypeId = t.RoomTypeId) rc

-- Bu tipteki rezervasyon istatistikleri.
CROSS APPLY (SELECT COUNT(*) AS ReservationCount,
                    SUM(DATEDIFF(DAY, r.CheckInDate, r.CheckOutDate)) AS TotalNights,
                    SUM(r.TotalAmount) AS TotalRevenue
             FROM Reservations r
             INNER JOIN Rooms ro ON ro.RoomId = r.RoomId
             WHERE ro.RoomTypeId = t.RoomTypeId
               AND r.Status <> N'Cancelled') st

-- Bu tipte en çok rezervasyon alan oda (eşitlikte oda numarası küçük olan).
OUTER APPLY (SELECT TOP (1)
                    ro.RoomNumber,
                    COUNT(*) AS ReservationCount
             FROM Reservations r
             INNER JOIN Rooms ro ON ro.RoomId = r.RoomId
             WHERE ro.RoomTypeId = t.RoomTypeId
               AND r.Status <> N'Cancelled'
             GROUP BY ro.RoomId, ro.RoomNumber
             ORDER BY COUNT(*) DESC, ro.RoomNumber) topRoom;
GO


-- =====================================================
-- RAPOR 4: Ödeme durumuna göre rezervasyonlar
-- =====================================================
-- Her rezervasyon için ödenen, bekleyen ve kalan tutar gösterilir.
--   PaymentStatus = N'Completed' : Ödenen tutar rezervasyon ücretini karşılıyor.
--   PaymentStatus = N'Pending'   : Ödemesi henüz tamamlanmamış (kısmi ödeme dahil).
-- İptal (Cancelled) rezervasyonlar listelenmez.
-- Örnekler:
--   SELECT * FROM vw_PaymentStatusReservations WHERE PaymentStatus = N'Pending';
--   SELECT * FROM vw_PaymentStatusReservations WHERE PaymentStatus = N'Completed';
CREATE OR ALTER VIEW vw_PaymentStatusReservations
AS
SELECT
    r.ReservationId,
    c.CustomerId,
    c.FirstName + N' ' + c.LastName AS CustomerName,
    c.Phone,
    c.Email,
    ro.RoomNumber,
    t.Name AS RoomType,
    r.CheckInDate,
    r.CheckOutDate,
    r.Status AS ReservationStatus,
    r.TotalAmount,
    pay.PaidAmount,
    pay.PendingPaymentAmount,
    CASE WHEN r.TotalAmount - pay.PaidAmount > 0
         THEN r.TotalAmount - pay.PaidAmount
         ELSE 0
    END AS RemainingAmount,
    pay.PaymentCount,
    pay.LastPaymentDate,
    CASE WHEN pay.PaidAmount >= r.TotalAmount
         THEN N'Completed'
         ELSE N'Pending'
    END AS PaymentStatus
FROM Reservations r
INNER JOIN Customers c ON c.CustomerId = r.CustomerId
INNER JOIN Rooms ro    ON ro.RoomId    = r.RoomId
INNER JOIN RoomTypes t ON t.RoomTypeId = ro.RoomTypeId
-- Rezervasyona ait ödemelerin özeti. İptal edilen ödemeler sayılmaz.
CROSS APPLY (SELECT
                 ISNULL(SUM(CASE WHEN p.Status = N'Completed' THEN p.Amount ELSE 0 END), 0) AS PaidAmount,
                 ISNULL(SUM(CASE WHEN p.Status = N'Pending'   THEN p.Amount ELSE 0 END), 0) AS PendingPaymentAmount,
                 COUNT(p.PaymentId) AS PaymentCount,
                 MAX(p.PaymentDate) AS LastPaymentDate
             FROM Payments p
             WHERE p.ReservationId = r.ReservationId
               AND p.Status <> N'Cancelled') pay
WHERE r.Status <> N'Cancelled';
GO


-- =====================================================
-- RAPOR 5: Günlük check-in / check-out listesi
-- =====================================================
-- Bugün (sunucu tarihi) giriş veya çıkış yapacak müşteriler.
--   MovementType   : N'Check-in' ya da N'Check-out'
--   MovementStatus : N'Waiting' (henüz yapılmadı) ya da N'Done' (yapıldı)
--
-- Check-in : Giriş tarihi bugün olan, Reserved veya CheckedIn rezervasyonlar.
-- Check-out: Çıkış tarihi bugün olan, CheckedIn veya Completed rezervasyonlar.
-- Örnekler:
--   SELECT * FROM vw_DailyCheckInOutList ORDER BY MovementType, RoomNumber;
--   SELECT * FROM vw_DailyCheckInOutList WHERE MovementStatus = N'Waiting';
CREATE OR ALTER VIEW vw_DailyCheckInOutList
AS
-- Bugün giriş yapacaklar.
SELECT
    N'Check-in' AS MovementType,
    CASE WHEN r.Status = N'CheckedIn' THEN N'Done' ELSE N'Waiting' END AS MovementStatus,
    r.ReservationId,
    c.CustomerId,
    c.FirstName,
    c.LastName,
    c.FirstName + N' ' + c.LastName AS CustomerName,
    c.NationalId,
    c.PassportNo,
    c.Phone,
    ro.RoomNumber,
    ro.FloorNumber,
    t.Name AS RoomType,
    r.CheckInDate,
    r.CheckOutDate,
    DATEDIFF(DAY, r.CheckInDate, r.CheckOutDate) AS Nights,
    r.Status AS ReservationStatus,
    r.TotalAmount,
    CASE WHEN r.TotalAmount - pay.PaidAmount > 0
         THEN r.TotalAmount - pay.PaidAmount
         ELSE 0
    END AS RemainingAmount
FROM Reservations r
INNER JOIN Customers c ON c.CustomerId = r.CustomerId
INNER JOIN Rooms ro    ON ro.RoomId    = r.RoomId
INNER JOIN RoomTypes t ON t.RoomTypeId = ro.RoomTypeId
CROSS APPLY (SELECT ISNULL(SUM(p.Amount), 0) AS PaidAmount
             FROM Payments p
             WHERE p.ReservationId = r.ReservationId
               AND p.Status = N'Completed') pay
WHERE r.CheckInDate = CAST(SYSDATETIME() AS DATE)
  AND r.Status IN (N'Reserved', N'CheckedIn')

UNION ALL

-- Bugün çıkış yapacaklar.
SELECT
    N'Check-out' AS MovementType,
    CASE WHEN r.Status = N'Completed' THEN N'Done' ELSE N'Waiting' END AS MovementStatus,
    r.ReservationId,
    c.CustomerId,
    c.FirstName,
    c.LastName,
    c.FirstName + N' ' + c.LastName AS CustomerName,
    c.NationalId,
    c.PassportNo,
    c.Phone,
    ro.RoomNumber,
    ro.FloorNumber,
    t.Name AS RoomType,
    r.CheckInDate,
    r.CheckOutDate,
    DATEDIFF(DAY, r.CheckInDate, r.CheckOutDate) AS Nights,
    r.Status AS ReservationStatus,
    r.TotalAmount,
    CASE WHEN r.TotalAmount - pay.PaidAmount > 0
         THEN r.TotalAmount - pay.PaidAmount
         ELSE 0
    END AS RemainingAmount
FROM Reservations r
INNER JOIN Customers c ON c.CustomerId = r.CustomerId
INNER JOIN Rooms ro    ON ro.RoomId    = r.RoomId
INNER JOIN RoomTypes t ON t.RoomTypeId = ro.RoomTypeId
CROSS APPLY (SELECT ISNULL(SUM(p.Amount), 0) AS PaidAmount
             FROM Payments p
             WHERE p.ReservationId = r.ReservationId
               AND p.Status = N'Completed') pay
WHERE r.CheckOutDate = CAST(SYSDATETIME() AS DATE)
  AND r.Status IN (N'CheckedIn', N'Completed');
GO


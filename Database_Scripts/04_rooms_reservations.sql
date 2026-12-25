-- Otel Rezervasyon Sistemi
-- Oda ve rezervasyon tarafı: trigger'lar ve stored procedure'ler
--
-- Önce 01_schema.sql çalıştırılmış olmalı.
-- Bu dosya tekrar çalıştırılabilir (CREATE OR ALTER kullanıyor).

USE HotelReservationDb;
GO


-- =====================================================
-- ÖRNEK ODA TİPLERİ
-- =====================================================
-- Oda eklerken bir oda tipi seçmek gerekiyor.
-- Mevcut fiyat ve kapasitelere dokunmadan eksik tipleri tamamla.
INSERT INTO dbo.RoomTypes (Name, Description, Capacity, BasePrice)
SELECT s.Name, s.Description, s.Capacity, s.BasePrice
FROM (VALUES
    (N'Single', N'Tek kişilik oda', 1, 1500),
    (N'Double', N'Çift kişilik oda', 2, 2500),
    (N'Suite',  N'Suit oda',         4, 5000)
) AS s(Name, Description, Capacity, BasePrice)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.RoomTypes AS t WITH (UPDLOCK, HOLDLOCK)
    WHERE t.Name = s.Name
);
GO


-- =====================================================
-- TRIGGER 1: Yeni rezervasyon -> oda Reserved olur
-- =====================================================
-- AFTER INSERT
CREATE OR ALTER TRIGGER trg_AfterInsert_Reservation
ON Reservations
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;

    -- Oda şu an boşsa durumunu Reserved yap.
    -- Dolu (Occupied) ya da bakımdaki odaya dokunmuyoruz.
    UPDATE Rooms
    SET Status = N'Reserved'
    WHERE Status = N'Available'
      AND RoomId IN (SELECT RoomId FROM inserted
                     WHERE Status = N'Reserved');
END
GO


-- =====================================================
-- TRIGGER 2: Rezervasyon değişince / silinince oda durumu
-- =====================================================
-- AFTER UPDATE, DELETE
-- Check-in yapılınca oda Occupied olur.
-- Check-out, iptal ya da silme olunca oda tekrar boşa çıkar.
CREATE OR ALTER TRIGGER trg_AfterUpdateDelete_Reservation
ON Reservations
AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    -- Etkilenen odaların durumunu baştan hesaplıyoruz:
    --   içinde misafir varsa         -> Occupied
    --   bekleyen rezervasyonu varsa  -> Reserved
    --   hiçbiri yoksa                -> Available
    UPDATE Rooms
    SET Status =
        CASE
            WHEN EXISTS (SELECT * FROM Reservations r
                         WHERE r.RoomId = Rooms.RoomId
                           AND r.Status = N'CheckedIn')
                THEN N'Occupied'
            WHEN EXISTS (SELECT * FROM Reservations r
                         WHERE r.RoomId = Rooms.RoomId
                           AND r.Status = N'Reserved')
                THEN N'Reserved'
            ELSE N'Available'
        END
    WHERE Status <> N'Maintenance'
      AND RoomId IN (SELECT RoomId FROM inserted
                     UNION
                     SELECT RoomId FROM deleted);
END
GO


-- =====================================================
-- TRIGGER 3: Ödeme tamamlanınca rezervasyon kapanır
-- =====================================================
-- AFTER UPDATE
-- Bir ödeme Completed yapıldığında, misafir oteldeyse ve
-- toplam ödenen tutar rezervasyon ücretini karşılıyorsa
-- rezervasyon Completed olur (çıkış yapılmış sayılır).
CREATE OR ALTER TRIGGER trg_AfterUpdate_Payment
ON Payments
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    -- Sadece Status sütunu değiştiyse devam et.
    IF NOT UPDATE(Status)
        RETURN;

    UPDATE Reservations
    SET Status = N'Completed'
    WHERE Status = N'CheckedIn'
      AND ReservationId IN (SELECT ReservationId FROM inserted
                            WHERE Status = N'Completed')
      AND TotalAmount <= (SELECT ISNULL(SUM(p.Amount), 0)
                          FROM Payments p
                          WHERE p.ReservationId = Reservations.ReservationId
                            AND p.Status = N'Completed');

    -- Yukarıdaki UPDATE, trigger 2'yi de çalıştırır
    -- ve oda tekrar Available olur.
END
GO


-- =====================================================
-- TRIGGER 4: Rezervasyonu olan oda silinemez
-- =====================================================
-- INSTEAD OF DELETE
-- DELETE komutu yerine bu trigger çalışır.
-- Kontrolden geçerse silmeyi biz yapıyoruz.
CREATE OR ALTER TRIGGER trg_InsteadOfDelete_Room
ON Rooms
INSTEAD OF DELETE
AS
BEGIN
    SET NOCOUNT ON;

    -- Aktif ya da ileri tarihli rezervasyon var mı?
    IF EXISTS (SELECT * FROM Reservations
               WHERE RoomId IN (SELECT RoomId FROM deleted)
                 AND Status IN (N'Reserved', N'CheckedIn'))
    BEGIN
        RAISERROR('This room has active or future reservations. It cannot be deleted.', 16, 1);
        RETURN;
    END

    -- Eski rezervasyon kayıtları da odaya bağlı (foreign key).
    -- Geçmişi kaybetmemek için bu durumda da silmiyoruz.
    IF EXISTS (SELECT * FROM Reservations
               WHERE RoomId IN (SELECT RoomId FROM deleted))
    BEGIN
        RAISERROR('This room has past reservation records. Set it to Maintenance instead.', 16, 1);
        RETURN;
    END

    DELETE FROM Rooms
    WHERE RoomId IN (SELECT RoomId FROM deleted);
END
GO


-- =====================================================
-- STORED PROCEDURE: Tarih aralığında müsait odalar
-- =====================================================
-- Örnek:
--   EXEC sp_GetAvailableRooms '2026-12-20', '2026-12-23';
CREATE OR ALTER PROCEDURE sp_GetAvailableRooms
    @CheckInDate DATE,
    @CheckOutDate DATE
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        r.RoomNumber,
        t.Name AS RoomType,
        t.Capacity,
        r.FloorNumber,
        r.NightlyPrice,
        r.RoomId
    FROM Rooms r
    INNER JOIN RoomTypes t ON t.RoomTypeId = r.RoomTypeId
    WHERE r.Status <> N'Maintenance'
      -- Bu tarihlerle çakışan bir rezervasyonu olmayan odalar.
      -- Çakışma: biri bitmeden diğeri başlıyorsa.
      AND NOT EXISTS (SELECT * FROM Reservations x
                      WHERE x.RoomId = r.RoomId
                        AND x.Status IN (N'Reserved', N'CheckedIn')
                        AND x.CheckInDate < @CheckOutDate
                        AND x.CheckOutDate > @CheckInDate)
    ORDER BY r.RoomNumber;
END
GO


-- =====================================================
-- STORED PROCEDURE: Rezervasyon oluşturma
-- =====================================================
-- Aynı odaya aynı tarihlerde ikinci rezervasyon yapılmasını
-- burada engelliyoruz. Ücreti de burada hesaplıyoruz.
-- Örnek:
--   EXEC sp_CreateReservation 1, 3, '2026-12-20', '2026-12-23';
CREATE OR ALTER PROCEDURE sp_CreateReservation
    @CustomerId INT,
    @RoomId INT,
    @CheckInDate DATE,
    @CheckOutDate DATE
AS
BEGIN
    SET NOCOUNT ON;

    IF @CheckOutDate <= @CheckInDate
    BEGIN
        RAISERROR('Check-out date must be after check-in date.', 16, 1);
        RETURN;
    END

    -- Odanın gecelik fiyatını ve durumunu al.
    DECLARE @Price DECIMAL(12,2);
    DECLARE @RoomStatus NVARCHAR(20);

    SELECT @Price = NightlyPrice, @RoomStatus = Status
    FROM Rooms
    WHERE RoomId = @RoomId;

    IF @Price IS NULL
    BEGIN
        RAISERROR('Room not found.', 16, 1);
        RETURN;
    END

    IF @RoomStatus = N'Maintenance'
    BEGIN
        RAISERROR('This room is under maintenance.', 16, 1);
        RETURN;
    END

    -- Çakışan rezervasyon kontrolü.
    IF EXISTS (SELECT * FROM Reservations
               WHERE RoomId = @RoomId
                 AND Status IN (N'Reserved', N'CheckedIn')
                 AND CheckInDate < @CheckOutDate
                 AND CheckOutDate > @CheckInDate)
    BEGIN
        RAISERROR('This room is already reserved for these dates.', 16, 1);
        RETURN;
    END

    -- Toplam ücret = gece sayısı x gecelik fiyat
    DECLARE @Nights INT = DATEDIFF(DAY, @CheckInDate, @CheckOutDate);

    INSERT INTO Reservations (CustomerId, RoomId, CheckInDate, CheckOutDate, TotalAmount)
    VALUES (@CustomerId, @RoomId, @CheckInDate, @CheckOutDate, @Nights * @Price);

    -- Yeni rezervasyonun numarasını geri döndür.
    SELECT SCOPE_IDENTITY() AS ReservationId;
END
GO

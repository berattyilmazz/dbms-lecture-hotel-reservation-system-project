-- Otel Rezervasyon Sistemi
-- Müşteri tarafı: silinen kayıt arşivi ve müşteri içe aktarma
--
-- Önce 01_schema.sql ve 04_rooms_reservations.sql çalıştırılmış olmalı.
-- Bu dosya tekrar çalıştırılabilir.

USE HotelReservationDb;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


-- =====================================================
-- SİLİNEN MÜŞTERİ KAYITLARI TABLOSU
-- =====================================================
-- Silinen müşterilerin bilgileri burada saklanır.
-- Customers tablosuna foreign key YOK, çünkü asıl kayıt
-- artık o tabloda bulunmuyor.
IF OBJECT_ID(N'DeletedCustomerRecords', N'U') IS NULL
BEGIN
    CREATE TABLE DeletedCustomerRecords
    (
        DeletedRecordId BIGINT IDENTITY(1,1) PRIMARY KEY,

        -- Silinen müşterinin eski numarası ve bilgileri.
        OriginalCustomerId INT NOT NULL,
        FirstName NVARCHAR(100) NOT NULL,
        LastName NVARCHAR(100) NOT NULL,
        NationalId NVARCHAR(20),
        PassportNo NVARCHAR(30),
        Phone NVARCHAR(30),
        Email NVARCHAR(254),

        -- Müşterinin sisteme ilk kaydedildiği tarih.
        CustomerCreatedAt DATETIME2(0) NOT NULL,

        -- Ne zaman ve kim tarafından silindi?
        DeletedAt DATETIME2(0) NOT NULL DEFAULT SYSDATETIME(),
        DeletedBy NVARCHAR(100) NOT NULL,

        CHECK (LEN(LTRIM(RTRIM(DeletedBy))) > 0)
    );

    -- Silinen kayıtları tarihe göre aramayı hızlandırır.
    CREATE INDEX IX_DeletedCustomerRecords_DeletedAt
    ON DeletedCustomerRecords(DeletedAt);
END
GO


-- =====================================================
-- REZERVASYON ARŞİVİNE EK SÜTUNLAR
-- =====================================================
-- Arşivde sadece CustomerId ve RoomId vardı. Müşteri ya da oda
-- sonradan silinirse bu numaralardan isme ulaşılamaz.
-- Ödemeler de rezervasyonla birlikte silindiği için
-- ödenen toplam tutarı arşivde saklıyoruz.
IF COL_LENGTH(N'DeletedReservationRecords', N'CustomerName') IS NULL
    ALTER TABLE DeletedReservationRecords ADD CustomerName NVARCHAR(201) NULL;

IF COL_LENGTH(N'DeletedReservationRecords', N'RoomNumber') IS NULL
    ALTER TABLE DeletedReservationRecords ADD RoomNumber NVARCHAR(20) NULL;

IF COL_LENGTH(N'DeletedReservationRecords', N'PaidAmount') IS NULL
    ALTER TABLE DeletedReservationRecords ADD PaidAmount DECIMAL(12,2) NULL;
GO


-- =====================================================
-- STORED PROCEDURE: Rezervasyon silme ve arşivleme
-- =====================================================
-- Sıra önemli: arşive yaz -> ödemeleri sil -> rezervasyonu sil.
-- Payments tablosu Reservations'a foreign key ile bağlı olduğu
-- için ödemeler silinmeden rezervasyon silinemez.
--
-- Hepsi tek transaction içinde. Bir adım hata verirse
-- ROLLBACK ile hiçbir şey değişmemiş olur.
-- Örnek:
--   EXEC sp_DeleteReservation 5, N'Admin';
CREATE OR ALTER PROCEDURE sp_DeleteReservation
    @ReservationId INT,
    @DeletedBy NVARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        -- Rezervasyonun durumunu al. UPDLOCK ve HOLDLOCK, işlem bitene
        -- kadar başka bir kullanıcının bu kaydı değiştirmesini engeller.
        DECLARE @Status NVARCHAR(20);

        SELECT @Status = Status
        FROM Reservations WITH (UPDLOCK, HOLDLOCK)
        WHERE ReservationId = @ReservationId;

        IF @Status IS NULL
            THROW 50010, N'Reservation not found.', 1;

        -- Misafir oteldeyken rezervasyonu silinemez.
        IF @Status = N'CheckedIn'
            THROW 50011, N'The guest is still checked in. Check out before deleting this reservation.', 1;

        -- 1) Arşive yaz.
        INSERT INTO DeletedReservationRecords
            (OriginalReservationId, CustomerId, RoomId, CheckInDate, CheckOutDate,
             TotalAmount, ReservationStatus, DeletedBy,
             CustomerName, RoomNumber, PaidAmount)
        SELECT
            r.ReservationId, r.CustomerId, r.RoomId, r.CheckInDate, r.CheckOutDate,
            r.TotalAmount, r.Status, @DeletedBy,
            c.FirstName + N' ' + c.LastName,
            ro.RoomNumber,
            (SELECT ISNULL(SUM(p.Amount), 0)
             FROM Payments p
             WHERE p.ReservationId = r.ReservationId
               AND p.Status = N'Completed')
        FROM Reservations r
        INNER JOIN Customers c ON c.CustomerId = r.CustomerId
        INNER JOIN Rooms ro ON ro.RoomId = r.RoomId
        WHERE r.ReservationId = @ReservationId;

        -- 2) Ödemeleri sil.
        DELETE FROM Payments
        WHERE ReservationId = @ReservationId;

        -- 3) Rezervasyonu sil.
        -- trg_AfterUpdateDelete_Reservation odanın durumunu günceller.
        DELETE FROM Reservations
        WHERE ReservationId = @ReservationId;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;

        -- Hatayı uygulamaya ilet.
        THROW;
    END CATCH
END
GO


-- =====================================================
-- STORED PROCEDURE: Müşteri silme ve arşivleme
-- =====================================================
-- Aktif rezervasyonu olan müşteri silinemez.
-- Sadece geçmiş (Completed / Cancelled) rezervasyonu varsa
-- bunlar da müşteriyle birlikte arşivlenir.
-- Örnek:
--   EXEC sp_DeleteCustomer 3, N'Admin';
CREATE OR ALTER PROCEDURE sp_DeleteCustomer
    @CustomerId INT,
    @DeletedBy NVARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT * FROM Customers WITH (UPDLOCK, HOLDLOCK)
                       WHERE CustomerId = @CustomerId)
            THROW 50020, N'Customer not found.', 1;

        IF EXISTS (SELECT * FROM Reservations WITH (UPDLOCK, HOLDLOCK)
                   WHERE CustomerId = @CustomerId
                     AND Status IN (N'Reserved', N'CheckedIn'))
            THROW 50021, N'This customer has active or future reservations and cannot be deleted.', 1;

        -- 1) Müşterinin geçmiş rezervasyonlarını arşive yaz.
        INSERT INTO DeletedReservationRecords
            (OriginalReservationId, CustomerId, RoomId, CheckInDate, CheckOutDate,
             TotalAmount, ReservationStatus, DeletedBy,
             CustomerName, RoomNumber, PaidAmount)
        SELECT
            r.ReservationId, r.CustomerId, r.RoomId, r.CheckInDate, r.CheckOutDate,
            r.TotalAmount, r.Status, @DeletedBy,
            c.FirstName + N' ' + c.LastName,
            ro.RoomNumber,
            (SELECT ISNULL(SUM(p.Amount), 0)
             FROM Payments p
             WHERE p.ReservationId = r.ReservationId
               AND p.Status = N'Completed')
        FROM Reservations r
        INNER JOIN Customers c ON c.CustomerId = r.CustomerId
        INNER JOIN Rooms ro ON ro.RoomId = r.RoomId
        WHERE r.CustomerId = @CustomerId;

        -- 2) Müşteriyi arşive yaz.
        INSERT INTO DeletedCustomerRecords
            (OriginalCustomerId, FirstName, LastName, NationalId, PassportNo,
             Phone, Email, CustomerCreatedAt, DeletedBy)
        SELECT
            CustomerId, FirstName, LastName, NationalId, PassportNo,
            Phone, Email, CreatedAt, @DeletedBy
        FROM Customers
        WHERE CustomerId = @CustomerId;

        -- 3) Foreign key sırasına göre sil:
        --    ödemeler -> rezervasyonlar -> müşteri.
        DELETE FROM Payments
        WHERE ReservationId IN (SELECT ReservationId FROM Reservations
                                WHERE CustomerId = @CustomerId);

        DELETE FROM Reservations
        WHERE CustomerId = @CustomerId;

        DELETE FROM Customers
        WHERE CustomerId = @CustomerId;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;

        THROW;
    END CATCH
END
GO


-- =====================================================
-- STORED PROCEDURE: Dosyadan müşteri içe aktarma
-- =====================================================
-- Uygulama, dosyadaki her satır için bu procedure'ü bir kez çağırır.
-- Hatalı satır hata fırlatmaz; sebebi @Result ile geri döner.
-- Böylece bir hatalı satır diğer satırların eklenmesini durdurmaz.
--
-- @Result: N'Added' ya da satırın neden atlandığı.
--
-- Parametreler tablodaki sütunlardan bilerek daha uzun. Aynı uzunlukta
-- olsalardı SQL Server uzun değerleri haber vermeden kırpardı.
CREATE OR ALTER PROCEDURE sp_ImportCustomer
    @FirstName NVARCHAR(4000),
    @LastName NVARCHAR(4000),
    @NationalId NVARCHAR(4000),
    @PassportNo NVARCHAR(4000),
    @Phone NVARCHAR(4000),
    @Email NVARCHAR(4000),
    @Result NVARCHAR(200) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    -- Baştaki ve sondaki boşlukları sil, boş metinleri NULL yap.
    SET @FirstName  = NULLIF(LTRIM(RTRIM(@FirstName)), N'');
    SET @LastName   = NULLIF(LTRIM(RTRIM(@LastName)), N'');
    SET @NationalId = NULLIF(LTRIM(RTRIM(@NationalId)), N'');
    SET @PassportNo = NULLIF(LTRIM(RTRIM(@PassportNo)), N'');
    SET @Phone      = NULLIF(LTRIM(RTRIM(@Phone)), N'');
    SET @Email      = NULLIF(LTRIM(RTRIM(@Email)), N'');

    -- Zorunlu alanlar.
    IF @FirstName IS NULL OR @LastName IS NULL
    BEGIN
        SET @Result = N'First name and last name are required.';
        RETURN;
    END

    IF @NationalId IS NULL AND @PassportNo IS NULL
    BEGIN
        SET @Result = N'National ID or passport number is required.';
        RETURN;
    END

    -- TC kimlik numarası 11 rakamdan oluşur.
    -- Excel'in bozduğu 1,23457E+10 gibi değerler de burada yakalanır.
    IF @NationalId IS NOT NULL
       AND (LEN(@NationalId) <> 11
            OR @NationalId COLLATE Latin1_General_BIN LIKE N'%[^0-9]%')
    BEGIN
        SET @Result = N'National ID must be 11 digits.';
        RETURN;
    END

    -- Sütunlara sığmayan değerler.
    IF LEN(@FirstName) > 100 OR LEN(@LastName) > 100
       OR LEN(@PassportNo) > 30 OR LEN(@Phone) > 30 OR LEN(@Email) > 254
    BEGIN
        SET @Result = N'One of the values is too long.';
        RETURN;
    END

    -- Tekrar eden kayıtlar.
    IF EXISTS (SELECT * FROM Customers WHERE NationalId = @NationalId)
    BEGIN
        SET @Result = N'This national ID is already registered.';
        RETURN;
    END

    IF EXISTS (SELECT * FROM Customers WHERE PassportNo = @PassportNo)
    BEGIN
        SET @Result = N'This passport number is already registered.';
        RETURN;
    END

    BEGIN TRY
        INSERT INTO Customers
            (FirstName, LastName, NationalId, PassportNo, Phone, Email)
        VALUES
            (@FirstName, @LastName, @NationalId, @PassportNo, @Phone, @Email);

        SET @Result = N'Added';
    END TRY
    BEGIN CATCH
        -- 2601 / 2627: Kontrol ile INSERT arasında başka bir kullanıcı
        -- aynı numarayı eklemiş. Unique index bunu yakalar.
        IF ERROR_NUMBER() IN (2601, 2627)
            SET @Result = N'This national ID or passport number is already registered.';
        ELSE
            THROW;
    END CATCH
END
GO

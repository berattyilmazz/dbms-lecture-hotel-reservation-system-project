-- =====================================================
-- VERİTABANI YEDEĞİNİ GERİ YÜKLEME
-- =====================================================
-- Bu işlem, .bak dosyasındaki veritabanını geri yükler.
--
-- DİKKAT:
-- Geri yükleme mevcut veritabanının üzerine yazar.
-- Açık bağlantılar kapatılır. İşlemden önce doğru
-- yedek dosyasını seçtiğinden emin ol.

USE master;
GO

-- Yanlışlıkla çalışmasını önlemek için başlangıç değeri 0.
-- Geri yükleme yapmak istediğinde 1 olarak değiştir.
DECLARE @Proceed BIT = 0;

IF @Proceed = 1
BEGIN
    BEGIN TRY
        -- Veritabanını tek kullanıcı moduna alır.
        -- Açık bağlantıları kapatır.
        ALTER DATABASE HotelReservationDb
        SET SINGLE_USER WITH ROLLBACK IMMEDIATE;

        -- Belirtilen dosyadan yedeği geri yükler.
        -- Dosya yolu, SQL Server bilgisayarındaki yoldur.
        RESTORE DATABASE HotelReservationDb
        FROM DISK = N'C:\Yedekler\HotelReservationDb.bak'
        WITH REPLACE, CHECKSUM, STATS = 10;

        -- İşlem bitince çok kullanıcılı moda geri döner.
        ALTER DATABASE HotelReservationDb
        SET MULTI_USER;

        PRINT N'Database restored successfully.';
    END TRY
    BEGIN CATCH
        -- Hata oluşursa çok kullanıcılı moda dönmeyi dener.
        BEGIN TRY
            ALTER DATABASE HotelReservationDb
            SET MULTI_USER;
        END TRY
        BEGIN CATCH
            PRINT N'Could not return the database to MULTI_USER mode. Check SQL Server.';
        END CATCH;

        -- Asıl hatayı kullanıcıya gösterir.
        THROW;
    END CATCH;
END
ELSE
BEGIN
    PRINT N'Restore was not started. Set @Proceed to 1 to continue.';
END;
GO
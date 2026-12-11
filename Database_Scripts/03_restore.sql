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
DECLARE @DevamEt BIT = 0;

IF @DevamEt = 1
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

        -- İşlem bitince veritabanını tekrar
        -- çok kullanıcılı moda alır.
        ALTER DATABASE HotelReservationDb
        SET MULTI_USER;

        PRINT N'Veritabanı başarıyla geri yüklendi.';
    END TRY
    BEGIN CATCH
        -- Hata oluşursa çok kullanıcılı moda dönmeyi dener.
        BEGIN TRY
            ALTER DATABASE HotelReservationDb
            SET MULTI_USER;
        END TRY
        BEGIN CATCH
            PRINT N'Veritabanı çok kullanıcılı moda alınamadı. SQL Server üzerinden kontrol edin.';
        END CATCH;

        -- Asıl hatayı kullanıcıya gösterir.
        THROW;
    END CATCH;
END
ELSE
BEGIN
    PRINT N'Geri yükleme yapılmadı. Devam etmek için @DevamEt değerini 1 yapın.';
END;
GO
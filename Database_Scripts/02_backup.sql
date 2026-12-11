-- =====================================================
-- VERİTABANI YEDEKLEME
-- =====================================================
-- Bu komut, HotelReservationDb veritabanının tam yedeğini
-- bir .bak dosyası olarak oluşturur.

-- ÖNEMLİ:
-- Aşağıdaki yol örnektir. Kendi SQL Server bilgisayarında
-- bulunan bir klasörün yolunu yazmalısın.
-- Klasörün önceden oluşturulmuş olması gerekir.
-- SQL Server servisinin bu klasöre yazma yetkisi olmalıdır.

USE master;
GO

BACKUP DATABASE HotelReservationDb

-- Yedeğin kaydedileceği dosya yolu.
TO DISK = N'C:\Yedekler\HotelReservationDb.bak'

WITH
    -- Aynı dosyada eski bir yedek varsa onun üzerine yazar.
    INIT,

    -- Yedekleme sırasında hata kontrolü yapılmasını sağlar.
    CHECKSUM,

    -- İşlemin ilerleme durumunu yüzde olarak gösterir.
    STATS = 10;
GO
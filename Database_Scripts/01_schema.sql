-- Otel Rezervasyon Sistemi
-- Veritabanı tabloları

-- Bu dosyayı çalıştırmadan önce SQL Server'da
-- HotelReservationDb adında bir veritabanı oluşturulmalıdır.
USE HotelReservationDb;
GO

-- Sonraki adımlarda ekleyeceğimiz filtreli indeksler için
-- bu SQL Server ayarlarını açıyoruz.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


-- =====================================================
-- 1. ODA TİPLERİ TABLOSU
-- =====================================================
-- Örnek oda tipleri: Tek Kişilik, Çift Kişilik, Suit.
CREATE TABLE RoomTypes
(
    -- Her oda tipine otomatik bir numara verilir.
    RoomTypeId INT IDENTITY(1,1) PRIMARY KEY,

    -- Oda tipi adı boş bırakılamaz ve tekrar edemez.
    Name NVARCHAR(100) NOT NULL UNIQUE,

    -- Açıklama zorunlu değildir.
    Description NVARCHAR(500),

    -- Oda kapasitesi ve temel fiyat.
    Capacity INT NOT NULL CHECK (Capacity > 0),
    BasePrice DECIMAL(12,2) NOT NULL CHECK (BasePrice >= 0),

    -- Adın yalnızca boşluklardan oluşmasını engeller.
    CHECK (LEN(LTRIM(RTRIM(Name))) > 0)
);
GO


-- =====================================================
-- 2. ODALAR TABLOSU
-- =====================================================
-- Otelde bulunan her oda bu tabloda tutulur.
CREATE TABLE Rooms
(
    -- Her odaya otomatik bir numara verilir.
    RoomId INT IDENTITY(1,1) PRIMARY KEY,

    -- Odanın hangi tipe ait olduğunu belirtir.
    RoomTypeId INT NOT NULL,

    -- Örneğin 101, 205 veya 301.
    -- Aynı oda numarası iki kez kullanılamaz.
    RoomNumber NVARCHAR(20) NOT NULL UNIQUE,

    -- Kat bilgisi isteğe bağlıdır.
    FloorNumber INT,

    -- Gecelik fiyat negatif olamaz.
    NightlyPrice DECIMAL(12,2) NOT NULL
        CHECK (NightlyPrice >= 0),

    -- Durum girilmezse oda başlangıçta müsait olur.
    Status NVARCHAR(20) NOT NULL DEFAULT N'Available',

    -- Bu sütun, RoomTypes tablosundaki bir kayda bağlanır.
    FOREIGN KEY (RoomTypeId) REFERENCES RoomTypes(RoomTypeId),

    -- Oda numarası boşluklardan oluşamaz.
    CHECK (LEN(LTRIM(RTRIM(RoomNumber))) > 0),

    -- Oda durumu bu değerlerden biri olmalıdır.
    CHECK (Status IN (N'Available', N'Reserved', N'Occupied', N'Maintenance'))
);
GO

-- Oda tipine ve durumuna göre aramaları hızlandırır.
CREATE INDEX IX_Rooms_Type_Status
ON Rooms(RoomTypeId, Status);
GO

-- =====================================================
-- 3. MÜŞTERİLER TABLOSU
-- =====================================================
-- Rezervasyon yapacak müşterilerin bilgileri burada tutulur.
CREATE TABLE Customers
(
    -- Her müşteriye otomatik bir numara verilir.
    CustomerId INT IDENTITY(1,1) PRIMARY KEY,

    -- Müşterinin adı ve soyadı zorunludur.
    FirstName NVARCHAR(100) NOT NULL,
    LastName NVARCHAR(100) NOT NULL,

    -- Müşterinin kimlik veya pasaport numarası.
    NationalId NVARCHAR(20),
    PassportNo NVARCHAR(30),

    -- İletişim bilgileri isteğe bağlıdır.
    Phone NVARCHAR(30),
    Email NVARCHAR(254),

    -- Kayıt tarihi girilmezse güncel tarih kaydedilir.
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSDATETIME(),

    -- Ad ve soyad boşluklardan oluşamaz.
    CHECK (LEN(LTRIM(RTRIM(FirstName))) > 0),
    CHECK (LEN(LTRIM(RTRIM(LastName))) > 0),

    -- Kimlik veya pasaport numarasından en az biri girilmelidir.
    CHECK (
        (NationalId IS NOT NULL AND LEN(LTRIM(RTRIM(NationalId))) > 0)
        OR
        (PassportNo IS NOT NULL AND LEN(LTRIM(RTRIM(PassportNo))) > 0)
    ),

    -- Kimlik numarası girilmişse boş bırakılamaz.
    CHECK (
        NationalId IS NULL
        OR LEN(LTRIM(RTRIM(NationalId))) > 0
    ),

    -- Pasaport numarası girilmişse boş bırakılamaz.
    CHECK (
        PassportNo IS NULL
        OR LEN(LTRIM(RTRIM(PassportNo))) > 0
    )
);
GO

-- Aynı kimlik numarasının iki müşteride kullanılmasını engeller.
-- Kimlik numarası girilmeyen müşteriler bu kontrole dahil edilmez.
CREATE UNIQUE INDEX IX_Customers_NationalId
ON Customers(NationalId)
WHERE NationalId IS NOT NULL;
GO

-- Aynı pasaport numarasının iki müşteride kullanılmasını engeller.
CREATE UNIQUE INDEX IX_Customers_PassportNo
ON Customers(PassportNo)
WHERE PassportNo IS NOT NULL;
GO

-- Müşterileri soyadına ve adına göre aramayı hızlandırır.
CREATE INDEX IX_Customers_Name
ON Customers(LastName, FirstName);
GO

-- =====================================================
-- 4. KULLANICILAR TABLOSU
-- =====================================================
-- Uygulamaya giriş yapan kullanıcılar bu tabloda tutulur.
CREATE TABLE AppUsers
(
    -- Her kullanıcıya otomatik bir numara verilir.
    UserId INT IDENTITY(1,1) PRIMARY KEY,

    -- Kullanıcı adı boş olamaz ve tekrar kullanılamaz.
    -- Büyük/küçük harf farkıyla aynı isim tekrar açılamaz.
    UserName NVARCHAR(100)
        COLLATE Latin1_General_100_CI_AS NOT NULL UNIQUE,

    -- Parola doğrudan saklanmaz.
    -- Paroladan üretilen özet ve rastgele salt saklanır.
    PasswordHash VARBINARY(32) NOT NULL,
    PasswordSalt VARBINARY(16) NOT NULL,

    -- Parola özeti oluşturulurken işlemin kaç kez
    -- tekrarlandığını saklar.
    PasswordIterations INT NOT NULL,

    -- Kullanıcının yetkileri:
    -- 1 = yetkisi var, 0 = yetkisi yok.
    CanRead BIT NOT NULL DEFAULT 0,
    CanInsert BIT NOT NULL DEFAULT 0,
    CanUpdate BIT NOT NULL DEFAULT 0,
    CanDelete BIT NOT NULL DEFAULT 0,

    -- 1 = kullanıcı aktif, 0 = kullanıcı pasif.
    IsActive BIT NOT NULL DEFAULT 1,

    -- Kullanıcının oluşturulma tarihi.
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSDATETIME(),

    -- Kullanıcı adı sadece boşluklardan oluşamaz.
    CHECK (LEN(LTRIM(RTRIM(UserName))) > 0),

    -- Parola özeti 32, salt değeri 16 bayt olmalıdır.
    CHECK (DATALENGTH(PasswordHash) = 32),
    CHECK (DATALENGTH(PasswordSalt) = 16),

    -- Parola türetme işlemi en az 100.000 kez uygulanmalıdır.
    CHECK (PasswordIterations >= 100000)
);
GO

-- =====================================================
-- 5. REZERVASYONLAR TABLOSU
-- =====================================================
-- Hangi müşterinin hangi odayı, hangi tarihler arasında
-- ayırttığı bu tabloda tutulur.
CREATE TABLE Reservations
(
    -- Her rezervasyona otomatik bir numara verilir.
    ReservationId INT IDENTITY(1,1) PRIMARY KEY,

    -- Rezervasyonu yapan müşteri ve seçilen oda.
    CustomerId INT NOT NULL,
    RoomId INT NOT NULL,

    -- Giriş ve çıkış tarihleri.
    CheckInDate DATE NOT NULL,
    CheckOutDate DATE NOT NULL,

    -- Rezervasyonun toplam ücreti.
    TotalAmount DECIMAL(12,2) NOT NULL
        CHECK (TotalAmount >= 0),

    -- Yeni rezervasyonun durumu varsayılan olarak Rezerve olur.
    Status NVARCHAR(20) NOT NULL DEFAULT N'Reserved',

    -- Rezervasyonun sisteme kaydedildiği tarih ve saat.
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSDATETIME(),

    -- Müşterinin Customers tablosunda bulunması gerekir.
    FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId),

    -- Odanın Rooms tablosunda bulunması gerekir.
    FOREIGN KEY (RoomId) REFERENCES Rooms(RoomId),

    -- Çıkış tarihi giriş tarihinden sonra olmalıdır.
    CHECK (CheckOutDate > CheckInDate),

    -- Rezervasyon durumu bu değerlerden biri olmalıdır.
    CHECK (
        Status IN (
            N'Reserved',
            N'CheckedIn',
            N'Completed',
            N'Cancelled'
        )
    )
);
GO

-- Bir odanın belirli tarihlerdeki rezervasyonlarını
-- aramayı hızlandırır.
CREATE INDEX IX_Reservations_Room_Dates
ON Reservations(RoomId, CheckInDate, CheckOutDate);
GO

-- Bir müşterinin rezervasyon geçmişini aramayı hızlandırır.
CREATE INDEX IX_Reservations_Customer
ON Reservations(CustomerId);
GO

-- =====================================================
-- 6. ÖDEMELER TABLOSU
-- =====================================================
-- Rezervasyonlara ait ödeme bilgileri burada tutulur.
CREATE TABLE Payments
(
    -- Her ödemeye otomatik bir numara verilir.
    PaymentId INT IDENTITY(1,1) PRIMARY KEY,

    -- Ödemenin hangi rezervasyona ait olduğu.
    ReservationId INT NOT NULL,

    -- Ödeme tutarı sıfırdan büyük olmalıdır.
    Amount DECIMAL(12,2) NOT NULL CHECK (Amount > 0),

    -- Tarih girilmezse ödeme kayıt zamanı kullanılır.
    PaymentDate DATETIME2(0) NOT NULL DEFAULT SYSDATETIME(),

    -- Ödeme yöntemi: Nakit, Kredi Kartı gibi.
    -- Bu alanın doldurulması zorunlu değildir.
    PaymentMethod NVARCHAR(30),

    -- Yeni ödeme kaydının varsayılan durumu Bekliyor olur.
    Status NVARCHAR(20) NOT NULL DEFAULT N'Pending',

    -- Ödeme, var olan bir rezervasyona bağlanmalıdır.
    FOREIGN KEY (ReservationId) REFERENCES Reservations(ReservationId),

    -- Ödeme durumu bu değerlerden biri olmalıdır.
    CHECK (Status IN (N'Pending', N'Completed', N'Cancelled'))
);
GO

-- Bir rezervasyona ait ödemeleri bulmayı hızlandırır.
CREATE INDEX IX_Payments_Reservation
ON Payments(ReservationId);
GO

-- =====================================================
-- 7. SİLİNEN REZERVASYON KAYITLARI TABLOSU
-- =====================================================
-- Silinen rezervasyonların bilgileri arşiv amacıyla
-- bu tabloda tutulacaktır.
CREATE TABLE DeletedReservationRecords
(
    -- Arşivdeki her kayda otomatik bir numara verilir.
    DeletedRecordId BIGINT IDENTITY(1,1) PRIMARY KEY,

    -- Silinen rezervasyonun eski numarası.
    OriginalReservationId INT NOT NULL,

    -- Rezervasyona ait müşteri ve oda numaraları.
    CustomerId INT NOT NULL,
    RoomId INT NOT NULL,

    -- Silinen rezervasyonun tarih ve ücret bilgileri.
    CheckInDate DATE NOT NULL,
    CheckOutDate DATE NOT NULL,
    TotalAmount DECIMAL(12,2) NOT NULL,

    -- Silinmeden önceki rezervasyon durumu.
    ReservationStatus NVARCHAR(20) NOT NULL,

    -- Silinme zamanı girilmezse güncel zaman kullanılır.
    DeletedAt DATETIME2(0) NOT NULL DEFAULT SYSDATETIME(),

    -- Kaydı silen uygulama kullanıcısının adı.
    DeletedBy NVARCHAR(100) NOT NULL,

    -- Kullanıcı adı sadece boşluklardan oluşamaz.
    CHECK (LEN(LTRIM(RTRIM(DeletedBy))) > 0)
);
GO

-- Silinen kayıtları tarihe göre aramayı hızlandırır.
CREATE INDEX IX_DeletedReservationRecords_DeletedAt
ON DeletedReservationRecords(DeletedAt);
GO
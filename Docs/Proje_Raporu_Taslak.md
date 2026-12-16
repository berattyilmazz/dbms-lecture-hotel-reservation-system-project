# Otel Rezervasyon Sistemi — Proje Raporu (Taslak)

> **Ders:** Veritabanı Yönetim Sistemleri (DBMS)  
> **Proje Adı:** Otel Rezervasyon Sistemi (`HotelReservationDb`)  
> **Veritabanı Yönetim Sistemi:** Microsoft SQL Server / SQL Server LocalDB  
> **Uygulama Platformu:** .NET 8 (`net8.0-windows`) — C# Windows Forms  
> **Ekip Üyeleri:** `[Ekip Üyesi 1 — Ad Soyad / Öğrenci No]`, `[Ekip Üyesi 2 — Ad Soyad / Öğrenci No]`, `[Ekip Üyesi 3 — Ad Soyad / Öğrenci No]`, `[Ekip Üyesi 4 — Ad Soyad / Öğrenci No]`  
> **Tarih:** `[Teslim Tarihi — ör. Aralık 2026]`

---

## 1. Proje Özeti ve Mimari (MS SQL Server + C# WinForms)

### 1.1 Projenin Amacı ve Kapsamı
**Otel Rezervasyon Sistemi**, bir otelin oda tipleri, oda durumları, müşteri kayıtları, rezervasyon yaşam döngüsü, ödeme takibi, kullanıcı yetkilendirmesi, silinen kayıt arşivi, veritabanı yedekleme/geri yükleme ve yönetsel raporlama süreçlerini bütüncül bir ilişkisel veritabanı modeli üzerinde yönetmek amacıyla geliştirilmiştir.

Sistem aşağıdaki temel işlevleri uçtan uca destekler:
- **Kimlik Doğrulama ve Rol/İzin Yönetimi:** İlk kurulumda `Admin` hesabı oluşturma, PBKDF2-SHA256 parola doğrulaması ve kullanıcı bazlı `CanRead`, `CanInsert`, `CanUpdate`, `CanDelete`, `IsActive` yetki kontrolü.
- **Oda Yönetimi:** Oda tipleri (`RoomTypes`) ve fiziksel odaların (`Rooms`) kat, gecelik fiyat ve durum (`Available`, `Reserved`, `Occupied`, `Maintenance`) yönetimi; geçmiş rezervasyonu olan odaların silinmesini engelleyen `INSTEAD OF DELETE` koruması.
- **Rezervasyon ve Ödeme Süreci:** Tarih çakışması kontrolüyle müsait oda sorgulama ve rezervasyon oluşturma (`sp_GetAvailableRooms`, `sp_CreateReservation`), Check-in / Check-out / İptal işlemleri, kısmi veya tam ödeme ekleme ve ödeme tamamlandığında rezervasyon ile oda durumunu otomatik güncelleyen tetikleyiciler (`trigger`).
- **Müşteri Yönetimi, Arşiv ve Dosya İçe/Dışa Aktarma:** Müşteri CRUD işlemleri, `.xlsx` / `.csv` / `.txt` dosyalarından toplu müşteri içe aktarma (`sp_ImportCustomer`) ve dışa aktarma, silinen müşteri ve rezervasyonların transaction bütünlüğü içinde arşiv tablolarına taşınması (`sp_DeleteReservation`, `sp_DeleteCustomer`).
- **Yedekleme ve Geri Yükleme:** `.bak` formatında tam veritabanı yedeği alma ve güvenli geri yükleme.
- **Yönetsel Raporlama ve Çoklu Format Dışa Aktarma:** 5 temel raporun (`sp_SearchReservationsByCustomer`, `sp_GetOccupancyAndRevenueReport`, `vw_MostPreferredRoomTypes`, `vw_PaymentStatusReservations`, `vw_DailyCheckInOutList`) arayüzden filtrelenip görüntülenmesi ve Excel (`.xlsx`), PDF (`.pdf`) ile Word (`.doc`) formatlarında dışa aktarılması.

### 1.2 Teknoloji Yığını ve Katmanlı Mimari

| Katman | Teknoloji / Bileşen | Açıklama |
|---|---|---|
| Veritabanı Motoru | MS SQL Server / LocalDB (`HotelReservationDb`) | İlişkisel şema, filtreli indeksler, `CHECK`/`UNIQUE`/`FK` kısıtlamaları, Trigger, Stored Procedure ve View nesneleri |
| Uygulama Çatısı | .NET 8 (`net8.0-windows`), C# WinForms | Designer dosyası kullanılmadan doğrudan kod ile oluşturulmuş modüler formlar (`Program.Main` -> `LoginForm` -> `MainForm`) |
| Veri Erişim Sürücüsü | `Microsoft.Data.SqlClient` (`5.2.2`) | `Db.Open()` üzerinden bağlantılar (`HOTEL_DB_CONNECTION` ortam değişkeni veya varsayılan `localhost` Windows Authentication) |
| Excel İşlemleri | `ClosedXML` (`0.105.1`) | Müşteri içe/dışa aktarma ve raporların `.xlsx` olarak oluşturulması |
| PDF Üretimi | `QuestPDF` (`2025.7.2`, `LicenseType.Community`) | A4 yatay düzende, Türkçe karakter destekli (`Segoe UI`) ve sayfa numaralı `.pdf` rapor çıktısı |
| Word Üretimi | HTML/Word XML tabanlı `.doc` | UTF-8 BOM + `<meta charset="utf-8" />` ile Türkçe karakter uyumlu yatay `.doc` çıktısı |

#### Uygulama Sınıfları
- **Altyapı ve Güvenlik Servisleri:** `Db.cs`, `UserSession.cs`, `PasswordHelper.cs`, `AuthService.cs`
- **İş ve Dosya Servisleri:** `CustomerFileService.cs`, `ReportService.cs`, `ReportExportService.cs`
- **Kullanıcı Arayüzü Formları (9 Ekran):** `LoginForm.cs`, `MainForm.cs`, `AdminForm.cs`, `BackupRestoreForm.cs`, `RoomForm.cs`, `ReservationForm.cs`, `CustomerForm.cs`, `DeletedRecordsForm.cs`, `ReportsForm.cs`

### 1.3 Güvenlik Tasarımı
- **Parola Saklama (`PasswordHelper.cs`):** Parolalar açık metin olarak tutulmaz; her kullanıcı için 16 bayt rastgele salt üretilerek `Rfc2898DeriveBytes.Pbkdf2` (`SHA256`, `210.000` iterasyon, `32` bayt hash) uygulanır ve `CryptographicOperations.FixedTimeEquals` ile sabit zamanlı doğrulama yapılır. Veritabanında `DATALENGTH(PasswordHash) = 32`, `DATALENGTH(PasswordSalt) = 16` ve `PasswordIterations >= 100000` `CHECK` kısıtlamalarıyla zorlanır.
- **Yetkilendirme:** Kullanıcı oturum bilgileri `UserSession` içinde tutulur; buton erişimleri ve form açılışları `CanRead`, `CanInsert`, `CanUpdate`, `CanDelete` ve `IsAdmin` (`UserName == "Admin"`) bayraklarına göre denetlenir.
- **SQL Injection Koruması:** Tüm dinamik veri erişimlerinde kullanıcı girdileri sorgu metnine eklenmez; `SqlParameter` ve `CommandType.StoredProcedure` kullanılır. `ReportService.ToLikeValue` metodu `LIKE` aramalarında `[`, `%` ve `_` karakterlerini kaçış dizisine çevirerek joker karakter enjeksiyonunu da engeller.

---

## 2. ER Diyagramı ve İlişkisel Şema

### 2.1 SSMS Veritabanı Diyagramı (ER Diyagramı)

> **[EKRAN GÖRÜNTÜSÜ EKLENECEK: SSMS ER Diyagramı]**  
> *SQL Server Management Studio (SSMS) -> `HotelReservationDb` -> `Database Diagrams` -> `New Database Diagram` üzerinden `RoomTypes`, `Rooms`, `Customers`, `Reservations`, `Payments`, `AppUsers`, `DeletedReservationRecords` (ve `DeletedCustomerRecords`) tabloları eklenip tam ekran görüntüsü buraya yerleştirilecektir.*

### 2.2 Kavramsal İlişki Diyagramı (Mermaid)

```mermaid
erDiagram
    RoomTypes ||--o{ Rooms : "sahiptir (RoomTypeId)"
    Rooms ||--o{ Reservations : "ayrilir (RoomId)"
    Customers ||--o{ Reservations : "yapar (CustomerId)"
    Reservations ||--o{ Payments : "icerir (ReservationId)"

    RoomTypes {
        int RoomTypeId PK
        nvarchar Name UK
        nvarchar Description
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
        datetime2 CreatedAt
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

    AppUsers {
        int UserId PK
        nvarchar UserName UK
        varbinary PasswordHash
        varbinary PasswordSalt
        int PasswordIterations
        bit CanRead
        bit CanInsert
        bit CanUpdate
        bit CanDelete
        bit IsActive
        datetime2 CreatedAt
    }

    DeletedReservationRecords {
        bigint DeletedRecordId PK
        int OriginalReservationId
        int CustomerId
        int RoomId
        date CheckInDate
        date CheckOutDate
        decimal TotalAmount
        nvarchar ReservationStatus
        datetime2 DeletedAt
        nvarchar DeletedBy
        nvarchar CustomerName
        nvarchar RoomNumber
        decimal PaidAmount
    }

    DeletedCustomerRecords {
        bigint DeletedRecordId PK
        int OriginalCustomerId
        nvarchar FirstName
        nvarchar LastName
        nvarchar NationalId
        nvarchar PassportNo
        nvarchar Phone
        nvarchar Email
        datetime2 CustomerCreatedAt
        datetime2 DeletedAt
        nvarchar DeletedBy
    }
```

### 2.3 İlişkisel Şema Gösterimi

- **RoomTypes** (**`RoomTypeId`**, `Name`, `Description`, `Capacity`, `BasePrice`)
- **Rooms** (**`RoomId`**, *`RoomTypeId`*, `RoomNumber`, `FloorNumber`, `NightlyPrice`, `Status`)  
  `Rooms.RoomTypeId -> RoomTypes.RoomTypeId`
- **Customers** (**`CustomerId`**, `FirstName`, `LastName`, `NationalId`, `PassportNo`, `Phone`, `Email`, `CreatedAt`)
- **AppUsers** (**`UserId`**, `UserName`, `PasswordHash`, `PasswordSalt`, `PasswordIterations`, `CanRead`, `CanInsert`, `CanUpdate`, `CanDelete`, `IsActive`, `CreatedAt`)
- **Reservations** (**`ReservationId`**, *`CustomerId`*, *`RoomId`*, `CheckInDate`, `CheckOutDate`, `TotalAmount`, `Status`, `CreatedAt`)  
  `Reservations.CustomerId -> Customers.CustomerId`, `Reservations.RoomId -> Rooms.RoomId`
- **Payments** (**`PaymentId`**, *`ReservationId`*, `Amount`, `PaymentDate`, `PaymentMethod`, `Status`)  
  `Payments.ReservationId -> Reservations.ReservationId`
- **DeletedReservationRecords** (**`DeletedRecordId`**, `OriginalReservationId`, `CustomerId`, `RoomId`, `CheckInDate`, `CheckOutDate`, `TotalAmount`, `ReservationStatus`, `DeletedAt`, `DeletedBy`, `CustomerName`*, `RoomNumber`*, `PaidAmount`*)
- **DeletedCustomerRecords** *(05 scripti ile eklenen arşiv tablosu)* (**`DeletedRecordId`**, `OriginalCustomerId`, `FirstName`, `LastName`, `NationalId`, `PassportNo`, `Phone`, `Email`, `CustomerCreatedAt`, `DeletedAt`, `DeletedBy`)

*\* `CustomerName`, `RoomNumber` ve `PaidAmount` sütunları `05_customers_archive_import.sql` ile `DeletedReservationRecords` tablosuna eklenmektedir.*

---

## 3. 7 Tablonun Yapısı, İlişkileri ve Kısıtlamaları

Temel veritabanı şeması `Database_Scripts/01_schema.sql` dosyasında aşağıdaki 7 ana tablo ile tanımlanmıştır.

### 3.1 `RoomTypes` (Oda Tipleri)

| Sütun | Veri Tipi | Zorunluluk / Varsayılan | Kısıtlamalar ve Açıklama |
|---|---|---|---|
| `RoomTypeId` | `INT` | `IDENTITY(1,1) NOT NULL` | `PRIMARY KEY` |
| `Name` | `NVARCHAR(100)` | `NOT NULL` | `UNIQUE`, `CHECK (LEN(LTRIM(RTRIM(Name))) > 0)` |
| `Description` | `NVARCHAR(500)` | `NULL` | Oda tipi açıklaması |
| `Capacity` | `INT` | `NOT NULL` | `CHECK (Capacity > 0)` |
| `BasePrice` | `DECIMAL(12,2)` | `NOT NULL` | `CHECK (BasePrice >= 0)` |

### 3.2 `Rooms` (Odalar)

| Sütun | Veri Tipi | Zorunluluk / Varsayılan | Kısıtlamalar ve Açıklama |
|---|---|---|---|
| `RoomId` | `INT` | `IDENTITY(1,1) NOT NULL` | `PRIMARY KEY` |
| `RoomTypeId` | `INT` | `NOT NULL` | `FOREIGN KEY REFERENCES RoomTypes(RoomTypeId)` |
| `RoomNumber` | `NVARCHAR(20)` | `NOT NULL` | `UNIQUE`, `CHECK (LEN(LTRIM(RTRIM(RoomNumber))) > 0)` |
| `FloorNumber` | `INT` | `NULL` | Kat numarası |
| `NightlyPrice` | `DECIMAL(12,2)` | `NOT NULL` | `CHECK (NightlyPrice >= 0)` |
| `Status` | `NVARCHAR(20)` | `NOT NULL DEFAULT N'Available'` | `CHECK (Status IN (N'Available', N'Reserved', N'Occupied', N'Maintenance'))` |

- **İndeks:** `IX_Rooms_Type_Status ON Rooms(RoomTypeId, Status)`

### 3.3 `Customers` (Müşteriler)

| Sütun | Veri Tipi | Zorunluluk / Varsayılan | Kısıtlamalar ve Açıklama |
|---|---|---|---|
| `CustomerId` | `INT` | `IDENTITY(1,1) NOT NULL` | `PRIMARY KEY` |
| `FirstName` | `NVARCHAR(100)` | `NOT NULL` | `CHECK (LEN(LTRIM(RTRIM(FirstName))) > 0)` |
| `LastName` | `NVARCHAR(100)` | `NOT NULL` | `CHECK (LEN(LTRIM(RTRIM(LastName))) > 0)` |
| `NationalId` | `NVARCHAR(20)` | `NULL` | Boşluk olamaz (`NationalId IS NULL OR LEN(LTRIM(RTRIM(NationalId))) > 0`) |
| `PassportNo` | `NVARCHAR(30)` | `NULL` | Boşluk olamaz (`PassportNo IS NULL OR LEN(LTRIM(RTRIM(PassportNo))) > 0`) |
| `Phone` | `NVARCHAR(30)` | `NULL` | İletişim telefonu |
| `Email` | `NVARCHAR(254)` | `NULL` | E-posta adresi |
| `CreatedAt` | `DATETIME2(0)` | `NOT NULL DEFAULT SYSDATETIME()` | Kayıt oluşturulma zamanı |

- **Ek Tablo Kısıtlaması:** `NationalId` veya `PassportNo` alanlarından en az biri dolu olmalıdır.
- **İndeksler:**
  - `IX_Customers_NationalId` — Filtreli tekil indeks (`WHERE NationalId IS NOT NULL`)
  - `IX_Customers_PassportNo` — Filtreli tekil indeks (`WHERE PassportNo IS NOT NULL`)
  - `IX_Customers_Name ON Customers(LastName, FirstName)`

### 3.4 `AppUsers` (Uygulama Kullanıcıları)

| Sütun | Veri Tipi | Zorunluluk / Varsayılan | Kısıtlamalar ve Açıklama |
|---|---|---|---|
| `UserId` | `INT` | `IDENTITY(1,1) NOT NULL` | `PRIMARY KEY` |
| `UserName` | `NVARCHAR(100)` | `NOT NULL` | `COLLATE Latin1_General_100_CI_AS UNIQUE`, boşluk olamaz `CHECK` |
| `PasswordHash` | `VARBINARY(32)` | `NOT NULL` | `CHECK (DATALENGTH(PasswordHash) = 32)` |
| `PasswordSalt` | `VARBINARY(16)` | `NOT NULL` | `CHECK (DATALENGTH(PasswordSalt) = 16)` |
| `PasswordIterations` | `INT` | `NOT NULL` | `CHECK (PasswordIterations >= 100000)` |
| `CanRead` | `BIT` | `NOT NULL DEFAULT 0` | Okuma yetkisi |
| `CanInsert` | `BIT` | `NOT NULL DEFAULT 0` | Ekleme yetkisi |
| `CanUpdate` | `BIT` | `NOT NULL DEFAULT 0` | Güncelleme yetkisi |
| `CanDelete` | `BIT` | `NOT NULL DEFAULT 0` | Silme yetkisi |
| `IsActive` | `BIT` | `NOT NULL DEFAULT 1` | Aktif/Pasif hesap durumu |
| `CreatedAt` | `DATETIME2(0)` | `NOT NULL DEFAULT SYSDATETIME()` | Oluşturulma zamanı |

### 3.5 `Reservations` (Rezervasyonlar)

| Sütun | Veri Tipi | Zorunluluk / Varsayılan | Kısıtlamalar ve Açıklama |
|---|---|---|---|
| `ReservationId` | `INT` | `IDENTITY(1,1) NOT NULL` | `PRIMARY KEY` |
| `CustomerId` | `INT` | `NOT NULL` | `FOREIGN KEY REFERENCES Customers(CustomerId)` |
| `RoomId` | `INT` | `NOT NULL` | `FOREIGN KEY REFERENCES Rooms(RoomId)` |
| `CheckInDate` | `DATE` | `NOT NULL` | Giriş tarihi |
| `CheckOutDate` | `DATE` | `NOT NULL` | Çıkış tarihi (`CHECK (CheckOutDate > CheckInDate)`) |
| `TotalAmount` | `DECIMAL(12,2)` | `NOT NULL` | `CHECK (TotalAmount >= 0)` |
| `Status` | `NVARCHAR(20)` | `NOT NULL DEFAULT N'Reserved'` | `CHECK (Status IN (N'Reserved', N'CheckedIn', N'Completed', N'Cancelled'))` |
| `CreatedAt` | `DATETIME2(0)` | `NOT NULL DEFAULT SYSDATETIME()` | Kayıt zamanı |

- **İndeksler:**
  - `IX_Reservations_Room_Dates ON Reservations(RoomId, CheckInDate, CheckOutDate)`
  - `IX_Reservations_Customer ON Reservations(CustomerId)`

### 3.6 `Payments` (Ödemeler)

| Sütun | Veri Tipi | Zorunluluk / Varsayılan | Kısıtlamalar ve Açıklama |
|---|---|---|---|
| `PaymentId` | `INT` | `IDENTITY(1,1) NOT NULL` | `PRIMARY KEY` |
| `ReservationId` | `INT` | `NOT NULL` | `FOREIGN KEY REFERENCES Reservations(ReservationId)` |
| `Amount` | `DECIMAL(12,2)` | `NOT NULL` | `CHECK (Amount > 0)` |
| `PaymentDate` | `DATETIME2(0)` | `NOT NULL DEFAULT SYSDATETIME()` | Ödeme zamanı |
| `PaymentMethod` | `NVARCHAR(30)` | `NULL` | Ödeme yöntemi (`Cash`, `Credit Card`, `Bank Transfer` vb.) |
| `Status` | `NVARCHAR(20)` | `NOT NULL DEFAULT N'Pending'` | `CHECK (Status IN (N'Pending', N'Completed', N'Cancelled'))` |

- **İndeks:** `IX_Payments_Reservation ON Payments(ReservationId)`

### 3.7 `DeletedReservationRecords` (Silinen Rezervasyon Kayıtları Arşivi)

| Sütun | Veri Tipi | Zorunluluk / Varsayılan | Kısıtlamalar ve Açıklama |
|---|---|---|---|
| `DeletedRecordId` | `BIGINT` | `IDENTITY(1,1) NOT NULL` | `PRIMARY KEY` |
| `OriginalReservationId` | `INT` | `NOT NULL` | Silinen rezervasyonun eski ID'si |
| `CustomerId` | `INT` | `NOT NULL` | Arşiv kaydı olduğu için FK tanımlı değildir |
| `RoomId` | `INT` | `NOT NULL` | Arşiv kaydı olduğu için FK tanımlı değildir |
| `CheckInDate` | `DATE` | `NOT NULL` | Giriş tarihi |
| `CheckOutDate` | `DATE` | `NOT NULL` | Çıkış tarihi |
| `TotalAmount` | `DECIMAL(12,2)` | `NOT NULL` | Toplam rezervasyon tutarı |
| `ReservationStatus` | `NVARCHAR(20)` | `NOT NULL` | Silinmeden önceki durum |
| `DeletedAt` | `DATETIME2(0)` | `NOT NULL DEFAULT SYSDATETIME()` | Silinme tarihi |
| `DeletedBy` | `NVARCHAR(100)` | `NOT NULL` | `CHECK (LEN(LTRIM(RTRIM(DeletedBy))) > 0)` |

- **İndeks:** `IX_DeletedReservationRecords_DeletedAt ON DeletedReservationRecords(DeletedAt)`

> **05 Scripti ile Eklenen Arşiv Genişletmesi (`05_customers_archive_import.sql`):**  
> Müşteri veya oda sonradan silinse dahi arşiv ekranının okunabilir kalması için `DeletedReservationRecords` tablosuna `CustomerName NVARCHAR(201)`, `RoomNumber NVARCHAR(20)` ve `PaidAmount DECIMAL(12,2)` sütunları eklenmiştir. Ayrıca silinen müşterilerin saklanması için `DeletedCustomerRecords` tablosu (`DeletedRecordId`, `OriginalCustomerId`, `FirstName`, `LastName`, `NationalId`, `PassportNo`, `Phone`, `Email`, `CustomerCreatedAt`, `DeletedAt`, `DeletedBy` ve `IX_DeletedCustomerRecords_DeletedAt`) oluşturulmuştur.

---

## 4. Trigger, Stored Procedure ve 5 Rapor Sorgusunun Açıklaması

### 4.1 Trigger Nesneleri (`04_rooms_reservations.sql`)

| Trigger Adı | Tablo ve Olay | Görevi ve İş Mantığı |
|---|---|---|
| `trg_AfterInsert_Reservation` | `Reservations` — `AFTER INSERT` | Yeni eklenen rezervasyon `Reserved` durumundaysa ve ilgili oda `Available` durumundaysa odanın durumunu `Reserved` olarak günceller (`Occupied` veya `Maintenance` odalara dokunmaz). |
| `trg_AfterUpdateDelete_Reservation` | `Reservations` — `AFTER UPDATE, DELETE` | `Maintenance` dışındaki etkilenen odaların durumunu mevcut rezervasyonlara göre yeniden hesaplar: aktif `CheckedIn` varsa `Occupied`, aksi halde `Reserved` varsa `Reserved`, hiçbiri yoksa `Available` yapar. |
| `trg_AfterUpdate_Payment` | `Payments` — `AFTER UPDATE` | `Status` sütunu `Completed` olarak güncellendiğinde, bağlı rezervasyon `CheckedIn` ise ve tamamlanan ödemelerin toplamı `TotalAmount` tutarını karşılıyorsa rezervasyonu otomatik `Completed` yapar (ardından `trg_AfterUpdateDelete_Reservation` odayı `Available` durumuna döndürür). |
| `trg_InsteadOfDelete_Room` | `Rooms` — `INSTEAD OF DELETE` | Odanın aktif (`Reserved`, `CheckedIn`) veya geçmiş rezervasyonu varsa `RAISERROR` ile silmeyi engeller (geçmiş kaydı olan odalar için `Maintenance` önerir); hiçbir rezervasyonu yoksa silme işlemini gerçekleştirir. |

### 4.2 Operasyonel Stored Procedure Nesneleri (`04` ve `05` Scriptleri)

- **`sp_GetAvailableRooms (@CheckInDate DATE, @CheckOutDate DATE)`:** `Maintenance` durumunda olmayan ve belirtilen tarih aralığı ile çakışan aktif (`Reserved`, `CheckedIn`) rezervasyonu bulunmayan odaları `RoomTypes` bilgileriyle döndürür.
- **`sp_CreateReservation (@CustomerId INT, @RoomId INT, @CheckInDate DATE, @CheckOutDate DATE)`:** Tarih sırasını, odanın varlığını, bakım durumunu ve tarih çakışmasını doğrular; `DATEDIFF(DAY, @CheckInDate, @CheckOutDate) * NightlyPrice` ile toplam tutarı hesaplayıp kaydı ekler ve `SCOPE_IDENTITY()` ile yeni `ReservationId` değerini döndürür.
- **`sp_DeleteReservation (@ReservationId INT, @DeletedBy NVARCHAR(100))`:** `UPDLOCK, HOLDLOCK` ile eşzamanlı değişikliği kilitleyerek `CheckedIn` misafirlerin silinmesini engeller (`THROW 50011`). Tek bir `TRANSACTION` içinde önce `DeletedReservationRecords` tablosuna arşivler, ardından `Payments` ve `Reservations` kayıtlarını siler.
- **`sp_DeleteCustomer (@CustomerId INT, @DeletedBy NVARCHAR(100))`:** Aktif (`Reserved`, `CheckedIn`) rezervasyonu olan müşterinin silinmesini engeller (`THROW 50021`). Tek transaction içinde geçmiş rezervasyonları `DeletedReservationRecords`'a, müşteriyi `DeletedCustomerRecords`'a kopyalar ve FK sırasına göre `Payments` -> `Reservations` -> `Customers` silme işlemini yapar.
- **`sp_ImportCustomer (@FirstName, @LastName, @NationalId, @PassportNo, @Phone, @Email, @Result OUTPUT)`:** Dosyadan içe aktarılan her müşteri satırı için ad/soyad, kimlik/pasaport zorunluluğu, 11 haneli TC kimlik doğrulaması (`NationalId`), sütun uzunluğu ve tekillik kontrollerini yapar; satır eklenirse `@Result = N'Added'`, aksi halde atlanma sebebini döndürür.

### 4.3 Yedekleme ve Geri Yükleme Scriptleri (`02_backup.sql`, `03_restore.sql`)
- `02_backup.sql`: `BACKUP DATABASE HotelReservationDb TO DISK = ... WITH INIT, CHECKSUM, STATS = 10` komutuyla doğrulamalı tam yedek alır.
- `03_restore.sql`: Yanlışlıkla çalıştırılmayı önleyen `DECLARE @Proceed BIT = 0` korumasıyla veritabanını `SINGLE_USER WITH ROLLBACK IMMEDIATE` moduna alıp `RESTORE DATABASE ... WITH REPLACE, CHECKSUM, STATS = 10` ile geri yükler ve `TRY/CATCH` bloğu içinde tekrar `MULTI_USER` moduna döndürür.

### 4.4 5 Rapor Sorgusunun Açıklaması (`Database_Scripts/06_reports.sql`)

`06_reports.sql` dosyası tüm nesneleri `GO` bloklarıyla ayırarak ve `CREATE OR ALTER` kullanarak tekrar çalıştırılabilir şekilde sunar:

1. **`sp_SearchReservationsByCustomer` (Stored Procedure)**
   - **Parametreler:** `@FirstName NVARCHAR(100) = NULL`, `@LastName NVARCHAR(100) = NULL`, `@FullName NVARCHAR(201) = NULL` (tümü isteğe bağlıdır).
   - **İşleyiş:** Boş metinler `NULLIF(LTRIM(RTRIM(...)), N'')` ile `NULL` kabul edilir. `Reservations`, `Customers`, `Rooms` ve `RoomTypes` tabloları birleştirilir; `OUTER APPLY` ile yalnızca `Completed` durumundaki ödemelerin toplamı (`PaidAmount`) ve kalan bakiye (`RemainingAmount`) hesaplanır. Parametrelerin kombinasyonuna göre `LIKE N'%' + ... + N'%'` araması yapılır; hiç parametre verilmezse tüm rezervasyon geçmişi listelenir. Dinamik parametre kombinasyonlarında doğru yürütme planı seçimi için `OPTION (RECOMPILE)` kullanılmıştır.
   - **Örnek Çağrı:** `EXEC sp_SearchReservationsByCustomer @LastName = N'Yılmaz';`

2. **`sp_GetOccupancyAndRevenueReport` (Stored Procedure)**
   - **Parametreler:** `@StartDate DATE`, `@EndDate DATE` (her iki tarih de aralığa dahildir; `@EndDate < @StartDate` durumunda `RAISERROR` verir).
   - **İşleyiş:** `@PeriodEnd = DATEADD(DAY, 1, @EndDate)` sınırı ile dönem içi gece sayıları (`NightsInPeriod`) geçici `#PeriodReservations` tablosunda hesaplanır. Aralığın dışına taşan rezervasyonların yalnızca aralık içine düşen geceleri ve o gecelere oranlanmış `RoomRevenue` değeri hesaba katılır (`Cancelled` rezervasyonlar hariç tutulur).
   - **Çıktı (2 Sonuç Kümesi):**
     1. *Genel Özet:* `StartDate`, `EndDate`, `DayCount`, `TotalRooms`, `AvailableRoomNights`, `OccupiedRoomNights`, `OccupancyRatePercent`, `ReservationCount`, `RoomRevenue`, `CollectedRevenue` (dönemde `Completed` ödemeler), `PendingPayments` (dönemde `Pending` ödemeler).
     2. *Oda Tiplerine Göre Kırılım:* Her `RoomType` için `RoomCount`, `AvailableRoomNights`, `OccupiedRoomNights`, `OccupancyRatePercent`, `ReservationCount` ve `RoomRevenue`.
   - **Örnek Çağrı:** `EXEC sp_GetOccupancyAndRevenueReport '2026-12-01', '2026-12-31';`

3. **`vw_MostPreferredRoomTypes` (View)**
   - **İşleyiş:** Her oda tipi (`RoomTypes`) için `CROSS APPLY` ile toplam oda sayısını (`RoomCount`), iptal edilmemiş rezervasyon sayısını (`ReservationCount`), toplam gece sayısını (`TotalNights`) ve toplam geliri (`TotalRevenue`) hesaplar. Pencere fonksiyonlarıyla toplam rezervasyon içindeki yüzde payı (`ReservationSharePercent`) ve `RANK()` sıralaması (`PreferenceRank`) üretir. Ayrıca `OUTER APPLY (SELECT TOP (1) ...)` ile o tipte en çok tercih edilen oda numarasını (`MostPreferredRoomNumber`) ve rezervasyon adedini (`MostPreferredRoomReservationCount`) getirir.
   - **Örnek Kullanım:** `SELECT * FROM vw_MostPreferredRoomTypes ORDER BY PreferenceRank, RoomType;`

4. **`vw_PaymentStatusReservations` (View)**
   - **İşleyiş:** İptal edilmemiş rezervasyonları müşteri, oda ve ödeme özetleriyle birleştirir. `CROSS APPLY` ile `Completed` ödemelerin toplamını (`PaidAmount`), `Pending` ödemelerin toplamını (`PendingPaymentAmount`), ödeme sayısını ve son ödeme tarihini alır (`Cancelled` ödemeler sayılmaz). `RemainingAmount` hesaplanır ve `PaidAmount >= TotalAmount` ise `PaymentStatus = N'Completed'`, aksi halde `N'Pending'` olarak etiketlenir.
   - **Örnek Kullanım:** `SELECT * FROM vw_PaymentStatusReservations WHERE PaymentStatus = N'Pending';`

5. **`vw_DailyCheckInOutList` (View)**
   - **İşleyiş:** Sunucunun güncel tarihine (`CAST(SYSDATETIME() AS DATE)`) göre bugün giriş veya çıkış yapacak kayıtları `UNION ALL` ile birleştirir:
     - `Check-in`: `CheckInDate = bugün` ve durumu `Reserved` (`MovementStatus = N'Waiting'`) veya `CheckedIn` (`MovementStatus = N'Done'`).
     - `Check-out`: `CheckOutDate = bugün` ve durumu `CheckedIn` (`MovementStatus = N'Waiting'`) veya `Completed` (`MovementStatus = N'Done'`).
   - **Örnek Kullanım:** `SELECT * FROM vw_DailyCheckInOutList ORDER BY MovementType, RoomNumber;`

---

## 5. Raporlama Ekranı ve PDF/XLSX/DOC Dışa Aktarma Modülü Özeti

### 5.1 Raporlama Ekranı (`App_Source/HotelReservation/ReportsForm.cs`)
- **Rapor Seçimi (`cmbReport`):** `06_reports.sql` içindeki 5 raporu listeleyen `ComboBox` (`DropDownList`) ve seçili rapora göre güncellenen açıklama etiketi (`lblDescription`).
- **Dinamik Filtre Kontrolü (`UpdateFilters`):**
  - Rapor 1 seçildiğinde `txtFirstName` ve `txtLastName` aktif olur (diğer filtreler pasif).
  - Rapor 2 seçildiğinde `dtStart` ve `dtEnd` (`DateTimePicker`) aktif olur (varsayılan olarak içinde bulunulan ayın ilk ve son günü seçili gelir).
  - Rapor 3, 4 ve 5 (`View` sorguları) seçildiğinde tüm parametre kutuları pasif hale gelir.
- **Sonuç Görünümü (`gridResult`, `gridDetail`):** `Get Report` butonu seçili raporu getirir. Rapor 2 iki sonuç kümesi döndürdüğü için üstte Genel Özet (`gridResult`), altta Oda Tiplerine Göre Kırılım (`gridDetail`) olmak üzere çift tablolu düzene geçer; diğer raporlarda tek büyük `DataGridView` gösterilir. Ondalık sütunlar `N2` biçiminde sağa dayalı, tarih sütunları saat bilgisine göre `d` veya `g` formatında gösterilir.
- **Dışa Aktarma Butonları:** Alt kısımda `UserSession.CanRead` yetkisine bağlı `Excel'e Aktar (XLSX)`, `PDF'e Aktar` ve `Word'e Aktar (DOC)` butonları yer alır. Tablo boşsa kullanıcıya `MessageBoxIcon.Warning` uyarısı gösterilir; doluysa `SaveFileDialog` ile kayıt yolu seçtirilir ve işlem sonunda başarı/hata mesajı verilir.

### 5.2 Veri Erişim Katmanı (`App_Source/HotelReservation/ReportService.cs`)
- `SearchReservationsByCustomer`, `GetOccupancyAndRevenue`, `GetMostPreferredRoomTypes`, `GetPaymentStatusReservations` ve `GetDailyCheckInOutList` metotlarını barındırır.
- Stored procedure çağrıları `CommandType.StoredProcedure` ve tipli `SqlParameter` (`SqlDbType.NVarChar`, `SqlDbType.Date`) ile yapılır.
- `ReadTables` yardımcı metodu birden fazla sonuç kümesi döndüren prosedürleri (`sp_GetOccupancyAndRevenueReport`) tek seferde `List<DataTable>` olarak okur.

### 5.3 Dışa Aktarma Servisi (`App_Source/HotelReservation/ReportExportService.cs`)
- Çok bölümlü raporları desteklemek için `ReportExportSection(string Title, DataTable Table)` yapısını kullanır; boş veri gelirse `InvalidOperationException` fırlatır.
- **Excel (`ExportToExcel`):** `ClosedXML` (`XLWorkbook`) kullanarak her bölümü ayrı bir çalışma sayfasına (31 karakter sınırlı benzersiz sayfa adlarıyla) yazar, başlık ve tarih ekler, sayı/tarih sütunlarını biçimlendirir ve `AdjustToContents()` uygular.
- **PDF (`ExportToPdf`):** `QuestPDF` (`LicenseType.Community`) ile A4 yatay sayfada (`PageSizes.A4.Landscape()`), Türkçe karakter destekli `Segoe UI` yazı tipiyle, sütun sayısına göre uyarlanabilir yazı tipi boyutu (`6.5pt`–`9.5pt`) ve sütun ağırlıklarıyla taşma olmadan tablo oluşturur; alt bilgide `Sayfa X / Y` numaralandırması yer alır.
- **Word (`ExportToWord`):** Ek bağımlılık gerektirmeyen HTML + Word XML (`xmlns:o`, `xmlns:w`) uyumlu `.doc` dosyası üretir. `WebUtility.HtmlEncode` ile HTML güvenliği sağlar, yatay sayfa CSS'i (`@page Section1`) ve UTF-8 BOM (`new UTF8Encoding(true)`) + `<meta charset="utf-8" />` kullanarak Microsoft Word'de Türkçe karakterlerin bozulmamasını garanti eder.

---

## 6. Ekip Birleştirme (Merge) Notları

Bu modüle ait dosyalar mevcut ekip dallarıyla (`origin/ibrahim` vb.) çakışmayacak şekilde bağımsız dosyalar olarak hazırlanmıştır:
- `Database_Scripts/06_reports.sql`
- `App_Source/HotelReservation/ReportsForm.cs`
- `App_Source/HotelReservation/ReportService.cs`
- `App_Source/HotelReservation/ReportExportService.cs`
- `Docs/Proje_Raporu_Taslak.md`

### 6.1 Veritabanı Scriptlerinin Çalıştırma Sırası
1. `Database_Scripts/01_schema.sql` *(yalnızca yeni veritabanında bir kez)*
2. `Database_Scripts/04_rooms_reservations.sql`
3. `Database_Scripts/05_customers_archive_import.sql`
4. `Database_Scripts/06_reports.sql`
*(Yedekleme ve geri yükleme için `02_backup.sql` ve `03_restore.sql` ihtiyaca göre çalıştırılır.)*

### 6.2 `HotelReservation.csproj` Güncellemesi
`origin/ibrahim` branch'indeki `HotelReservation.csproj` dosyasında `Microsoft.Data.SqlClient` (`5.2.2`) ve `ClosedXML` (`0.105.1`) zaten mevcuttur. PDF dışa aktarma için `<ItemGroup>` bloğuna yalnızca şu satır eklenmelidir:

```xml
    <!-- Raporları PDF (.pdf) olarak dışa aktarmak için kullanılır. -->
    <PackageReference Include="QuestPDF" Version="2025.7.2" />
```

### 6.3 `MainForm.cs` Entegrasyon Kodu
`App_Source/HotelReservation/MainForm.cs` içinde pencere yüksekliği `Size = new Size(500, 380);` olarak güncellenip `Reports` butonu aşağıdaki şekilde eklenmelidir:

```csharp
// MainForm() yapıcı metodu içinde:
Button btnReports = new Button();
btnReports.Text = "Reports";
btnReports.Location = new Point(30, 280);
btnReports.Width = 180;
btnReports.Height = 35;
btnReports.Enabled = UserSession.CanRead;
btnReports.Click += ReportsButton_Click;

Controls.Add(btnReports);

// MainForm sınıfı içinde olay metodu:
private void ReportsButton_Click(object? sender, EventArgs e)
{
    using ReportsForm reportsForm = new ReportsForm();
    reportsForm.ShowDialog(this);
}
```

---

## 7. Uygulama Ekran Görüntüleri Bölümü

> *Final PDF oluşturulmadan önce aşağıdaki her başlık için çalışan uygulamadan alınan güncel ekran görüntüleri yerleştirilecektir.*

### 7.1 Giriş, Ana Menü ve Yönetim Ekranları
- **Şekil 1 — Giriş Ekranı (`LoginForm`):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: LoginForm — Kullanıcı adı/parola girişi ve Initial Admin Setup]`
- **Şekil 2 — Ana Menü (`MainForm`):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: MainForm — Reports butonu entegre edilmiş ana menü]`
- **Şekil 3 — Kullanıcı Yönetimi (`AdminForm`):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: AdminForm — Kullanıcı oluşturma ve Read/Insert/Update/Delete yetkileri]`
- **Şekil 4 — Yedekleme ve Geri Yükleme (`BackupRestoreForm`):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: BackupRestoreForm — .bak yedek alma / geri yükleme]`

### 7.2 Oda, Rezervasyon, Müşteri ve Arşiv Ekranları
- **Şekil 5 — Oda Yönetimi (`RoomForm`):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: RoomForm — Oda listesi, durum ve bakım yönetimi]`
- **Şekil 6 — Rezervasyon ve Ödeme Ekranı (`ReservationForm`):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: ReservationForm — Müsait oda bulma, Check-in/Check-out ve ödeme tamamlama]`
- **Şekil 7 — Müşteri Yönetimi (`CustomerForm`):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: CustomerForm — Müşteri CRUD, arama ve XLSX/CSV/TXT içe-dışa aktarma]`
- **Şekil 8 — Silinen Kayıtlar Arşivi (`DeletedRecordsForm`):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: DeletedRecordsForm — DeletedReservationRecords ve DeletedCustomerRecords tabloları]`

### 7.3 Raporlama Ekranı ve Dışa Aktarılan Dosya Çıktıları
- **Şekil 9 — Rapor 1 (`sp_SearchReservationsByCustomer`):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: ReportsForm — Ad/Soyad kutuları aktifken müşteri rezervasyon geçmişi]`
- **Şekil 10 — Rapor 2 (`sp_GetOccupancyAndRevenueReport`):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: ReportsForm — DateTimePicker tarih aralığı ile Genel Özet + Oda Tipi Kırılımı çift tablosu]`
- **Şekil 11 — Rapor 3, 4 ve 5 (`View` Raporları):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: ReportsForm — En çok tercih edilen oda tipleri / Ödeme durumu / Günlük Check-in & Check-out]`
- **Şekil 12 — Dışa Aktarma Başarı Mesajı ve Excel Çıktısı (`.xlsx`):**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: SaveFileDialog başarı mesajı ve Excel'de açılmış rapor]`
- **Şekil 13 — PDF (`.pdf`) ve Word (`.doc`) Çıktıları:**  
  `[EKRAN GÖRÜNTÜSÜ EKLENECEK: QuestPDF ile üretilmiş PDF sayfası ve Word'de açılmış .doc raporu]`

---

## 8. DVD Teslim Klasör Yapısı ve Kontrol Listesi

### 8.1 Önerilen DVD Teslim Klasör Yapısı

```text
HotelReservationSystem_DVD/
├── App_Source/
│   └── HotelReservation/
│       ├── HotelReservation.csproj          (QuestPDF 2025.7.2 + ClosedXML 0.105.1 + SqlClient 5.2.2)
│       ├── Program.cs
│       ├── Db.cs
│       ├── UserSession.cs
│       ├── PasswordHelper.cs
│       ├── AuthService.cs
│       ├── CustomerFileService.cs
│       ├── ReportService.cs
│       ├── ReportExportService.cs
│       ├── LoginForm.cs
│       ├── MainForm.cs                      (Reports butonu entegre edilmiş)
│       ├── AdminForm.cs
│       ├── BackupRestoreForm.cs
│       ├── RoomForm.cs
│       ├── ReservationForm.cs
│       ├── CustomerForm.cs
│       ├── DeletedRecordsForm.cs
│       └── ReportsForm.cs
├── Database_Scripts/
│   ├── 01_schema.sql
│   ├── 02_backup.sql
│   ├── 03_restore.sql
│   ├── 04_rooms_reservations.sql
│   ├── 05_customers_archive_import.sql
│   └── 06_reports.sql
├── Database_Backup/
│   └── HotelReservationDb.bak               (Örnek verilerle dolu güncel tam veritabanı yedeği)
├── Docs/
│   ├── Setup.md
│   └── Samples/
│       └── customers_sample.csv
└── Report/
    └── Otel_Rezervasyon_Sistemi_Proje_Raporu.pdf
```

### 8.2 Teslim Öncesi Kontrol Listesi

- [ ] **Branch Birleştirme ve Derleme:** Tüm ekip dalları (`berat`, `arda`, `ibrahim` ve raporlama modülü) `main` üzerinde birleştirildi; `HotelReservation.csproj` içine `QuestPDF 2025.7.2` eklendi, `MainForm.cs` içine `Reports` butonu eklendi ve `dotnet build` hatasız/uyarısız tamamlandı.
- [ ] **Veritabanı Kurulumu ve Test:** Temiz bir SQL Server örneğinde sırasıyla `01_schema.sql`, `04_rooms_reservations.sql`, `05_customers_archive_import.sql` ve `06_reports.sql` hatasız çalıştırıldı; örnek müşteri, oda, rezervasyon ve ödeme verileri girildi.
- [ ] **Tüm Özelliklerin Uçtan Uca Doğrulanması:** Giriş, yetki kontrolü, oda/rezervasyon/ödeme akışı, müşteri içe/dışa aktarma, arşivleme, 5 rapor sorgusu ve Excel/PDF/Word dışa aktarma çıktıları (Türkçe karakterler dahil) test edildi.
- [ ] **Veritabanı Yedeği (`.bak`):** Örnek veriler yüklendikten sonra `02_backup.sql` veya `BackupRestoreForm` kullanılarak `HotelReservationDb.bak` oluşturuldu ve `03_restore.sql` ile geri yüklenebildiği doğrulandı.
- [ ] **Görseller ve ER Diyagramı:** SSMS ER diyagramı ile Bölüm 7'deki tüm uygulama/çıktı ekran görüntüleri rapora eklendi ve kapak bilgilerindeki ekip üyesi/tarih yer tutucuları dolduruldu.
- [ ] **PDF Proje Raporu:** `Docs/Proje_Raporu_Taslak.md` tamamlanıp `Otel_Rezervasyon_Sistemi_Proje_Raporu.pdf` olarak dışa aktarıldı.
- [ ] **DVD / Arşiv Paket Doğrulaması:** `App_Source`, `Database_Scripts`, `Database_Backup/HotelReservationDb.bak` ve `Report/Otel_Rezervasyon_Sistemi_Proje_Raporu.pdf` dosyalarının eksiksiz olduğu ve `bin/` / `obj/` gibi gereksiz derleme klasörlerinin DVD'de şişkinlik yaratmadığı kontrol edildi.

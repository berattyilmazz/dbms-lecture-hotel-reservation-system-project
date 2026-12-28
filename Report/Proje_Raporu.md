# Otel Rezervasyon Sistemi — Proje Raporu

> **Ders:** Veritabanı Yönetim Sistemleri (DBMS)  
> **Proje Adı:** Otel Rezervasyon Sistemi (`HotelReservationDb`)  
> **Veritabanı Yönetim Sistemi:** Microsoft SQL Server / SQL Server LocalDB  
> **Uygulama Platformu:** .NET 8 (`net8.0-windows`) — C# Windows Forms  
> **Ekip Üyeleri:** Berat Yılmaz `[Öğrenci No]`, Arda `[Soyad / Öğrenci No]`, İbrahim `[Soyad / Öğrenci No]`, Rahman `[Soyad / Öğrenci No]`  
> **Tarih:** Aralık 2026

---

## 1. Proje Özeti ve Mimari (MS SQL Server + C# WinForms)

### 1.1 Projenin Amacı ve Kapsamı
**Otel Rezervasyon Sistemi**, bir otelin oda tipleri, oda durumları, müşteri kayıtları, rezervasyon yaşam döngüsü, ödeme takibi, kullanıcı yetkilendirmesi, silinen kayıt arşivi, veritabanı yedekleme/geri yükleme ve yönetsel raporlama süreçlerini bütüncül bir ilişkisel veritabanı modeli üzerinde yönetmek amacıyla geliştirilmiştir.

Sistem aşağıdaki temel işlevleri uçtan uca destekler:
- **Kimlik Doğrulama ve Rol/İzin Yönetimi:** İlk kurulumda `Admin` hesabı oluşturma, PBKDF2-SHA256 parola doğrulaması, Admin tarafından kullanıcı ekleme/silme, hesabı aktif/pasif yapma, parola değiştirme ve kullanıcı bazlı `CanRead`, `CanInsert`, `CanUpdate`, `CanDelete`, `IsActive` yetki kontrolü.
- **Oda Yönetimi:** Oda tipleri (`RoomTypes`) ve fiziksel odaların (`Rooms`) kat, gecelik fiyat ve durum (`Available`, `Reserved`, `Occupied`, `Maintenance`) yönetimi; geçmiş rezervasyonu olan odaların silinmesini engelleyen `INSTEAD OF DELETE` koruması.
- **Rezervasyon ve Ödeme Süreci:** Tarih çakışması kontrolüyle müsait oda sorgulama ve rezervasyon oluşturma (`sp_GetAvailableRooms`, `sp_CreateReservation`), Check-in / Check-out / İptal işlemleri, kısmi veya tam ödeme ekleme ve ödeme tamamlandığında rezervasyon ile oda durumunu otomatik güncelleyen tetikleyiciler (`trigger`).
- **Müşteri Yönetimi, Arşiv ve Dosya İçe/Dışa Aktarma:** Müşteri CRUD işlemleri, `.xlsx` / `.csv` / `.txt` dosyalarından toplu müşteri içe aktarma (`sp_ImportCustomer`) ve dışa aktarma, silinen müşteri ve rezervasyonların transaction bütünlüğü içinde arşiv tablolarına taşınması (`sp_DeleteReservation`, `sp_DeleteCustomer`).
- **Yedekleme ve Geri Yükleme:** `.bak` formatında tam veritabanı yedeği alma ve güvenli geri yükleme.
- **Yönetsel Raporlama ve Excel'e Aktarma:** 5 temel raporun (`sp_SearchReservationsByCustomer`, `sp_GetOccupancyAndRevenueReport`, `vw_MostPreferredRoomTypes`, `vw_PaymentStatusReservations`, `vw_DailyCheckInOutList`) arayüzden filtrelenip görüntülenmesi ve ekrandaki raporun Excel (`.xlsx`) dosyası olarak kaydedilmesi.

### 1.2 Teknoloji Yığını ve Katmanlı Mimari

| Katman | Teknoloji / Bileşen | Açıklama |
|---|---|---|
| Veritabanı Motoru | MS SQL Server / LocalDB (`HotelReservationDb`) | İlişkisel şema, filtreli indeksler, `CHECK`/`UNIQUE`/`FK` kısıtlamaları, Trigger, Stored Procedure ve View nesneleri |
| Uygulama Çatısı | .NET 8 (`net8.0-windows`), C# WinForms | Designer dosyası kullanılmadan doğrudan kod ile oluşturulmuş modüler formlar (`Program.Main` -> `LoginForm` -> `MainForm`) |
| Veri Erişim Sürücüsü | `Microsoft.Data.SqlClient` (`5.2.2`) | `Db.Open()` üzerinden bağlantılar (`HOTEL_DB_CONNECTION` ortam değişkeni veya varsayılan `localhost` Windows Authentication) |
| Excel İşlemleri | `ClosedXML` (`0.105.1`) | Müşteri içe/dışa aktarma ve raporların `.xlsx` olarak oluşturulması |

#### Uygulama Sınıfları
- **Altyapı ve Güvenlik Servisleri:** `Db.cs`, `UserSession.cs`, `PasswordHelper.cs`, `AuthService.cs`
- **İş ve Dosya Servisleri:** `CustomerFileService.cs`, `ReportService.cs`, `ReportExportService.cs`, `DashboardService.cs`
- **Kullanıcı Arayüzü Formları (9 Ekran):** `LoginForm.cs`, `MainForm.cs`, `AdminForm.cs`, `BackupRestoreForm.cs`, `RoomForm.cs`, `ReservationForm.cs`, `CustomerForm.cs`, `DeletedRecordsForm.cs`, `ReportsForm.cs`
- **Ortak Arayüz Bileşenleri:** `DeskForm.cs`, `HotelWindow.cs`, `HotelTheme.cs`, `HotelNotice.cs`, `HotelPickers.cs`, `DirectoryPage.cs`, `Language.cs` (Türkçe/İngilizce arayüz)

### 1.3 Güvenlik Tasarımı
- **Parola Saklama (`PasswordHelper.cs`):** Parolalar açık metin olarak tutulmaz; her kullanıcı için 16 bayt rastgele salt üretilerek `Rfc2898DeriveBytes.Pbkdf2` (`SHA256`, `210.000` iterasyon, `32` bayt hash) uygulanır ve `CryptographicOperations.FixedTimeEquals` ile sabit zamanlı doğrulama yapılır. Veritabanında `DATALENGTH(PasswordHash) = 32`, `DATALENGTH(PasswordSalt) = 16` ve `PasswordIterations >= 100000` `CHECK` kısıtlamalarıyla zorlanır.
- **Yetkilendirme:** Kullanıcı oturum bilgileri `UserSession` içinde tutulur; buton erişimleri ve form açılışları `CanRead`, `CanInsert`, `CanUpdate`, `CanDelete` ve `IsAdmin` (`UserName == "Admin"`) bayraklarına göre denetlenir.
- **Kullanıcı Yönetimi (`AdminForm.cs`, `AuthService.cs`):** Yalnızca `Admin` kullanıcı ekleyebilir, yetki verebilir, hesabı aktif/pasif yapabilir, parola değiştirebilir ve kullanıcı silebilir. Pasif (`IsActive = 0`) kullanıcı giriş yapamaz. Admin hesabının silinmesi, pasif yapılması ve yetkilerinin değiştirilmesi hem arayüzde hem de SQL sorgusunda (`UserName <> N'Admin'`) engellenir.
- **SQL Injection Koruması:** Tüm dinamik veri erişimlerinde kullanıcı girdileri sorgu metnine eklenmez; `SqlParameter` ve `CommandType.StoredProcedure` kullanılır. `ReportService.ToLikeValue` metodu `LIKE` aramalarında `[`, `%` ve `_` karakterlerini kaçış dizisine çevirerek joker karakter enjeksiyonunu da engeller.

---

## 2. ER Diyagramı ve İlişkisel Şema

### 2.1 ER Diyagramı

Şekil 1, birbirine ilişkili beş ana varlığı ve aralarındaki 1:N ilişkileri gösterir. Birincil anahtar nitelikleri altı çizili yazılmıştır. Yabancı anahtarlar ER modelinde ilişki olarak gösterilir, tablolardaki karşılıkları Şekil 3'tedir.

![Şekil 1 — ER diyagramı: ana varlıklar ve ilişkiler](images/er_diyagrami.png)

`AppUsers` ve arşiv tabloları diğer varlıklara yabancı anahtarla bağlı değildir. Arşiv kayıtları, asıl kayıt silindikten sonra da saklanabilmesi için bağımsızdır.

![Şekil 2 — ER diyagramı: bağımsız varlıklar](images/er_bagimsiz_varliklar.png)

### 2.2 Veritabanı Şeması

Şekil 3, ER diyagramının SQL Server tablolarına dönüştürülmüş halidir. Sütun ve veri tipleri, scriptlerle kurulan veritabanından alınmıştır.

![Şekil 3 — Veritabanı şeması: tablolar, birincil ve yabancı anahtarlar](images/veritabani_semasi.png)

### 2.3 İlişkisel Şema Gösterimi

- **RoomTypes** (**`RoomTypeId`**, `Name`, `Description`, `Capacity`, `BasePrice`)
- **Rooms** (**`RoomId`**, `RoomTypeId` (FK), `RoomNumber`, `FloorNumber`, `NightlyPrice`, `Status`)  
  `Rooms.RoomTypeId -> RoomTypes.RoomTypeId`
- **Customers** (**`CustomerId`**, `FirstName`, `LastName`, `NationalId`, `PassportNo`, `Phone`, `Email`, `CreatedAt`)
- **AppUsers** (**`UserId`**, `UserName`, `PasswordHash`, `PasswordSalt`, `PasswordIterations`, `CanRead`, `CanInsert`, `CanUpdate`, `CanDelete`, `IsActive`, `CreatedAt`)
- **Reservations** (**`ReservationId`**, `CustomerId` (FK), `RoomId` (FK), `CheckInDate`, `CheckOutDate`, `TotalAmount`, `Status`, `CreatedAt`)  
  `Reservations.CustomerId -> Customers.CustomerId`, `Reservations.RoomId -> Rooms.RoomId`
- **Payments** (**`PaymentId`**, `ReservationId` (FK), `Amount`, `PaymentDate`, `PaymentMethod`, `Status`)  
  `Payments.ReservationId -> Reservations.ReservationId`
- **DeletedReservationRecords** (**`DeletedRecordId`**, `OriginalReservationId`, `CustomerId`, `RoomId`, `CheckInDate`, `CheckOutDate`, `TotalAmount`, `ReservationStatus`, `DeletedAt`, `DeletedBy`, `CustomerName`, `RoomNumber`, `PaidAmount`)
- **DeletedCustomerRecords** *(05 scripti ile eklenen arşiv tablosu)* (**`DeletedRecordId`**, `OriginalCustomerId`, `FirstName`, `LastName`, `NationalId`, `PassportNo`, `Phone`, `Email`, `CustomerCreatedAt`, `DeletedAt`, `DeletedBy`)

`CustomerName`, `RoomNumber` ve `PaidAmount` sütunları `05_customers_archive_import.sql` ile `DeletedReservationRecords` tablosuna eklenmektedir.

---

## 3. 8 Tablonun Yapısı, İlişkileri ve Kısıtlamaları

Temel veritabanı şeması `Database_Scripts/01_schema.sql` dosyasında 7 tablo ile tanımlanmıştır. Sekizinci tablo olan `DeletedCustomerRecords`, `05_customers_archive_import.sql` ile eklenir.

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

> `CustomerName NVARCHAR(201)`, `RoomNumber NVARCHAR(20)` ve `PaidAmount DECIMAL(12,2)` sütunları `05_customers_archive_import.sql` ile eklenmiştir. Böylece müşteri veya oda sonradan silinse de arşiv okunabilir kalır.

### 3.8 `DeletedCustomerRecords` (Silinen Müşteri Kayıtları Arşivi)

| Sütun | Veri Tipi | Zorunluluk / Varsayılan | Kısıtlamalar ve Açıklama |
|---|---|---|---|
| `DeletedRecordId` | `BIGINT` | `IDENTITY(1,1) NOT NULL` | `PRIMARY KEY` |
| `OriginalCustomerId` | `INT` | `NOT NULL` | Silinen müşterinin eski ID'si (FK tanımlı değildir) |
| `FirstName`, `LastName` | `NVARCHAR(100)` | `NOT NULL` | Müşterinin adı ve soyadı |
| `NationalId` | `NVARCHAR(20)` | `NULL` | Kimlik numarası |
| `PassportNo` | `NVARCHAR(30)` | `NULL` | Pasaport numarası |
| `Phone` | `NVARCHAR(30)` | `NULL` | Telefon |
| `Email` | `NVARCHAR(254)` | `NULL` | E-posta |
| `CustomerCreatedAt` | `DATETIME2(0)` | `NOT NULL` | Müşterinin ilk kayıt zamanı |
| `DeletedAt` | `DATETIME2(0)` | `NOT NULL DEFAULT SYSDATETIME()` | Silinme zamanı |
| `DeletedBy` | `NVARCHAR(100)` | `NOT NULL` | `CHECK (LEN(LTRIM(RTRIM(DeletedBy))) > 0)` |

- **İndeks:** `IX_DeletedCustomerRecords_DeletedAt ON DeletedCustomerRecords(DeletedAt)`

---

## 4. Trigger, Stored Procedure ve 5 Rapor Sorgusunun Açıklaması

### 4.1 Trigger Nesneleri (`04_rooms_reservations.sql`)

Projede 4 trigger vardır: üçü `AFTER` (SQL Server'da `FOR` ile aynı anlama gelir), biri `INSTEAD OF` türündedir. `INSERT`, `UPDATE` ve `DELETE` işlemlerinin üçü de kullanılmıştır.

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

## 5. Uygulama Özellikleri

### 5.1 Raporlama Ekranı (`ReportsForm.cs`, `ReportService.cs`)
- Beş rapor ayrı sekmelerde yer alır. **Raporu çalıştır** düğmesi seçili raporu getirir.
- *Müşteri geçmişi* raporu ad ve soyad kutularıyla, *Doluluk ve ciro* raporu tarih aralığıyla filtrelenir. Bu iki rapor stored procedure, diğer üçü view kullanır.
- *Doluluk ve ciro* raporu iki tablo gösterir: genel özet ve oda tipine göre kırılım.
- Filtre değiştirildiğinde eski sonuç temizlenir ve rapor yeniden çalıştırılana kadar dışa aktarma kapanır.

### 5.2 Raporun Excel Olarak Kaydedilmesi (`ReportExportService.cs`)
- **Excel dışa aktar** düğmesi ekrandaki raporu `.xlsx` dosyası olarak kaydeder (`ClosedXML`).
- Birden fazla tablosu olan raporlarda her tablo ayrı çalışma sayfasına yazılır; sayı ve tarih sütunları biçimlendirilir.

### 5.3 Veri İçe ve Dışa Aktarma (`CustomerFileService.cs`)
- Müşteriler `.xlsx`, `.csv` ve `.txt` dosyalarından okunur ve `sp_ImportCustomer` ile `Customers` tablosuna **kaydedilir**. Hatalı veya tekrar eden satırlar atlanır ve sebebiyle birlikte listelenir.
- Müşteri ve rezervasyon listeleri aynı üç biçimde dışa aktarılır. Örnek dosya: `Docs/Samples/customers_sample.csv`.

### 5.4 Yedekleme ve Geri Yükleme (`BackupRestoreForm.cs`)
- **Backup** (Yedekle) düğmesi `BACKUP DATABASE`, **Restore** (Geri yükle) düğmesi `RESTORE DATABASE` komutunu çalıştırır. Ekranı yalnızca Admin açabilir ve iki işlem de onay ister.

### 5.5 Silinen Kayıtlar (`DeletedRecordsForm.cs`)
- Rezervasyon ve müşteri silme işlemleri `sp_DeleteReservation` ve `sp_DeleteCustomer` ile yapılır. Kayıt, aynı transaction içinde önce arşiv tablosuna yazılır, sonra silinir.

---

## 6. Proje Gereksinimlerinin Karşılanması

| Gereksinim | Projedeki karşılığı |
|---|---|
| ER diyagramı ve veritabanı şeması | Bölüm 2, Şekil 1–3 |
| En az 4 tablo | 8 tablo (Bölüm 3) |
| En az 3 trigger, `For` ve `Instead Of` | 3 `AFTER`/`FOR`, 1 `INSTEAD OF` (Bölüm 4.1) |
| 5 rapor, en az ikisi stored procedure | 2 stored procedure, 3 view (Bölüm 4.4) |
| Raporu PDF, DOC veya XLS olarak kaydetme | Excel `.xlsx` (Bölüm 5.2) |
| Admin ile kullanıcı tanımlama ve yetkilendirme | Kullanıcı yönetimi ekranı (Şekil 6) |
| Okuma, ekleme, güncelleme, silme yetkileri | `CanRead`, `CanInsert`, `CanUpdate`, `CanDelete` |
| Silinen kayıtlar tablosu | `DeletedReservationRecords`, `DeletedCustomerRecords` |
| Veri içe/dışa aktarma | `.xlsx`, `.csv`, `.txt` (Bölüm 5.3) |
| Backup ve Restore düğmeleri | Yedekleme ekranı (Şekil 8) |

---

## 7. Uygulama Ekran Görüntüleri

Ekran görüntüleri, `06_demo_data.sql` örnek verileriyle çalışan uygulamadan alınmıştır. Kişi bilgileri gerçek değildir.

### 7.1 Giriş, Ana Menü ve Yönetim Ekranları

![Şekil 4 — Giriş ekranı ve ilk yönetici kurulumu](images/01_giris.png)

![Şekil 5 — Ana menü ve günün özeti](images/02_ana_menu.png)

![Şekil 6 — Kullanıcı yönetimi: yetkiler, aktif/pasif, silme ve şifre değiştirme](images/03_kullanici_yonetimi.png)

![Şekil 7 — Kullanıcı silme onayı](images/17_onay.png)

![Şekil 8 — Yedekleme ve geri yükleme](images/04_yedekleme.png)

### 7.2 Oda, Rezervasyon, Müşteri ve Arşiv Ekranları

![Şekil 9 — Oda yönetimi](images/05_odalar.png)

![Şekil 10 — Rezervasyon listesi, giriş ve çıkış işlemleri](images/06_rezervasyonlar.png)

![Şekil 11 — Yeni rezervasyon ve müsait oda arama](images/07_yeni_rezervasyon.png)

![Şekil 12 — Ödemeler](images/08_odemeler.png)

![Şekil 13 — Müşteri yönetimi, içe ve dışa aktarma](images/09_musteriler.png)

![Şekil 14 — Silinen rezervasyonlar](images/10_silinen_rezervasyonlar.png)

![Şekil 15 — Silinen müşteriler](images/11_silinen_musteriler.png)

### 7.3 Rapor Ekranları ve Excel Çıktısı

![Şekil 16 — Rapor 1: Ad ve soyada göre müşteri geçmişi](images/12_rapor1.png)

![Şekil 17 — Rapor 2: Doluluk ve ciro](images/13_rapor2.png)

![Şekil 18 — Rapor 3: Tercih edilen oda tipleri](images/14_rapor3.png)

![Şekil 19 — Rapor 4: Ödeme durumu](images/15_rapor4.png)

![Şekil 20 — Rapor 5: Günlük giriş ve çıkışlar](images/16_rapor5.png)

![Şekil 21 — Excel dosyasına aktarılan doluluk ve ciro raporu](images/18_excel.png)

---

## 8. Kurulum ve Test

### 8.1 Kurulum Sırası
1. `HotelReservationDb` adında boş bir veritabanı oluşturulur.
2. `01_schema.sql`, `04_rooms_reservations.sql`, `05_customers_archive_import.sql` ve `06_reports.sql` bu sırayla çalıştırılır.
3. İstenirse `06_demo_data.sql` ile örnek veriler eklenir.
4. Uygulama açılır, şifre alanına en az 10 karakterli bir şifre yazılıp **İlk yönetici kurulumu** düğmesine basılır ve `Admin` ile giriş yapılır.

Ayrıntılı adımlar `Docs/Setup.md` dosyasındadır. `02_backup.sql` ve `03_restore.sql` yalnızca yedekleme ve geri yükleme için kullanılır.

### 8.2 Yapılan Testler

Testler, scriptlerle sıfırdan kurulan geçici bir SQL Server LocalDB veritabanında yapılmıştır.

| Test | Sonuç |
|---|---|
| Scriptlerin boş veritabanında hatasız çalışması | Başarılı |
| Kullanıcı ekleme, yetki verme, pasif/aktif yapma, şifre değiştirme, silme | Başarılı |
| Pasif kullanıcının ve eski şifrenin reddedilmesi | Başarılı |
| Admin hesabının silinememesi ve pasif yapılamaması | Başarılı |
| Yetkisi olmayan kullanıcıda düğmelerin kapalı olması | Başarılı |
| `.csv`, `.txt`, `.xlsx` içe ve dışa aktarma (Türkçe karakterlerle) | Başarılı |
| 5 raporun çalışması ve Excel dosyasının oluşması | Başarılı |
| Rezervasyonu olan odanın silinmesinin engellenmesi | Başarılı |
| Aynı oda ve tarihe ikinci rezervasyonun engellenmesi | Başarılı |
| Backup ve Restore düğmeleri | Başarılı |

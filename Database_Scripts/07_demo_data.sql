-- Optional: run only on an empty demo installation, after 01, 04 and 05.
-- No login or password changes. Do not use on a production database.
USE HotelReservationDb;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_WARNINGS ON;
SET ANSI_PADDING ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
BEGIN TRY
    BEGIN TRANSACTION;
    IF EXISTS (SELECT 1 FROM dbo.Rooms WITH (TABLOCKX, HOLDLOCK))
       OR EXISTS (SELECT 1 FROM dbo.Customers WITH (TABLOCKX, HOLDLOCK))
       OR EXISTS (SELECT 1 FROM dbo.DeletedCustomerRecords)
       OR EXISTS (SELECT 1 FROM dbo.DeletedReservationRecords)
    BEGIN
        PRINT 'Existing hotel data found. Demo skipped. No changes made.';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF (SELECT COUNT(*) FROM dbo.RoomTypes WHERE Name IN (N'Single', N'Double', N'Suite')) <> 3
        THROW 51000, 'Run 04_rooms_reservations.sql first.', 1;

    DECLARE @today date = CAST(GETDATE() AS date);
    INSERT dbo.Rooms (RoomNumber, RoomTypeId, FloorNumber, NightlyPrice, Status)
    SELECT d.num, t.RoomTypeId, d.floorNo, d.price,
           CASE WHEN d.num = N'104' THEN N'Maintenance' ELSE N'Available' END
    FROM (VALUES
        (N'101',N'Single',1,1500),(N'102',N'Single',1,1500),
        (N'103',N'Double',1,2500),(N'104',N'Double',1,2500),
        (N'201',N'Single',2,1750),(N'202',N'Double',2,2750),
        (N'203',N'Double',2,2750),(N'204',N'Suite',2,5000),
        (N'301',N'Suite',3,5500),(N'302',N'Double',3,3000),
        (N'303',N'Suite',3,6000),(N'304',N'Suite',3,6500)
    ) d(num,kind,floorNo,price)
    JOIN dbo.RoomTypes t ON t.Name=d.kind;

    INSERT dbo.Customers (FirstName,LastName,PassportNo,Phone,Email,CreatedAt)
    SELECT d.f,d.l,CONCAT('DEMO',10000+d.id),CONCAT('+1 202 555 ',RIGHT('0000'+CONVERT(varchar(4),100+d.id),4)),
           CONCAT(d.mail,'@example.com'), DATEADD(day,-30,@today)
    FROM (VALUES
        (1,N'Ahmet',N'Yılmaz','ahmet.yilmaz'),(2,N'Selin',N'Aksoy','selin.aksoy'),
        (3,N'Mehmet',N'Karaca','mehmet.karaca'),(4,N'İrem',N'Şahin','irem.sahin'),
        (5,N'Burak',N'Çelik','burak.celik'),(6,N'Ece',N'Yıldız','ece.yildiz'),
        (7,N'James',N'Wilson','james.wilson'),(8,N'Sophie',N'Martin','sophie.martin'),
        (9,N'Lukas',N'Müller','lukas.mueller'),(10,N'Olivia',N'Brown','olivia.brown'),
        (11,N'Deniz',N'Acar','deniz.acar'),(12,N'Zeynep',N'Öztürk','zeynep.ozturk'),
        (13,N'Marco',N'Rossi','marco.rossi'),(14,N'Alina',N'Weber','alina.weber'),
        (15,N'Kerem',N'Koç','kerem.koc'),(16,N'Tolga',N'Ergin','tolga.ergin'),
        (17,N'Aslı',N'Kurt','asli.kurt')
    ) d(id,f,l,mail);

    DECLARE @plan TABLE (guest int PRIMARY KEY, num nvarchar(20), arrival int, departure int,
        stateName nvarchar(20), amount int, method nvarchar(30), paymentState nvarchar(20));
    INSERT @plan VALUES
        (1,'101',-3,0,'CheckedIn',3000,'Cash','Completed'),
        (2,'201',-2,0,'CheckedIn',2000,'Credit Card','Completed'),
        (3,'102',-1,3,'CheckedIn',3000,'Credit Card','Completed'),
        (4,'202',-2,2,'CheckedIn',5000,'Bank Transfer','Completed'),
        (7,'301',-3,4,'CheckedIn',20000,'Credit Card','Completed'),
        (5,'103',0,2,'CheckedIn',2500,'Cash','Completed'),
        (8,'203',0,3,'Reserved',2000,'Credit Card','Pending'),
        (9,'302',0,5,'Reserved',5000,'Bank Transfer','Pending'),
        (10,'204',4,7,'Reserved',5000,'Credit Card','Completed'),
        (11,'101',6,9,'Reserved',NULL,NULL,NULL),
        (13,'304',7,11,'Reserved',NULL,NULL,NULL),
        (12,'303',-9,-6,'Completed',18000,'Credit Card','Completed'),
        (14,'304',-6,-4,'Cancelled',NULL,NULL,NULL),
        (17,'303',12,14,'Reserved',NULL,NULL,NULL);

    INSERT dbo.Reservations (CustomerId,RoomId,CheckInDate,CheckOutDate,TotalAmount,CreatedAt)
    SELECT c.CustomerId, r.RoomId, DATEADD(day,p.arrival,@today), DATEADD(day,p.departure,@today),
           (p.departure-p.arrival)*r.NightlyPrice, DATEADD(day,-15,@today)
    FROM @plan p JOIN dbo.Customers c ON c.PassportNo=CONCAT('DEMO',10000+p.guest)
    JOIN dbo.Rooms r ON r.RoomNumber=p.num;

    -- Use the normal reservation status trigger to reconcile each room.
    UPDATE b SET Status=p.stateName
    FROM dbo.Reservations b JOIN dbo.Customers c ON b.CustomerId=c.CustomerId
    JOIN @plan p ON c.PassportNo=CONCAT('DEMO',10000+p.guest);

    INSERT dbo.Payments (ReservationId,Amount,PaymentMethod,Status,PaymentDate)
    SELECT b.ReservationId,p.amount,p.method,p.paymentState,
           CASE WHEN p.departure<0 THEN b.CheckOutDate ELSE @today END
    FROM dbo.Reservations b JOIN dbo.Customers c ON b.CustomerId=c.CustomerId
    JOIN @plan p ON c.PassportNo=CONCAT('DEMO',10000+p.guest)
    WHERE p.amount IS NOT NULL;

    DECLARE @archiveBooking int = (SELECT b.ReservationId FROM dbo.Reservations b
        JOIN dbo.Customers c ON c.CustomerId=b.CustomerId WHERE c.PassportNo=N'DEMO10017');
    DECLARE @archiveGuest int = (SELECT CustomerId FROM dbo.Customers WHERE PassportNo=N'DEMO10016');
    EXEC dbo.sp_DeleteReservation @ReservationId=@archiveBooking,@DeletedBy=N'Demo';
    EXEC dbo.sp_DeleteCustomer @CustomerId=@archiveGuest,@DeletedBy=N'Demo';

    IF (SELECT COUNT(*) FROM dbo.Rooms)<>12 OR (SELECT COUNT(*) FROM dbo.Customers)<>16
       OR (SELECT COUNT(*) FROM dbo.Reservations)<>13 OR (SELECT COUNT(*) FROM dbo.Payments)<>10
       OR (SELECT COUNT(*) FROM dbo.Rooms WHERE Status=N'Occupied')<>6
       OR (SELECT COUNT(*) FROM dbo.DeletedReservationRecords)<>1
       OR (SELECT COUNT(*) FROM dbo.DeletedCustomerRecords)<>1
        THROW 51001, 'Unexpected demo totals. Check scripts 04 and 05.', 1;
    COMMIT TRANSACTION;
    PRINT 'Demo installed.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

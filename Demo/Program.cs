using Microsoft.Data.SqlClient;
using HotelReservation;
using System.Data;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Security.Cryptography;

const string file = "Demo/Hotel.json";
string[] tables = ["RoomTypes","Rooms","Customers","AppUsers","Reservations","Payments","DeletedReservationRecords","DeletedCustomerRecords"];
// Change this when the scripts or sample rows below change, so a new copy is installed.
const string demoVersion = "2";
const string publicUsers = "UserId,UserName,CanRead,CanInsert,CanUpdate,CanDelete,IsActive,CreatedAt";
string[] accounts=["Admin","TestUser","accountant.zeynep.arslan","auditor.deniz.ozkan","intern.can.yilmaz","manager.emre.kaya","nightdesk.mert.aydin","receptionist.elif.demir"];
static SqlConnection Open(string db) {
    var c=new SqlConnection(new SqlConnectionStringBuilder {
        DataSource=@"(localdb)\MSSQLLocalDB",InitialCatalog=db,IntegratedSecurity=true,TrustServerCertificate=true
    }.ConnectionString);
    c.Open();return c;
}
static SqlCommand Cmd(SqlConnection c,SqlTransaction? tx,string sql)=>new(sql,c,tx){CommandTimeout=90};
static string[] Scripts()=>["01_schema.sql","04_rooms_reservations.sql","05_customers_archive_import.sql","06_reports.sql"];
static IEnumerable<string> Batches(string script){
    var text=File.ReadAllText(Path.Combine("Database_Scripts",script));
    text=Regex.Replace(text,@"(?im)^[ \t]*USE[ \t]+HotelReservationDb;[ \t]*\r?$","");
    if(Regex.IsMatch(text,@"(?im)^\s*USE\s+")) throw new Exception("Unexpected database switch");
    return Regex.Split(text,@"(?im)^[ \t]*GO[ \t]*\r?$").Where(s=>!string.IsNullOrWhiteSpace(s));
}
void Validate(JsonElement root){
    foreach(var name in tables)Console.WriteLine($"{name}: {root.GetProperty(name).GetArrayLength()}");
    foreach(var (name,n) in new[]{("Rooms",120),("Customers",350),("Reservations",190),("AppUsers",8)})
        if(root.GetProperty(name).GetArrayLength()!=n)throw new Exception("Unexpected count: "+name);
    var users=root.GetProperty("AppUsers").EnumerateArray().ToArray();
    if(!accounts.ToHashSet().SetEquals(users.Select(u=>u.GetProperty("UserName").GetString()!)) ||
        users.Any(u=>u.EnumerateObject().Any(p=>!publicUsers.Split(',').Contains(p.Name))))
        throw new Exception("Unexpected account or login fields");
    foreach(var guest in root.GetProperty("Customers").EnumerateArray()){
        string Val(string k)=>guest.GetProperty(k).GetString()??"";
        if(!Val("Email").EndsWith("@example.com") ||
          !(Regex.IsMatch(Val("NationalId"),@"^09007000[0-9]{3}$") && Val("PassportNo")=="" ||
            Regex.IsMatch(Val("PassportNo"),@"^DEMO-HR-10[0-9]{3}$") && Val("NationalId")=="") ||
          !Regex.IsMatch(Val("Phone"),@"^(\+90 000 555 [0-9]{4}|\+1 202 555 01[0-9]{2})$"))
            throw new Exception("Non-demo customer. Export stopped.");
    }
    if(root.GetProperty("DeletedCustomerRecords").GetArrayLength()>0 || root.GetProperty("DeletedReservationRecords").GetArrayLength()>0)
        throw new Exception("Review archived personal data before sharing. Export stopped.");
}
void Export(){
    using var c=Open("HotelReservationDb");
    using var tx=c.BeginTransaction(IsolationLevel.Serializable);
    var data=new Dictionary<string,List<Dictionary<string,object?>>>();
    foreach(string t in tables){
        var rows=data[t]=new();
        if(t=="DeletedCustomerRecords" && Cmd(c,tx,"SELECT OBJECT_ID(N'dbo.DeletedCustomerRecords')").ExecuteScalar() is DBNull)continue;
        string cols=t=="AppUsers"?publicUsers:"*";
        using var cmd=Cmd(c,tx,$"SELECT {cols} FROM dbo.[{t}] ORDER BY 1");
        using var rd=cmd.ExecuteReader();
        while(rd.Read()){
            var row=new Dictionary<string,object?>();
            for(int k=0;k<rd.FieldCount;k++)row.Add(rd.GetName(k),rd.IsDBNull(k)?null:rd.GetValue(k));
            rows.Add(row);
        }
    }
    tx.Commit();
    var bytes=JsonSerializer.SerializeToUtf8Bytes(data,new JsonSerializerOptions{WriteIndented=true});
    using var doc=JsonDocument.Parse(bytes);
    Validate(doc.RootElement);
    File.WriteAllBytes(file,bytes);
    Console.WriteLine("Demo/Hotel.json ready. No passwords exported.");
}
static void ImportRows(SqlConnection c,SqlTransaction tx,string name, JsonElement records){
    var dt=new DataTable();
    using(var reader=Cmd(c,tx,$"SELECT TOP 0 * FROM dbo.[{name}]").ExecuteReader()){
        for(int i=0;i<reader.FieldCount;i++)dt.Columns.Add(reader.GetName(i),reader.GetFieldType(i));
    }
    foreach(var item in records.EnumerateArray()){
        var row=dt.NewRow();
        foreach(var value in item.EnumerateObject()){
            var col=dt.Columns[value.Name]??throw new Exception("Unexpected column: "+value.Name);
            row[col]=value.Value.ValueKind==JsonValueKind.Null?DBNull.Value:value.Value.Deserialize(col.DataType)!;
        }
        if(name=="AppUsers"){
            // The guest never signs in as a copied staff account.
            var pw=PasswordHelper.CreatePassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            row["PasswordHash"]=pw.Hash;row["PasswordSalt"]=pw.Salt;row["PasswordIterations"]=pw.Iterations;
        }
        dt.Rows.Add(row);
    }
    using var bulk=new SqlBulkCopy(c,SqlBulkCopyOptions.KeepIdentity|SqlBulkCopyOptions.KeepNulls|SqlBulkCopyOptions.CheckConstraints,tx);
    bulk.DestinationTableName="dbo.["+name+"]";
    foreach(DataColumn col in dt.Columns)bulk.ColumnMappings.Add(col.ColumnName,col.ColumnName);
    if(dt.Rows.Count>0)bulk.WriteToServer(dt);
    if((int)Cmd(c,tx,$"SELECT COUNT(*) FROM dbo.[{name}]").ExecuteScalar()! !=dt.Rows.Count)
        throw new Exception("Count mismatch: "+name);
}
// The snapshot has no payments or deleted records. Add synthetic ones so that
// the payment, revenue and archive screens are not empty.
static void AddSamplePaymentsAndArchive(SqlConnection c,SqlTransaction tx){
    Cmd(c,tx,@"
        INSERT dbo.Payments (ReservationId,Amount,PaymentDate,PaymentMethod,Status)
        SELECT ReservationId, CASE WHEN ReservationId%3=0 THEN TotalAmount ELSE TotalAmount/2 END,
               DATEADD(hour,14,CAST(CheckInDate AS datetime2(0))),
               CASE ReservationId%2 WHEN 0 THEN N'Credit Card' ELSE N'Cash' END, N'Completed'
        FROM dbo.Reservations WHERE Status=N'CheckedIn' AND TotalAmount>0;
        INSERT dbo.Payments (ReservationId,Amount,PaymentDate,PaymentMethod,Status)
        SELECT ReservationId, TotalAmount/2, CreatedAt, N'Bank Transfer', N'Pending'
        FROM dbo.Reservations WHERE Status=N'Reserved' AND ReservationId%2=0 AND TotalAmount>0;
        DECLARE @first int=(SELECT MIN(ReservationId) FROM dbo.Reservations WHERE Status=N'Reserved');
        DECLARE @last int=(SELECT MAX(ReservationId) FROM dbo.Reservations WHERE Status=N'Reserved');
        DECLARE @guest int=(SELECT MAX(c.CustomerId) FROM dbo.Customers c
            WHERE NOT EXISTS (SELECT 1 FROM dbo.Reservations r WHERE r.CustomerId=c.CustomerId));
        EXEC dbo.sp_DeleteReservation @first,N'Demo';
        EXEC dbo.sp_DeleteReservation @last,N'Demo';
        EXEC dbo.sp_DeleteCustomer @guest,N'Demo';").ExecuteNonQuery();
}
static string ReadPassword(){
    if(Console.IsInputRedirected)return Console.ReadLine()??"";
    var text=new System.Text.StringBuilder();
    while(true){
        var key=Console.ReadKey(true);
        if(key.Key==ConsoleKey.Enter){Console.WriteLine();return text.ToString();}
        if(key.Key==ConsoleKey.Backspace){if(text.Length>0){text.Length--;Console.Write("\b \b");}}
        else if(!char.IsControl(key.KeyChar)){text.Append(key.KeyChar);Console.Write('*');}
    }
}
// Sets the Admin password of the installed demo copy only.
void SetAdminPassword(){
    string db=File.ReadAllText("Demo/target.local").Trim();
    if(!Regex.IsMatch(db,@"\AHotelDemo_[A-F0-9]{12}\z"))throw new Exception("Invalid demo database");
    Console.Write("Choose a password for the demo Admin account (at least 10 characters): ");
    string password=ReadPassword();
    if(string.IsNullOrWhiteSpace(password)||password.Length<10)throw new Exception("Password must be at least 10 characters long.");
    var pw=PasswordHelper.CreatePassword(password);
    using var c=Open(db);
    using var cmd=Cmd(c,null,"UPDATE dbo.AppUsers SET PasswordHash=@h,PasswordSalt=@s,PasswordIterations=@i,IsActive=1 WHERE UserName=N'Admin'");
    cmd.Parameters.AddWithValue("@h",pw.Hash);
    cmd.Parameters.AddWithValue("@s",pw.Salt);
    cmd.Parameters.AddWithValue("@i",pw.Iterations);
    if(cmd.ExecuteNonQuery()!=1)throw new Exception("Admin account not found.");
    Console.WriteLine("Sign in as Admin with this password.");
}
void Install(){
    var bytes=File.ReadAllBytes(file);
    using var doc=JsonDocument.Parse(bytes);
    Validate(doc.RootElement);
    string db="HotelDemo_"+Convert.ToHexString(SHA256.HashData([..bytes,..System.Text.Encoding.UTF8.GetBytes(demoVersion)]))[..12];
    using var master=Open("master");
    if(Cmd(master,null,$"SELECT DB_ID(N'{db}')").ExecuteScalar() is DBNull){
        var batches=Scripts().SelectMany(Batches).ToList();
        Cmd(master,null,$"CREATE DATABASE [{db}]").ExecuteNonQuery();
        using var c=Open(db);
        using var tx=c.BeginTransaction();
        Cmd(c,tx,"SET ANSI_NULLS ON; SET ANSI_WARNINGS ON; SET ANSI_PADDING ON; SET QUOTED_IDENTIFIER ON; SET CONCAT_NULL_YIELDS_NULL ON; SET NUMERIC_ROUNDABORT OFF; SET ARITHABORT ON;").ExecuteNonQuery();
        foreach(var batch in batches) Cmd(c,tx,batch).ExecuteNonQuery();
        // Only the starter types created in this brand-new database.
        Cmd(c,tx,"DELETE FROM dbo.RoomTypes").ExecuteNonQuery();
        foreach(var t in tables)ImportRows(c,tx,t,doc.RootElement.GetProperty(t));
        AddSamplePaymentsAndArchive(c,tx);
        Cmd(c,tx,"EXEC sys.sp_addextendedproperty @name=N'HotelDemoSource',@value=N'"+db+"'").ExecuteNonQuery();
        tx.Commit();
    }
    using var check=Open(db);
    if(Cmd(check,null,"SELECT CAST(value AS nvarchar(128)) FROM sys.extended_properties WHERE class=0 AND name=N'HotelDemoSource'").ExecuteScalar() as string !=db)
        throw new Exception("Incomplete installation or name conflict. No existing database overwritten.");
    File.WriteAllText("Demo/target.local",db);
    Console.WriteLine("Ready: "+db);
}
try {
    if(args is ["export"]) Export();
    else if(args is ["install"]) Install();
    else if(args is ["admin"]) SetAdminPassword();
    else if(args is ["check"])Console.WriteLine(Scripts().SelectMany(Batches).Count()+" SQL batches");
    else throw new Exception("Use export, install, admin or check");
    return 0;
} catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}

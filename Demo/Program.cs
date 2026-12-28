using Microsoft.Data.SqlClient;
using HotelReservation;
using System.Data;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Security.Cryptography;

const string file = "Demo/Hotel.json";
string[] tables = ["RoomTypes","Rooms","Customers","AppUsers","Reservations","Payments","DeletedReservationRecords","DeletedCustomerRecords"];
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
void Install(){
    var bytes=File.ReadAllBytes(file);
    using var doc=JsonDocument.Parse(bytes);
    Validate(doc.RootElement);
    string db="HotelDemo_"+Convert.ToHexString(SHA256.HashData(bytes))[..12];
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
        Cmd(c,tx,"EXEC sys.sp_addextendedproperty @name=N'HotelDemoSource',@value=N'"+db+"'").ExecuteNonQuery();
        tx.Commit();
    }
    using var check=Open(db);
    if(Cmd(check,null,"SELECT CAST(value AS nvarchar(128)) FROM sys.extended_properties WHERE class=0 AND name=N'HotelDemoSource'").ExecuteScalar() as string !=db)
        throw new Exception("Incomplete installation or name conflict. No existing database overwritten.");
    if (Cmd(check, null, "SELECT OBJECT_ID(N'dbo.sp_SearchReservationsByCustomer', N'P')").ExecuteScalar() is DBNull
        || Cmd(check, null, "SELECT OBJECT_ID(N'dbo.vw_DailyCheckInOutList', N'V')").ExecuteScalar() is DBNull)
    {
        using var rtx = check.BeginTransaction();
        Cmd(check, rtx, "SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;").ExecuteNonQuery();
        foreach (var batch in Batches("06_reports.sql")) Cmd(check, rtx, batch).ExecuteNonQuery();
        rtx.Commit();
    }
    File.WriteAllText("Demo/target.local",db);
    Console.WriteLine("Ready: "+db);
}
try {
    if(args is ["export"]) Export();
    else if(args is ["install"]) Install();
    else if(args is ["check"])Console.WriteLine(Scripts().SelectMany(Batches).Count()+" SQL batches");
    else throw new Exception("Use export or install");
    return 0;
} catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
namespace HotelReservation;

internal static class Ui
{
    public static bool Turkish { get; private set; }
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Turkish ? "tr-TR" : "en-GB");
    private static readonly Dictionary<string,string> tr = new(StringComparer.Ordinal)
    {
        ["Hotel Reservation System"] = "Otel Rezervasyon Sistemi",
        ["HOTEL RESERVATION"] = "OTEL REZERVASYONU",
        ["Sign in"] = "Giriş yap",
        ["&Username"] = "&Kullanıcı adı",
        ["&Password"] = "&Şifre",
        ["Username"] = "Kullanıcı adı",
        ["Password"] = "Şifre",
        ["Show"] = "Göster",
        ["Hide"] = "Gizle",
        ["Initial Admin Setup"] = "İlk yönetici kurulumu",
        ["Front desk"] = "Resepsiyon",
        ["FD"] = "RS",
        ["Reports"] = "Raporlar",
        ["Customer history"] = "Müşteri geçmişi",
        ["Occupancy and revenue"] = "Doluluk ve ciro",
        ["Preferred room types"] = "Tercih edilen oda tipleri",
        ["Payment status"] = "Ödeme durumu",
        ["Daily arrivals and departures"] = "Günlük giriş ve çıkışlar",
        ["Start date"] = "Başlangıç tarihi",
        ["End date"] = "Bitiş tarihi",
        ["Overall summary"] = "Genel özet",
        ["By room type"] = "Oda tipine göre",
        ["Run the report to view records."] = "Kayıtları görmek için raporu çalıştırın.",
        ["Run report"] = "Raporu çalıştır",
        ["Export Excel"] = "Excel dışa aktar",
        ["Report exported successfully."] = "Rapor başarıyla dışa aktarıldı.",
        ["Could not export report:"] = "Rapor dışa aktarılamadı:",
        ["Could not load report:"] = "Rapor yüklenemedi:",
        ["End date must not be earlier than start date."] = "Bitiş tarihi başlangıç tarihinden önce olamaz.",
        ["No records found."] = "Kayıt bulunamadı.",
        ["Preference Rank"] = "Tercih sırası",
        ["Reservation Count"] = "Rezervasyon sayısı",
        ["Total Nights"] = "Toplam gece",
        ["Total Revenue"] = "Toplam gelir",
        ["Reservation Share Percent"] = "Rezervasyon payı (%)",
        ["Remaining Amount"] = "Kalan tutar",
        ["Reservation Status"] = "Rezervasyon durumu",
        ["Payment Status"] = "Ödeme durumu",
        ["Movement Type"] = "Hareket türü",
        ["Movement Status"] = "Hareket durumu",
        ["Waiting"] = "Bekliyor",
        ["Done"] = "Yapıldı",
        ["Base Price"] = "Taban fiyat",
        ["Room Type Id"] = "Oda tipi no",
        ["Total Rooms"] = "Toplam oda",
        ["Available Room Nights"] = "Müsait oda-gece",
        ["Occupied Room Nights"] = "Dolu oda-gece",
        ["Occupancy Rate Percent"] = "Doluluk oranı (%)",
        ["Room Revenue"] = "Konaklama geliri",
        ["Collected Revenue"] = "Tahsil edilen gelir",
        ["Pending Payments"] = "Bekleyen ödemeler",
        ["Room Count"] = "Oda sayısı",
        ["Day Count"] = "Gün sayısı",
        ["Start Date"] = "Başlangıç tarihi",
        ["End Date"] = "Bitiş tarihi",
        ["Nights"] = "Gece sayısı",
        ["Overview"] = "Genel bakış",
        ["Refresh"] = "Yenile",
        ["Reservations"] = "Rezervasyonlar",
        ["Rooms"] = "Odalar",
        ["Customers"] = "Müşteriler",
        ["Deleted records"] = "Silinen kayıtlar",
        ["User management"] = "Kullanıcı yönetimi",
        ["Backup and restore"] = "Yedekleme",
        ["Log out"] = "Çıkış yap",
        ["Available tonight"] = "Bu gece müsait",
        ["Occupied now"] = "Şu an dolu",
        ["Arrivals today"] = "Bugünkü girişler",
        ["Departures today"] = "Bugünkü çıkışlar",
        ["Loading today's schedule…"] = "Bugünün programı yükleniyor…",
        ["Today's arrivals and departures"] = "Bugünkü giriş ve çıkışlar",
        ["Today's schedule"] = "Bugünün programı",
        ["Access"] = "Erişim",
        ["Your account does not have permission to view hotel records."] = "Otel kayıtlarını görüntüleme yetkiniz yok.",
        ["No arrivals or departures scheduled for today."] = "Bugün için planlanmış giriş veya çıkış yok.",
        ["Schedule unavailable. Select Refresh to try again."] = "Program yüklenemedi. Tekrar denemek için Yenile’ye basın.",
        ["Could not load hotel data."] = "Otel verileri yüklenemedi.",
        ["Refreshing…"] = "Yenileniyor…",
        ["Guest"] = "Misafir",
        ["Visit"] = "İşlem",
        ["Arrival"] = "Giriş",
        ["Departure"] = "Çıkış",
        ["Checked in"] = "Giriş yaptı",
        ["Check-in"] = "Giriş",
        ["Check-out"] = "Çıkış",
        ["Room"] = "Oda",
        ["Status"] = "Durum",
        ["Reservations and payments"] = "Rezervasyon ve ödeme",
        ["New booking"] = "Yeni rezervasyon",
        ["Payments"] = "Ödemeler",
        ["Check in"] = "Giriş yap",
        ["Check out"] = "Çıkış yap",
        ["Cancel booking"] = "Rezervasyonu iptal et",
        ["Delete"] = "Sil",
        ["Customer"] = "Müşteri",
        ["Find rooms"] = "Oda ara",
        ["Available rooms"] = "Müsait odalar",
        ["Select your dates and choose Find rooms."] = "Tarihleri seçip Oda ara düğmesine basın.",
        ["Create reservation"] = "Rezervasyon oluştur",
        ["Select a reservation first."] = "Önce bir rezervasyon seçin.",
        ["No payments to display."] = "Gösterilecek ödeme yok.",
        ["Amount"] = "Tutar",
        ["Payment method"] = "Ödeme yöntemi",
        ["Cash"] = "Nakit",
        ["Credit Card"] = "Kredi kartı",
        ["Bank Transfer"] = "Banka havalesi",
        ["Add payment"] = "Ödeme ekle",
        ["Complete payment"] = "Ödemeyi tamamla",
        ["Paid"] = "Ödenen",
        ["Total Amount"] = "Toplam tutar",
        ["Paid Amount"] = "Ödenen tutar",
        ["Payment Date"] = "Ödeme tarihi",
        ["Payment Method"] = "Ödeme yöntemi",
        ["CheckedIn"] = "Giriş yaptı",
        ["Reserved"] = "Rezerve",
        ["Completed"] = "Tamamlandı",
        ["Pending"] = "Beklemede",
        ["Cancelled"] = "İptal edildi",
        ["Occupied"] = "Dolu",
        ["Maintenance"] = "Bakımda",
        ["Available"] = "Müsait",
        ["Room number"] = "Oda numarası",
        ["Room type"] = "Oda tipi",
        ["Room Type"] = "Oda tipi",
        ["Floor"] = "Kat",
        ["Nightly rate"] = "Gecelik ücret",
        ["Under maintenance"] = "Bakımda",
        ["Add room"] = "Oda ekle",
        ["Clear"] = "Temizle",
        ["Update"] = "Güncelle",
        ["Room directory"] = "Oda listesi",
        ["No rooms to display."] = "Gösterilecek oda yok.",
        ["Single"] = "Tek kişilik",
        ["Double"] = "Çift kişilik",
        ["Suite"] = "Süit",
        ["Capacity"] = "Kapasite",
        ["First name"] = "Ad",
        ["First Name"] = "Ad",
        ["Last name"] = "Soyad",
        ["Last Name"] = "Soyad",
        ["Phone"] = "Telefon",
        ["National ID"] = "T.C. kimlik no",
        ["Passport"] = "Pasaport",
        ["Passport number"] = "Pasaport no",
        ["Email"] = "E-posta",
        ["Add customer"] = "Müşteri ekle",
        ["Edit room"] = "Odayı düzenle",
        ["Edit customer"] = "Müşteriyi düzenle",
        ["Search rooms"] = "Oda ara",
        ["101 or suite available"] = "101 veya süit müsait",
        ["All types"] = "Tüm tipler",
        ["All statuses"] = "Tüm durumlar",
        ["All floors"] = "Tüm katlar",
        ["Edit"] = "Düzenle",
        ["Reset filters"] = "Filtreleri temizle",
        ["Select a record to edit."] = "Düzenlemek için bir kayıt seçin.",
        ["No matching rooms."] = "Eşleşen oda bulunamadı.",
        ["Name, ID, passport, phone or email"] = "Ad, kimlik, pasaport, telefon veya e-posta",
        ["Search customers"] = "Müşteri ara",
        ["Search"] = "Ara",
        ["Name, national ID or passport"] = "Ad, kimlik veya pasaport no",
        ["Customer directory"] = "Müşteri listesi",
        ["No matching customers."] = "Eşleşen müşteri bulunamadı.",
        ["Import customers"] = "Müşteri içe aktar",
        ["Export customers"] = "Müşterileri dışa aktar",
        ["Export reservations"] = "Rezervasyonları dışa aktar",
        ["Deleted reservations"] = "Silinen rezervasyonlar",
        ["Deleted customers"] = "Silinen müşteriler",
        ["Deleted At"] = "Silinme tarihi",
        ["Deleted By"] = "Silen kişi",
        ["Created At"] = "Kayıt tarihi",
        ["Customer Name"] = "Müşteri adı",
        ["New username"] = "Yeni kullanıcı adı",
        ["At least 10 characters"] = "En az 10 karakter",
        ["Add user"] = "Kullanıcı ekle",
        ["User accounts"] = "Kullanıcı hesapları",
        ["Read"] = "Okuma",
        ["Insert"] = "Ekleme",
        ["Active"] = "Aktif",
        ["Permissions for the selected account"] = "Seçili hesabın yetkileri",
        ["Save permissions"] = "Yetkileri kaydet",
        ["Activate"] = "Aktif et",
        ["Deactivate"] = "Pasif yap",
        ["Delete user"] = "Kullanıcıyı sil",
        ["Reset password"] = "Şifreyi değiştir",
        ["New password for the selected account"] = "Seçili hesabın yeni şifresi",
        ["User activated."] = "Kullanıcı aktif edildi.",
        ["User deactivated."] = "Kullanıcı pasif yapıldı.",
        ["Password updated."] = "Şifre değiştirildi.",
        ["Permanently delete this user?"] = "Bu kullanıcı kalıcı olarak silinsin mi?",
        ["User deleted."] = "Kullanıcı silindi.",
        ["Could not update user:"] = "Kullanıcı güncellenemedi:",
        ["Could not delete user:"] = "Kullanıcı silinemedi:",
        ["Path to a .bak file"] = ".bak dosyasının yolu",
        ["Choose a file path that SQL Server can access."] = "SQL Server’ın erişebildiği bir dosya yolu seçin.",
        ["Backup file"] = "Yedek dosyası",
        ["Browse"] = "Göz at",
        ["Restore database"] = "Veritabanını geri yükle",
        ["Restoring replaces the current database and disconnects active users. Check the selected backup before continuing."] = "Geri yükleme, mevcut veritabanının üzerine yazar ve açık bağlantıları kapatır. Devam etmeden önce seçtiğiniz yedeği kontrol edin.",
        ["No records to display."] = "Gösterilecek kayıt yok.",
        ["Select customer"] = "Müşteri seçin",
        ["Select room type"] = "Oda tipi seçin",
        ["Select payment method"] = "Ödeme yöntemi seçin",
        ["No customers yet. Add one in Customers."] = "Henüz müşteri yok. Müşteriler bölümünden ekleyebilirsiniz.",
        ["No options available."] = "Seçenek yok.",
        ["No matches"] = "Eşleşme yok",
        ["Today"] = "Bugün",
        ["Success"] = "Başarılı",
        ["Warning"] = "Uyarı",
        ["Attention"] = "Dikkat",
        ["Error"] = "Hata",
        ["Information"] = "Bilgi",
        ["OK"] = "Tamam",
        ["Cancel"] = "Vazgeç",
        ["Keep booking"] = "Kalsın",
        ["Yes, cancel"] = "Evet, iptal et",
        ["Close"] = "Kapat",
        ["Backup"] = "Yedekle",
        ["Restore"] = "Geri yükle",
        ["Delete Reservation"] = "Rezervasyonu sil",
        ["Delete Customer"] = "Müşteriyi sil",
        ["Delete Room"] = "Odayı sil",
        ["Cancel reservation"] = "İptal onayı",
        ["Cancel this reservation?"] = "Bu rezervasyonu iptal etmek istiyor musunuz?",
        ["Please enter your username and password."] = "Kullanıcı adınızı ve şifrenizi girin.",
        ["Incorrect username or password."] = "Kullanıcı adı veya şifre hatalı.",
        ["An error occurred during login:"] = "Giriş sırasında hata oluştu:",
        ["Initial setup has already been completed."] = "İlk kurulum zaten tamamlandı.",
        ["Enter an Admin password of at least 10 characters."] = "En az 10 karakterli bir yönetici şifresi girin.",
        ["Admin account created. Enter your password to sign in."] = "Yönetici hesabı oluşturuldu. Giriş yapmak için şifrenizi girin.",
        ["An error occurred during Admin setup:"] = "Yönetici kurulumu sırasında hata oluştu:",
        ["Only Admin can manage users."] = "Kullanıcıları yalnızca yönetici düzenleyebilir.",
        ["Could not load users:"] = "Kullanıcılar yüklenemedi:",
        ["Please enter a username."] = "Kullanıcı adı girin.",
        ["Password must be at least 10 characters long."] = "Şifre en az 10 karakter olmalıdır.",
        ["User created."] = "Kullanıcı oluşturuldu.",
        ["Search by username"] = "Kullanıcı adıyla ara",
        ["No matching users."] = "Eşleşen kullanıcı bulunamadı.",
        ["This username is already in use."] = "Bu kullanıcı adı kullanımda.",
        ["Could not create user:"] = "Kullanıcı oluşturulamadı:",
        ["Please select a user."] = "Bir kullanıcı seçin.",
        ["Admin permissions cannot be changed."] = "Yönetici yetkileri değiştirilemez.",
        ["User could not be updated."] = "Kullanıcı güncellenemedi.",
        ["Permissions updated."] = "Yetkiler güncellendi.",
        ["Could not update permissions:"] = "Yetkiler güncellenemedi:",
        ["Only Admin can manage backups."] = "Yedekleri yalnızca yönetici düzenleyebilir.",
        ["Please enter a backup file path."] = "Yedek dosyasının yolunu girin.",
        ["An existing backup file at this path will be overwritten. Continue?"] = "Bu konumdaki yedek dosyasının üzerine yazılacak. Devam edilsin mi?",
        ["Backup completed successfully."] = "Yedekleme tamamlandı.",
        ["Backup failed:"] = "Yedekleme başarısız:",
        ["The current database will be overwritten and active connections will be closed. Continue?"] = "Mevcut veritabanının üzerine yazılacak ve açık bağlantılar kapatılacak. Devam edilsin mi?",
        ["Could not return to MULTI_USER mode:"] = "Çok kullanıcılı moda dönülemedi:",
        ["Restore completed. Please restart the application."] = "Geri yükleme tamamlandı. Uygulamayı yeniden başlatın.",
        ["Restore failed:"] = "Geri yükleme başarısız:",
        ["Could not load customers:"] = "Müşteriler yüklenemedi:",
        ["Please enter the first name and last name."] = "Ad ve soyadı girin.",
        ["Please enter a national ID or a passport number."] = "T.C. kimlik veya pasaport numarası girin.",
        ["National ID must be 11 digits."] = "T.C. kimlik numarası 11 haneli olmalıdır.",
        ["Customer added."] = "Müşteri eklendi.",
        ["This national ID or passport number is already registered."] = "Bu kimlik veya pasaport numarası zaten kayıtlı.",
        ["Could not add customer:"] = "Müşteri eklenemedi:",
        ["Please select a customer."] = "Bir müşteri seçin.",
        ["Customer not found."] = "Müşteri bulunamadı.",
        ["Customer updated."] = "Müşteri güncellendi.",
        ["Could not update customer:"] = "Müşteri güncellenemedi:",
        ["Customer deleted and archived."] = "Müşteri silindi ve arşivlendi.",
        ["Could not delete customer:"] = "Müşteri silinemedi:",
        ["Could not import customers:"] = "Müşteriler içe aktarılamadı:",
        ["Could not export data:"] = "Veriler dışa aktarılamadı:",
        ["Could not load deleted records:"] = "Silinen kayıtlar yüklenemedi:",
        ["Could not load reservations:"] = "Rezervasyonlar yüklenemedi:",
        ["Could not load payments:"] = "Ödemeler yüklenemedi:",
        ["Check-out date must be after check-in date."] = "Çıkış tarihi giriş tarihinden sonra olmalıdır.",
        ["No rooms are available for these dates."] = "Bu tarihlerde müsait oda yok.",
        ["Could not find rooms:"] = "Odalar aranamadı:",
        ["Please find and select a room first."] = "Önce oda arayıp bir oda seçin.",
        ["Reservation created."] = "Rezervasyon oluşturuldu.",
        ["Could not create reservation:"] = "Rezervasyon oluşturulamadı:",
        ["Please select a reservation."] = "Bir rezervasyon seçin.",
        ["Only a Reserved reservation can be checked in."] = "Yalnızca rezerve durumundaki kayıtlar için giriş yapılabilir.",
        ["Only a CheckedIn reservation can be checked out."] = "Yalnızca giriş yapmış misafirler için çıkış yapılabilir.",
        ["Only a Reserved reservation can be cancelled."] = "Yalnızca rezerve durumundaki kayıtlar iptal edilebilir.",
        ["Reservation deleted and archived."] = "Rezervasyon silindi ve arşivlendi.",
        ["Could not delete reservation:"] = "Rezervasyon silinemedi:",
        ["Could not update reservation:"] = "Rezervasyon güncellenemedi:",
        ["This reservation is closed."] = "Bu rezervasyon kapalı.",
        ["Please enter a valid amount."] = "Geçerli bir tutar girin.",
        ["Could not add payment:"] = "Ödeme eklenemedi:",
        ["Please select a payment."] = "Bir ödeme seçin.",
        ["Only a Pending payment can be completed."] = "Yalnızca bekleyen ödemeler tamamlanabilir.",
        ["Could not complete payment:"] = "Ödeme tamamlanamadı:",
        ["Could not load room types:"] = "Oda tipleri yüklenemedi:",
        ["Could not load rooms:"] = "Odalar yüklenemedi:",
        ["Please enter a room number."] = "Oda numarasını girin.",
        ["Please select a room type."] = "Bir oda tipi seçin.",
        ["Floor must be a number."] = "Kat numarası sayısal olmalıdır.",
        ["Please enter a valid price."] = "Geçerli bir fiyat girin.",
        ["Room added."] = "Oda eklendi.",
        ["This room number is already in use."] = "Bu oda numarası kullanımda.",
        ["Could not add room:"] = "Oda eklenemedi:",
        ["Please select a room."] = "Bir oda seçin.",
        ["This room is reserved or occupied. It cannot be set to maintenance now."] = "Bu oda rezerve veya dolu olduğu için bakıma alınamaz.",
        ["Room updated."] = "Oda güncellendi.",
        ["Could not update room:"] = "Oda güncellenemedi:",
        ["Room deleted."] = "Oda silindi.",
        ["Could not delete room:"] = "Oda silinemedi:",
    };

    public static string TurkishText(string key) => tr.TryGetValue(key, out var value) ? value : key;

    public static string T(string value)
    {
        if(!Turkish || value.Length==0) return value;
        if(tr.TryGetValue(value,out var result)) return result;
        if(value.StartsWith("Updated at ")) return "Son güncelleme " + value[11..];
        if(Regex.IsMatch(value,@"^\d+ records?$")) return value.Split(' ')[0]+" kayıt";
        if(value.StartsWith("#")) return Regex.Replace(value, @"   ·   Room ([^·]*)$", "   ·   Oda $1");
        return value;
    }

    public static string Message(string value)
    {
        if(!Turkish)return value;
        if(value.StartsWith("You do not have permission"))return "Bu işlemi gerçekleştirme yetkiniz yok.";
        if(value.StartsWith("Payment is not complete. Remaining: "))return "Ödeme tamamlanmadı. Kalan tutar: "+value.Split(':')[1].Trim();
        if(value.EndsWith(" rows exported."))return value.Split(' ')[0]+" satır dışa aktarıldı.";
        if(value.StartsWith("Added: "))return value.Replace("Added: ","Eklenen: ").Replace("Skipped: ","Atlanan: ");
        int split=value.IndexOf('\n');
        string first=split<0?value:value[..split];
        if(first.StartsWith("Delete reservation "))return first[19..].TrimEnd('?')+" numaralı rezervasyon silinsin mi?\nRezervasyon arşivlenecek ve ödemeleri silinecek.";
        if(first.StartsWith("Delete room "))return first[12..].TrimEnd('?')+" numaralı oda silinsin mi?";
        if(first.StartsWith("Delete "))return first[7..].TrimEnd('?')+" silinsin mi?\nMüşterinin geçmiş rezervasyonları da arşivlenip silinecek.";
        return T(first)+(split<0?"":value[split..]);
    }

    private sealed class CaptionKey
    {
        public string Source="", Last="";
        public string Render(string current)
        {
            if(current!=Last)Source=current;
            return Last=T(Source);
        }
    }
    private static readonly ConditionalWeakTable<object,CaptionKey> keys=new();
    private static CaptionKey Key(object o)=>keys.GetValue(o,_=>new CaptionKey());
    public static string Original(Control c)=>keys.TryGetValue(c,out var key)?key.Source:c.Text;

    public static void Set(bool turkish)
    {
        Turkish=turkish;
        foreach(var w in Application.OpenForms.OfType<HotelWindow>().ToArray())
            if(!w.IsDisposed)w.TranslateWindow();
    }

    public static void FormatCell(object? sender,DataGridViewCellFormattingEventArgs e)
    {
        if(!Turkish || e.ColumnIndex<0 || sender is not DataGridView grid || e.Value is not string value)return;
        if(grid.Columns[e.ColumnIndex].Name is "Visit" or "Status" or "RoomType" or "PaymentMethod" or "ReservationStatus" or "PaymentStatus" or "MovementStatus" or "MovementType")
        {e.Value=T(value);e.FormattingApplied=true;}
    }

    public static void Headers(DataGridView grid)
    {
        foreach(DataGridViewColumn col in grid.Columns)
        {
            col.HeaderText=Key(col).Render(col.HeaderText);
            if(col.Name is "In" or "Out")col.DefaultCellStyle.FormatProvider=Culture;
        }
        grid.Invalidate();
    }

    public static void Apply(Control c)
    {
        if(c is LanguageBar || c.Name=="AccountName")return;
        if(c is DataGridView grid){Headers(grid);return;}
        if(c is TextBox box){box.PlaceholderText=Key(box).Render(box.PlaceholderText);return;}
        if(c is DeskPicker){c.Invalidate();return;}
        if(c is Label or ButtonBase or HotelWindow)
        {
            var key=Key(c);
            c.Text=key.Render(c.Text);
            if(c is ButtonBase && !string.IsNullOrEmpty(c.Text))c.AccessibleName=c.Text;
        }
        foreach(Control child in c.Controls)Apply(child);
    }

    // Re-evaluate text assigned after a refresh without altering the underlying values.
    public static void Write(Control c,string source)
    {
        var key=Key(c);key.Source=source;key.Last=T(source);c.Text=key.Last;
    }
}

internal sealed class LanguageBar : Panel
{
    private readonly Button tr, en;
    private readonly Color cream=Color.FromArgb(255,242,220);
    private readonly Font regular=new("Segoe UI",9f);
    private readonly Font selected=new("Segoe UI",9f,FontStyle.Bold);
    public LanguageBar()
    {
        Dock=DockStyle.Right;
        Width=120;
        DoubleBuffered=ResizeRedraw=true;
        BackColor=HotelTheme.Khaki;
        tr=Make("TR","Türkçe",true);
        en=Make("EN","English",false);
        Controls.AddRange(new Control[]{tr,en});
        
        PositionButtons();
    }
    private Button Make(string text,string lang,bool isTr)
    {
        var b=new Button {Text=text,AccessibleName=lang,FlatStyle=FlatStyle.Flat,
            BackColor=HotelTheme.Khaki,Cursor=Cursors.Hand,TabStop=true};
        b.FlatAppearance.BorderSize=0;
        b.FlatAppearance.MouseOverBackColor=HotelTheme.Khaki;
        b.FlatAppearance.MouseDownBackColor=HotelTheme.Khaki;
        bool hover=false;
        b.MouseEnter+=(_,_)=>{hover=true;b.Invalidate();};
        b.MouseLeave+=(_,_)=>{hover=false;b.Invalidate();};
        b.Click+=(_,_)=>Ui.Set(isTr);
        b.Paint+=(_,e)=>{
            var g=e.Graphics;
            g.Clear(HotelTheme.Khaki);
            bool active=Ui.Turkish==isTr;
            int mid=b.Width/2;
            var color=active||hover?cream:Color.FromArgb(220,210,188);
            TextRenderer.DrawText(g,text,active?selected:regular,new Rectangle(0,0,b.Width,b.Height-LogicalToDeviceUnits(2)),
                color,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            if(active||hover||b.Focused&&ShowFocusCues)
            {
                int dx=LogicalToDeviceUnits(10),y=b.Height-LogicalToDeviceUnits(3);
                using var p=new Pen(active?cream:Color.FromArgb(195,181,155),active?LogicalToDeviceUnits(2):1);
                g.DrawLine(p,mid-dx,y,mid+dx,y);
            }
        };
        return b;
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if(tr!=null && en!=null) PositionButtons();
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        PositionButtons();
    }
    private void PositionButtons()
    {
        int x=LogicalToDeviceUnits(17),y=LogicalToDeviceUnits(6);
        int mid=Width/2, gap=LogicalToDeviceUnits(2);
        tr.SetBounds(x,y,mid-gap-x,Height-2*y);
        en.SetBounds(mid+gap,y,mid-gap-x,Height-2*y);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var r=Rectangle.Inflate(ClientRectangle,-LogicalToDeviceUnits(6),-LogicalToDeviceUnits(3));
        var edge=Color.FromArgb(199,186,155);
        RoundedShape.Draw(e.Graphics,r,HotelTheme.Khaki,edge,1);
        using var p=new Pen(edge);
        int y=LogicalToDeviceUnits(11);
        e.Graphics.DrawLine(p,Width/2,y,Width/2,Height-y);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){regular.Dispose();selected.Dispose();}
        base.Dispose(disposing);
    }
}


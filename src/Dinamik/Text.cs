using System.Globalization;

namespace Dinamik;

/// <summary>Turkish and English UI text.</summary>
static class Text
{
    static bool Turkish => (Settings.Current.Language is { Length: > 0 } l ? l : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == "tr";
    static string T(string tr, string en) => Turkish ? tr : en;

    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Turkish ? "tr-TR" : "en-US");

    public static string Settings_ => T("Ayarlar", "Settings");
    public static string Exit => T("Çıkış", "Exit");
    public static string Previous => T("Önceki", "Previous");
    public static string Next => T("Sonraki", "Next");
    public static string PlayPause => T("Oynat / Duraklat", "Play / Pause");
    public static string UnknownTitle => T("Bilinmeyen parça", "Unknown track");
    public static string NewNotification => T("Yeni bildirim", "New notification");
    public static string NothingPlaying => T("Çalan bir şey yok", "Nothing playing");

    public static string Home => T("Ana sayfa", "Home");
    public static string Clipboard => T("Pano", "Clipboard");
    public static string ClipboardEmpty => T("Kopyaladıkların burada birikir. Yeniden kopyalamak için birine tıkla.", "Things you copy collect here. Click one to copy it again.");
    public static string Clear => T("Temizle", "Clear");
    public static string Copy => T("Kopyala", "Copy");
    public static string Copied => T("Kopyalandı", "Copied");
    public static string Remove => T("Kaldır", "Remove");
    public static string Image => T("Görsel", "Image");

    public static string Timer => T("Zamanlayıcı", "Timer");
    public static string TimeUp => T("Süre doldu", "Time is up");
    public static string Minutes(int n) => T($"{n} dakika", n == 1 ? "1 minute" : $"{n} minutes");
    public static string Less => T("Azalt", "Less");
    public static string More => T("Artır", "More");
    public static string Start => T("Başlat", "Start");
    public static string Pause => T("Duraklat", "Pause");
    public static string Resume => T("Sürdür", "Resume");
    public static string Cancel => T("İptal", "Cancel");

    public static string Calendar => T("Takvim", "Calendar");
    public static string CalendarNoLink => T("Etkinliklerini görmek için takvimini bağla.", "Connect your calendar to see your events.");
    public static string CalendarLoading => T("Takvim yükleniyor…", "Loading calendar…");
    public static string CalendarFailed => T("Takvim açılamadı. Bağlantıyı ve interneti kontrol et.", "The calendar could not be opened. Check the link and your connection.");
    public static string CalendarNothing => T("Yaklaşan etkinlik yok.", "Nothing coming up.");
    public static string CalendarConnect => T("Takvim bağla", "Connect calendar");
    public static string CalendarReady(int n) => T($"Bağlı. Yaklaşan etkinlik: {n}", $"Connected. Upcoming events: {n}");
    public static string CalendarBadLink => T("Bu bir takvim bağlantısı değil. https:// veya webcal:// ile başlamalı.", "That is not a calendar link. It should start with https:// or webcal://.");
    public static string CalendarPlaceholder => T("Gizli iCal adresi", "Secret iCal address");
    public static string Untitled => T("Adsız etkinlik", "Untitled event");
    public static string AllDay => T("Tüm gün", "All day");
    public static string InMinutes(int n) => T($"{n} dakika sonra", n == 1 ? "In 1 minute" : $"In {n} minutes");
    public static string Day(DateTime day, DateTime now) => (day.Date - now.Date).Days switch
    {
        0 => T("Bugün", "Today"),
        1 => T("Yarın", "Tomorrow"),
        _ => day.ToString(Turkish ? "d MMMM dddd" : "dddd, MMMM d", Culture),
    };

    public static string Downloads => T("İndirilenler", "Downloads");
    public static string Downloading => T("İndiriliyor…", "Downloading…");
    public static string DownloadDone => T("İndirme tamamlandı", "Download complete");
    public static string ShowInFolder => T("Klasörde göstermek için tıkla", "Click to show it in its folder");
    public static string Waiting => T("bekliyor", "waiting");
    public static string PerSecond => T("/sn", "/s");
    public static string Bytes(long n) => n switch
    {
        < 1 << 20 => $"{n / 1024.0:0} KB",
        < 1 << 30 => string.Create(CultureInfo.CurrentCulture, $"{n / 1048576.0:0.0} MB"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{n / 1073741824.0:0.00} GB"),
    };

    public static string SensorOn(Sensor s) => s == Sensor.Camera ? T("Kamera kullanılıyor", "Camera in use") : T("Mikrofon kullanılıyor", "Microphone in use");

    public static string Tray => T("Dosya tepsisi", "File tray");
    public static string TrayEmpty => T("Dosyaları buraya bırak", "Drop files here");
    public static string Files(int n) => T($"{n} öğe", n == 1 ? "1 item" : $"{n} items");
    public static string Missing => T("Bulunamadı", "Not found");
    public static string Share => T("Paylaş", "Share");

    public static string Favorites => T("Favori şarkılar", "Favourite songs");
    public static string Like => T("Favorilere ekle", "Add to favourites");
    public static string Unlike => T("Favorilerden çıkar", "Remove from favourites");

    public static string Updates => T("Güncellemeler", "Updates");
    public static string UpdatesHint => T("Günde bir kez GitHub'a yeni sürüm var mı diye bakar. Sen onaylamadan bir şey yüklenmez.", "Asks GitHub once a day for a newer version. Nothing is installed until you say so.");
    public static string UpdateCheck => T("Şimdi denetle", "Check now");
    public static string UpdateChecking => T("Denetleniyor…", "Checking…");
    public static string UpdateNone => T("En yeni sürümü kullanıyorsun.", "You have the newest version.");
    public static string UpdateFound(Version v) => T($"Dinamik {v} hazır", $"Dinamik {v} is available");
    public static string UpdateTap => T("Yüklemek için tıkla", "Click to install");
    public static string UpdateInstall => T("Yükle", "Install");
    public static string UpdateOpen => T("Sayfasını aç", "Open its page");
    public static string UpdateDownloading(string percent) => T($"İndiriliyor… {percent}", $"Downloading… {percent}");
    public static string UpdateCheckFailed => T("Denetlenemedi. İnternet bağlantını kontrol et.", "Could not check. Check your internet connection.");
    public static string UpdateFailed => T("Yüklenemedi. Yeniden dene.", "Could not install. Try again.");

    public static string Extensions => T("Eklentiler", "Extensions");
    public static string ExtensionsHint => T("Eklenti, bilgisayarında senin yetkilerinle çalışan bir programdır. Yalnızca güvendiklerini aç.", "An extension is a program that runs on your computer with your rights. Turn on only those you trust.");
    public static string ExtensionSlow => T("Zamanında yanıt vermedi", "Did not answer in time");
    public static string ExtensionBadOutput => T("Çıktısı okunamadı", "Its output could not be read");
    public static string OpenFolder => T("Klasörü aç", "Open folder");
    public static string LookAgain => T("Yeniden tara", "Look again");

    public static string Shortcuts => T("Kısayollar", "Shortcuts");
    public static string ShortcutsHint => T("Sık kullandığın program, klasör ve dosyalar.", "Programs, folders and files you use often.");
    public static string ShortcutsEmpty => T("Program, klasör ya da dosya ekle. Masaüstünden buraya sürükleyebilirsin.", "Add a program, folder or file. You can drag it here from the desktop.");
    public static string Add => T("Ekle", "Add");

    public static string Weather => T("Hava durumu", "Weather");
    public static string WeatherHint => T("Şimdi, önümüzdeki saatler ve günler. Veri: Open-Meteo.com", "Now, the next hours and days. Data: Open-Meteo.com");
    public static string WeatherEmpty => T("Hava durumu için şehrini seç.", "Pick your city to see its weather.");
    public static string WeatherFailed => T("Hava durumu alınamadı. İnternet bağlantını kontrol et.", "Could not get the weather. Check your internet connection.");
    public static string ChooseCity => T("Şehir seç", "Pick a city");
    public static string City => T("Şehir", "City");
    public static string CityHint => T("Yaz ve listeden seç. Konumun kendiliğinden alınmaz.", "Type and pick from the list. Your location is never read.");
    public static string Loading => T("Yükleniyor…", "Loading…");
    public static string WeatherDetails(string feels, string humidity, string wind) => T($"Hissedilen {feels} · Nem {humidity} · Rüzgâr {wind}", $"Feels like {feels} · Humidity {humidity} · Wind {wind}");
    public static string WeatherName(int code) => code switch
    {
        0 => T("Açık", "Clear"),
        1 or 2 => T("Parçalı bulutlu", "Partly cloudy"),
        3 => T("Bulutlu", "Cloudy"),
        45 or 48 => T("Sisli", "Fog"),
        >= 51 and <= 57 => T("Çiseleme", "Drizzle"),
        >= 61 and <= 67 => T("Yağmurlu", "Rain"),
        >= 71 and <= 77 or 85 or 86 => T("Karlı", "Snow"),
        >= 80 and <= 82 => T("Sağanak", "Showers"),
        >= 95 => T("Gök gürültülü", "Thunderstorm"),
        _ => "",
    };

    public static string System => T("Sistem", "System");
    public static string SystemHint => T("Ses, işlemci, bellek ve pil. Şarj ve Bluetooth bağlantısını da haber verir.", "Volume, processor, memory and battery. Also tells about charging and Bluetooth connections.");
    public static string Processor => T("İşlemci", "Processor");
    public static string Graphics => T("Ekran kartı", "Graphics");
    public static string Memory => T("Bellek", "Memory");
    public static string Volume => T("Ses düzeyi", "Volume");
    public static string Mute => T("Sesi kapat / aç", "Mute / unmute");
    public static string Second => T("sn", "s");
    public static string Battery => T("Pil", "Battery");
    public static string BatteryLow => T("Pil azaldı", "Battery is low");
    public static string PluggedIn => T("Prize takılı", "Plugged in");
    public static string Unplugged => T("Pille çalışıyor", "On battery");
    public static string Charged => T("Doldu", "Charged");
    public static string Connected => T("Bağlandı", "Connected");
    public static string TimeLeft(TimeSpan t) => T($"{(int)t.TotalHours} sa {t.Minutes} dk kaldı", $"{(int)t.TotalHours} h {t.Minutes} min left");

    public static string Pages => T("Sayfalar", "Pages");
    public static string ClipboardHint => T("Kopyaladıklarını adada tutar. Diske yazılmaz, Dinamik kapanınca silinir.", "Keeps what you copy in the island. Never saved to disk, gone when Dinamik closes.");
    public static string TimerHint => T("Geri sayım adada görünür, süre dolunca ses çalar.", "The countdown shows in the island and rings when it ends.");
    public static string CalendarHint => T("Bu ay ve yaklaşan etkinlikler. Başlamadan 10 dakika önce haber verir.", "This month and what is coming up. Tells you 10 minutes before it starts.");
    public static string CalendarLink => T("Takvim bağlantısı", "Calendar link");
    public static string CalendarLinkHint => T("Google Takvim: Ayarlar > takvimin > iCal biçiminde gizli adres. Outlook ve iCloud'un yayınlama bağlantısı da olur. Şifreli saklanır.", "Google Calendar: Settings > your calendar > Secret address in iCal format. Outlook and iCloud publishing links work too. Stored encrypted.");
    public static string DownloadsHint => T("İndirilenler klasörüne inen dosyaların miktarı ve hızı.", "Amount and speed of files arriving in your Downloads folder.");
    public static string Sensors => T("Kamera ve mikrofon uyarısı", "Camera and microphone notice");
    public static string SensorsHint => T("Biri kullanılınca hangi uygulama olduğunu söyler, kullanım sürdükçe adada nokta yanar. Yeşil kamera, turuncu mikrofon.", "Names the app when one is used and keeps a dot in the island meanwhile. Green is the camera, orange the microphone.");
    public static string TrayHint => T("Dosyaları adanın üstüne sürükle, sonra istediğin yere geri sürükle. Kopyası alınmaz.", "Drag files onto the island, then drag them out where you need them. No copies are made.");
    public static string Levels => T("Ses ve parlaklık", "Volume and brightness");
    public static string LevelsHint => T("Değiştiğinde adada düzeyini gösterir.", "Shows the level in the island when it changes.");
    public static string Theme => T("Renk", "Colour");
    public static string ThemeHint => T("Açık renkler, yazı okunsun diye koyulaştırılır.", "Light colours are darkened so that text stays readable.");
    public static string ThemeName(string id) => id switch
    {
        "graphite" => T("Grafit", "Graphite"), "midnight" => T("Gece mavisi", "Midnight"), "ocean" => T("Okyanus", "Ocean"), "forest" => T("Orman", "Forest"),
        "plum" => T("Mürdüm", "Plum"), "wine" => T("Bordo", "Wine"), "coffee" => T("Kahve", "Coffee"),
        "accent" => T("Windows rengi", "Windows accent"), "custom" => T("Kendi rengim", "My own"), _ => T("Siyah", "Black"),
    };
    public static string Transparency => T("Saydamlık", "Transparency");
    public static string TransparencyHint => T("Arkadaki pencere hafifçe görünür.", "Lets the window behind shine through a little.");
    public static string Notch => T("Çentik biçimi", "Notch shape");
    public static string NotchHint => T("Ada havada durmaz, ekranın üst kenarına yapışır.", "The island hangs from the edge of the screen instead of floating.");
    public static string General => T("Genel", "General");
    public static string Appearance => T("Görünüm", "Appearance");
    public static string StartWithWindows => T("Windows ile başlat", "Start with Windows");
    public static string StartWithWindowsHint => T("Oturum açınca ada kendiliğinden gelir.", "The island appears when you sign in.");
    public static string Notifications => T("Bildirimleri göster", "Show notifications");
    public static string NotificationsHint => T("Gelen Windows bildirimleri adada belirir.", "Incoming Windows notifications appear in the island.");
    public static string NotificationsDenied => T("Windows izin vermiyor. Bildirim erişimini açmak için tıkla.", "Windows is blocking access. Click to allow notification access.");
    public static string Banners => T("Windows balonlarını gizle", "Hide Windows banners");
    public static string BannersHint => T("Bildirimler yalnızca adada belirir. Kapatınca eski ayarların geri gelir.", "Notifications appear only in the island. Turning this off restores your previous settings.");
    public static string Fullscreen => T("Tam ekranda gizle", "Hide in full screen");
    public static string FullscreenHint => T("Oyun ve videolarda ada yoldan çekilir.", "The island gets out of the way in games and videos.");
    public static string Screen => T("Ekran", "Screen");
    public static string ScreenHint => T("Adanın duracağı ekran.", "Where the island lives.");
    public static string PrimaryScreen => T("Ana ekran", "Primary screen");
    public static string TopGap => T("Üst boşluk", "Top gap");
    public static string TopGapHint => T("Ekranın üst kenarına uzaklık.", "Distance from the top edge of the screen.");
    public static string Equalizer => T("Ses çubukları", "Sound bars");
    public static string EqualizerHint => T("Müzik çalarken hareket eder. Kapatmak pil tasarrufu sağlar.", "They move while music plays. Turn off to save battery.");
    public static string Language => T("Dil", "Language");
    public static string LanguageHint => T("Adanın ve ayarların dili.", "Used by the island and settings.");
    public static string SystemLanguage => T("Windows dili", "Windows language");
}

<h1 align="center">Dinamik</h1>
<p align="center">Windows için, olması gerektiği gibi hareket eden bir dinamik ada.</p>
<p align="center"><img src="docs/demo.gif" width="480" alt="Şarkıyı gösteren, üstüne gelince açılan ve bildirim gösteren ada"></p>
<p align="center"><a href="README.md">English</a></p>

## Neler yapar

- Ekranın üst ortasında **küçük bir saat** olarak durur, üstüne gelince açılır.
- **Müzik:** kapak, şarkı adı, ilerleme çubuğu, önceki, oynat/duraklat ve sonraki. Windows'un medya denetimlerinde görünen her çalarla çalışır.
- **Bildirimler** adada belirir. Tıklayınca ilgili uygulama açılır.
- **Çift bildirim yok:** Windows'un kendi balonlarını gizleyebilir. Kurulumda sorulur, ayarlardan değiştirilir; kapatınca, çıkınca veya kaldırınca eski ayarların geri gelir.
- **Favori şarkılar:** hangi oynatıcıda olursa olsun, çalarken kalbe bas. Favoriye tıklayınca Spotify'da ya da YouTube'da aranır.
- **Kısayollar:** sık kullandığın program, klasör ve dosyalar tek tıkla açılır. Masaüstünden sürükleyerek ekle.
- **Dosya tepsisi:** dosyaları adanın üstüne sürükle, sonra tek tek ya da hep birlikte geri sürükle. Kopyalama ve paylaşma da var. Dosyalar yerinde kalır; yalnızca web sayfasından alınan görsel gibi kaybolacak olanlar kopyalanır.
- **Pano:** Dinamik açıkken kopyaladığın metinler, görseller ve dosyalar. Birine tıklayınca yeniden kopyalanır. Yalnızca bellekte tutulur, parola yöneticilerinin gizli işaretlediği kopyalar atlanır.
- **Zamanlayıcı:** süreyi seç, geri sayım küçük adada görünsün, bitince çalsın.
- **Takvim:** bu ay, yaklaşan etkinlikler ve başlamadan 10 dakika önce haber. Takviminin gizli iCal bağlantısını (Google, Outlook, iCloud) ayarlara yapıştır. Bağlantı şifreli saklanır.
- **İndirmeler:** ne kadarı indi, ne hızda iniyor, bitince haber. Chrome, Edge, Firefox, Opera ve Chromium tabanlı diğer tarayıcılarla çalışır.
- **Kamera ve mikrofon:** birini kullanmaya başlayan uygulamanın adını söyler, kullanım sürdükçe adada yeşil ya da turuncu nokta yanar.
- **Ses ve parlaklık:** tuşla, fareyle ya da başka bir programla değiştiğinde düzeyi gösterir.
- **Sistem:** ses çubuğu, işlemci, ekran kartı, bellek ve ağ; bilgisayarın ve Bluetooth cihazlarının pili. Pil azalınca, şarj takılıp çıkınca ve cihaz bağlanınca haber verir.
- **Hava durumu:** seçtiğin şehir için şimdi, önümüzdeki saatler ve beş gün. Konumun hiç okunmaz, şehir seçmeden internete bağlanılmaz. Veri: [Open-Meteo.com](https://open-meteo.com/).
- **Temalar:** sekiz hazır renk, Windows rengi ya da kendi rengin, ayarlanabilir saydamlıkla. Ada gibi havada dursun ya da çentik gibi üst kenara yapışsın.
- **Eklentiler:** istediğin dille kendi kartını yaz. [Nasıl yapılır (İngilizce)](docs/extensions.md)
- **Kendini günceller:** günde bir kez yeni sürüme bakar, indirilen dosyayı yayımlanan SHA-256 ile karşılaştırır, sen onaylayınca yükler.
- **Yoldan çekilir:** odağı çalmaz, görev çubuğunda ve Alt+Tab'da görünmez, kapalıyken tıklamaları alttaki pencereye geçirir, tam ekran oyun ve videolarda gizlenir.
- **Ayarlar:** Windows ile başlatma, ekran seçimi, üst boşluk, ses çubukları, Türkçe ve İngilizce. Adaya sağ tıkla ya da tepsi simgesini kullan.

## Kurulum

`Dinamik-Setup-x.y.z.exe` dosyasını çalıştır. Yalnızca senin hesabına kurulur, yönetici izni istemez. Paket henüz imzalı olmadığı için Windows SmartScreen uyarısı gösterebilir.

Windows 10 sürüm 2004 veya üstü, 64 bit gerekir. Windows 11'de geliştirildi ve denendi.

## Derleme

[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) ve kurulum paketi için [Inno Setup 6](https://jrsoftware.org/isinfo.php) yeterli.

```powershell
dotnet run --project src/Dinamik
./build.ps1
```

## Bilinen sınırlar

- Windows balonları gizliyken, üzerlerindeki düğmelere (örneğin aramayı yanıtlama) yalnızca bildirim merkezinden veya uygulamanın kendisinden ulaşılır. Bir uygulamanın ilk bildirimi yine balonla gelebilir.
- Gizli işaretlemeyen bir programdan kopyalanan parola pano sayfasında görünür. Oradan kaldırabilir ya da sayfayı ayarlardan kapatabilirsin. Metinler biçimlendirmesi olmadan geri gelir.
- İndirmelerde yüzde değil miktar ve hız görünür, çünkü tarayıcılar indirme sürerken toplam boyutu paylaşmaz. Yalnızca Windows'un İndirilenler klasörü izlenir.
- Çoklu monitör ve farklı ölçekli ekranlarda henüz denenmedi.

## Lisans

[MIT](LICENSE)

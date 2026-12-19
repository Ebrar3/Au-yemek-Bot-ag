# 🍽️ AÜ Yemekhane Asistanı (Aü Bot)

**BLM4581 Ağ Tabanlı Teknolojiler ve Uygulamaları – Dönem Projesi (2026–2027 Güz)**

Ankara Üniversitesi yemekhanelerinin aylık Excel (`.xlsx`) formatında yayınlanan **Öğle, Akşam ve Vejetaryen** menülerini otomatik okuyup veritabanına aktaran, öğrencilerin günlük menülere ve aylık takvime kalori bilgileriyle hızlıca ulaşmasını, yemekleri puanlayıp yorumlamasını ve seçenek/buton tabanlı etkileşimli sohbet botu (Web + Telegram + Mobil API) üzerinden menü sorgulamasını sağlayan **ASP.NET Core 10 Razor Pages** web portalıdır.

---

## 🔗 Proje Bağlantıları

- **GitHub Deposu:** [https://github.com/Ebrar3/Au-yemek-Bot-ag](https://github.com/Ebrar3/Au-yemek-Bot-ag)
- **Google Drive Klasörü (Haftalık Videolar, Plan Belgesi ve Sunumlar):** [📁 Aü Bot – Google Drive Klasörü](https://drive.google.com/drive/folders/1gdzgAqUthiMHn-1JxiCzeMu-EAfMtFEu)

---

## 👥 Grup Üyeleri ve Haftalık Liderlik Takvimi

| Ad Soyad | Öğrenci No | GitHub | Lider Olduğu Haftalar |
|---|---|---|---|
| **Yılmaz Emre Gündaş** | 23291244 | [@gundasyemre](https://github.com/gundasyemre) | 1., 2. ve 3. haftalar |
| **Arife Ebrar Üstüner** | 23291207 | [@Ebrar3](https://github.com/Ebrar3) | 4., 5. ve 6. haftalar |
| **Efe Can Seymen** | 23291006 | [@efecanseymen](https://github.com/efecanseymen) | 7., 8. ve 9. haftalar |

---

## 🛠️ Kullanılan Teknolojiler ve Mimariler

- **Web Çatısı:** ASP.NET Core 10 Razor Pages (`net10.0`)
- **Veritabanı & ORM:** Microsoft SQL Server LocalDB (`AuBotDb`) + Entity Framework Core 10 (Code-First, Migration, Seed Data)
- **Kimlik Doğrulama & Yetkilendirme:** ASP.NET Core Identity (`Yonetici` ve `Ogrenci` rolleri, `[Authorize(Roles = "Yonetici")]`)
- **Excel Menü Ayrıştırma:** `ClosedXML` (`0.104.2`) — Gerçek Ekim ve Kasım 2026 Öğle/Akşam/Vejetaryen Excel listelerinin otomatik ayrıştırılması, Regex ile kalori çıkarımı ve hatalı tarih/kalori otomatik düzeltmesi
- **Arayüz:** Bootstrap 5 (mobil uyumlu / responsive tasarım)
- **Planlanan / Sıradaki Modüller (6–9. Haftalar):** RESTful Web API + Swagger UI (`Swashbuckle`), Seçenek/Buton Tabanlı Web Sohbet Botu, Telegram Bot API (`Telegram.Bot`) ve `Chart.js` İstatistik Grafikleri

---

## ✅ Tamamlanan Modüller ve Özellikler

### Öğrenci & Ziyaretçi Ekranları
- **Bugünün Menüsü (`/`):** Tarih seçici, Önceki/Sonraki Gün geçişi ve **☀️ Öğle / 🌙 Akşam / 🥗 Vejetaryen** sekmeli menü + kalori görünümü.
- **Aylık Yemek Takvimi (`/Takvim`):** Ay bazlı 7 sütunlu takvim, öğün türü filtresi ve yemek adı araması.
- **Yemek Havuzu ve Kategoriler (`/Yemekler`, `/Kategoriler`):** Arama/filtreleme destekli yemek listesi, kalori bilgisi ve yemek detay sayfası.
- **Kullanıcı Hesapları (`/Hesap/Giris`, `/Hesap/Kayit`, `/Hesap/Cikis`):** ASP.NET Core Identity ile kayıt (otomatik `Ogrenci` rolü), çerez tabanlı giriş ve güvenli çıkış.

### Yönetici Paneli (`Yonetici` Rolü Gerekir)
- **Yönetici Kontrol Paneli (`/Yonetim`):** Toplam menü/yemek/kategori/Excel aktarım KPI kartları, bugünün 3 öğün menü durumu, aylık menü doluluk tablosu ve hızlı yönetim modülleri.
- **Aylık Excel Menü Yükleme (`/Menuler/ExcelYukle`):** `.xlsx` dosyalarından tek tıkla menü aktarımı, baskın aya göre hatalı tarih tespiti/düzeltmesi (örn. `30.10.2026` → `30.11.2026`), kalori toplamı doğrulaması ve `MenuYuklemeleri` yükleme geçmişi.
- **Menü, Yemek ve Kategori CRUD (`/Menuler`, `/Yemekler`, `/Kategoriler`):** Takvim üzerinden yeni menü ekleme, canlı kalori hesaplama, düzenleme ve silme.
- **Öğrenci Yorumları Moderasyonu (`/Yonetim/Yorumlar`):** Öğrenci puan/yorumlarını durum ve puana göre filtreleme, onaylama, yayından gizleme, toplu onaylama ve kalıcı silme.

---

## 🗄️ Veritabanı Tabloları

- **Proje Tabloları:** `Kategoriler` (1–N) `Yemekler`, `Menuler` (N–N, `MenuYemekleri` ara tablosu ile) `Yemekler`, `MenuYuklemeleri` (1–N `SetNull`) `Menuler`, `Degerlendirmeler` (`MenuId`, `YemekId`, `Puan`, `Yorum`, `Onaylandi`).
- **ASP.NET Core Identity Tabloları:** `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetRoleClaims`, `AspNetUserLogins`, `AspNetUserTokens`.

---

## 🚀 Kurulum ve Çalıştırma Adımları

### 1. Depoyu Klonlayın
```bash
git clone https://github.com/Ebrar3/Au-yemek-Bot-ag.git
cd Au-yemek-Bot-ag
```

### 2. Uygulamayı Çalıştırın (Otomatik Veritabanı & Excel Kurulumu)
Uygulama ilk kez başlatıldığında `Program.cs` içerisindeki başlangıç mekanizması:
1. Bekleyen tüm **EF Core Migration** dosyalarını SQL Server LocalDB (`AuBotDb`) üzerinde otomatik uygular.
2. `Yonetici` ve `Ogrenci` rollerini ve varsayılan demo hesaplarını oluşturur.
3. `OrnekMenuler/` klasöründeki **5 gerçek Excel menü dosyasını** (Ekim & Kasım 2026 Öğle, Akşam ve Vejetaryen) otomatik olarak veritabanına aktarır.

**Visual Studio ile:**
- `AuBot.sln` çözüm dosyasını açın ve üstteki **▶ (Başlat / F5)** butonuna basın.

**Terminal (CLI) ile:**
```bash
cd AuBot
dotnet run --launch-profile https
```

### 3. Demo Hesapları

| Rol | E-posta | Şifre |
|---|---|---|
| **Yönetici** | `admin@aubot.edu.tr` | `Admin123` |
| **Öğrenci** | `ogrenci@aubot.edu.tr` | `Ogrenci123` |

### 4. Gizli Bilgiler (User Secrets – İlerleyen Haftalar İçin)
Telegram Bot Token veya benzeri hassas anahtarlar kesinlikle depoya eklenmez:
```bash
cd AuBot
dotnet user-secrets init
dotnet user-secrets set "Telegram:BotToken" "TELEGRAM_BOT_TOKEN_BURAYA"
```

---

## 🌿 Git Branch ve İş Akışı Kuralları (6. Haftadan İtibaren)

6. haftadan itibaren ekip içi geliştirme süreçleri doğrudan `main` dalı yerine **özellik dalları (feature branch)** ve **Pull Request (PR)** üzerinden yürütülecektir:

```bash
# 1. Güncel main dalını çekin
git checkout main
git pull origin main

# 2. Görevinize uygun yeni bir branch oluşturun
git checkout -b hafta6/arife-swagger

# 3. Değişiklikleri geliştirip commit ve push yapın
git add .
git commit -m "Hafta 6 (Arife): Swagger UI entegrasyonu ve API testleri"
git push -u origin hafta6/arife-swagger

# 4. GitHub üzerinden Pull Request (PR) açarak main dalına birleştirin
```

---

## 💬 Sohbet Botu İşleyişi (Seçenek / Buton Tabanlı – 7–8. Haftalar)

Sohbet ekranı açıldığında kullanıcı metin yazmak zorunda kalmadan tıklanabilir seçenek butonlarıyla ilerler:
- **Varsayılan Açılış:** Bugünün **Öğle Menüsü** (yemekler, kaloriler ve ortalama puanlar) gösterilir.
- **Seçenekler:** `⭐ Puanlama`, `🌙 Akşam Yemeği` / `☀️ Öğle Yemeği`, `🥗 Vejetaryen Menü`, `⏭️ Ertesi Günün Menüsü`, `⏮️ Önceki Günün Menüsü`, `🆘 Yardım` (ekip iletişim e-postası).

---

## ⭐ Sohbet İçinden Hızlı Puanlama, 🆘 Yardım ve 🤖 Telegram Botu (7–8. Haftalar – Yılmaz)

**Web sohbeti (`/Sohbet`):**
- `⭐ Puanlama` → menüdeki yemekler buton olarak gelir → yemeğe tıkla → `⭐`…`⭐⭐⭐⭐⭐` seç → puan `Degerlendirmeler` tablosuna kaydedilir (aynı yemek tekrar puanlanırsa güncellenir). Giriş yapmamış kullanıcıya "Giriş Yap" bağlantısı gösterilir.
- Üst çubuktaki `🆘 Yardım` butonu ekip iletişim e-postasını tıklanabilir (`mailto:`) olarak gösterir. Adres `appsettings.json → Bot:DestekEposta` ayarından değiştirilir.

**Telegram botu (`Services/TelegramBotServisi.cs`):**
- Web sohbetindeki butonların aynısı Telegram'da Inline Keyboard olarak gelir (ikisi de `BotServisi`'ni kullanır).
- Butonlarla puanlama: Telegram puanları `telegram:{chatId}` kullanıcısıyla kaydedilir.
- `🔔 Günlük Menü Bildirimine Abone Ol` / `🔕 İptal Et` butonları (`/abone`, `/iptal` komutları da çalışır). Aboneler `TelegramAboneleri` tablosunda tutulur; her gün `Telegram:BildirimSaati` (varsayılan `10:30`) saatinde günün öğle menüsü gönderilir.
- Sunumda beklemeden denemek için: Yönetici girişi yapıp Swagger'dan `POST /api/telegram/bildirim-gonder`. Durum: `GET /api/telegram/durum`.

**Telegram'ı çalıştırma:**
1. Telegram'da `@BotFather` → `/newbot` → token'ı kopyalayın.
2. `cd AuBot` → `dotnet user-secrets set "Telegram:BotToken" "TOKEN"`
3. Uygulamayı başlatın, botunuza `/start` yazın. (Token yoksa bot kapalı kalır, site normal çalışır.)

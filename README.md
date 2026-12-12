# Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| | |
|---|---|
| **Öğrenci No** | Y255012160 |
| **Ad Soyad** | Emre Çelik |
| **Ders Grubu** | 1. Öğretim B Grubu |
| **GitHub** | https://github.com/emrcelik06/VetKlinik |

---

## 1. Proje Hakkında

VetKlinik; bir veteriner kliniğinin hizmetlerini, veteriner hekimlerini, evcil hayvanların aşı ve muayene geçmişini ve hayvan sahiplerinin randevularını yöneten bir web uygulamasıdır. ASP.NET Core MVC (.NET 10) ile geliştirilmiştir.

Uygulama ayrıca bir **MCP (Model Context Protocol) sunucusu** içerir. Böylece hayvan sahibi bir yapay zekâ asistanına *"Rıfkı'nın bir sonraki aşısı ne zaman?"* diye sorduğunda asistan cevabı doğrudan bu uygulamadan alabilir, hatta randevu oluşturabilir.

### Kullanılan teknolojiler
- ASP.NET Core MVC (.NET 10 LTS), C#
- PostgreSQL + Entity Framework Core (Code First, Migration), LINQ
- ASP.NET Core Identity (rol bazlı yetkilendirme)
- ModelContextProtocol.AspNetCore (MCP C# SDK)
- Bootstrap 5, HTML5, CSS3, JavaScript, jQuery (jQuery Validation)

### Roller

| Rol | Yapabildikleri |
|---|---|
| **Admin** | Admin paneli; hizmet ve veteriner CRUD; klinik çalışma saatlerini düzenleme; tüm randevuları görme, onaylama/reddetme, reddedilen/iptal edilenleri silme; ciro raporu |
| **Veteriner** | Hekim paneli; **sadece kendi** randevularını onaylama/reddetme; muayene notu girme |
| **Üye** (hayvan sahibi) | Üye olma; evcil hayvan ve aşı kaydı CRUD; randevu alma/iptal; MCP anahtarı oluşturma |

Admin hesabı: `Y255012160@sakarya.edu.tr` / `sau` (uygulama ilk açılışta otomatik oluşturur).

### Temel özellikler
- **Ana sayfa:** Hizmetler, ücretler, çalışma saatleri ve hekimler veritabanından listelenir; butonlar giriş yapan kişinin rolüne göre değişir.
- **Klinik:** Hizmetler (süre ve ücretleriyle), haftalık çalışma saatleri. Çalışma saatleri admin panelinden düzenlenir; randevular yalnızca kliniğin açık olduğu gün ve saatlere alınabilir.
- **Veteriner yönetimi:** Uzmanlık alanları, verebildiği hizmetler, haftalık müsaitlik saatleri (klinik saatleri dışına çıkamaz), isteğe bağlı giriş hesabı.
- **Evcil hayvan ve aşı:** Bir üye birden fazla hayvan kaydedebilir; tür, ırk, doğum tarihi, kilo ve isteğe bağlı fotoğraf (JPG/PNG/WEBP, en fazla 2 MB); aşı adı, yapıldığı tarih, sonraki doz. Aşılar "Planlı / 30 gün içinde / Gecikti / Tamamlandı" olarak işaretlenir.
- **Randevu:**
  - Hayvan + hizmet + tarih seçilince, hekimin müsaitliği ve mevcut randevular dikkate alınarak **boş saatler** listelenir.
  - Saat elle girildiğinde uygun değilse sistem **nedenini açıklayarak uyarır** ve boş saat önerir. Hizmet süresi çakışma hesabına dahildir (ör. 30 dk'lık muayene 10:00'a alındıysa 09:45 ve 10:15 de dolu sayılır).
  - Randevu **"Bekliyor"** durumunda oluşur; Admin veya ilgili veteriner onaylar ya da reddeder (ret nedeniyle).
  - Tamamlanan randevu için hekim **muayene notu** girer; not hayvan sahibine görünür.
- **Yetkilendirme:** Bir üye adres çubuğunda id değiştirerek başka bir üyenin hayvanını, aşısını ya da randevusunu **göremez** (404 döner). Veteriner yalnızca kendi randevularına işlem yapabilir.
- **Doğrulama:** Hem istemci tarafında (jQuery Validation, sayfa yenilenmeden) hem sunucu tarafında (DataAnnotations + iş kuralları). Türkçe ondalık (750,50) desteklenir.

### Mimari: iş kuralları tek yerde

```mermaid
flowchart LR
    MVC["MVC Sayfaları<br/>(Controllers + Views)"] --> S
    API["REST API<br/>(Controllers/Api)"] --> S
    MCP["MCP Araçları<br/>(Mcp/VetKlinikMcpAraclari)"] --> S
    S["Servis Katmanı<br/>RandevuServisi<br/>EvcilHayvanServisi"] --> DB[("PostgreSQL<br/>EF Core")]
```

Randevu çakışma kontrolü, müsaitlik hesabı ve sahiplik (yetki) kontrolleri yalnızca servis katmanında yazılmıştır; MVC sayfaları, REST API ve MCP araçları aynı servisleri çağırır.

---

## 2. Veritabanı Modeli (ER Diyagramı)

```mermaid
erDiagram
    ApplicationUser ||--o{ EvcilHayvan : "sahibidir"
    ApplicationUser |o--o| Veteriner : "giriş hesabı"
    Veteriner }o--o{ Uzmanlik : "uzmanlık"
    Veteriner }o--o{ Hizmet : "verebildiği hizmet"
    Veteriner ||--o{ VeterinerMusaitlik : "müsaitlik"
    Veteriner ||--o{ Randevu : "hekim"
    Hizmet ||--o{ Randevu : "hizmet"
    EvcilHayvan ||--o{ Randevu : "hasta"
    EvcilHayvan ||--o{ AsiKaydi : "aşı"

    ApplicationUser {
        string Id PK
        string Email
        string AdSoyad
        string McpAnahtari
    }
    Veteriner {
        int Id PK
        string AdSoyad
        string Unvan
        string KullaniciId FK
    }
    Uzmanlik {
        int Id PK
        string Ad
    }
    Hizmet {
        int Id PK
        string Ad
        int SureDakika
        decimal Ucret
        string Aciklama
    }
    VeterinerMusaitlik {
        int Id PK
        int VeterinerId FK
        int Gun
        time Baslangic
        time Bitis
    }
    EvcilHayvan {
        int Id PK
        string Ad
        string Tur
        string Irk
        date DogumTarihi
        decimal Kilo
        string FotografYolu
        string SahipId FK
    }
    AsiKaydi {
        int Id PK
        int EvcilHayvanId FK
        string AsiAdi
        date YapildigiTarih
        date SonrakiDozTarihi
    }
    Randevu {
        int Id PK
        int EvcilHayvanId FK
        int VeterinerId FK
        int HizmetId FK
        datetime Baslangic
        datetime Bitis
        int SureDakika
        decimal Ucret
        string Durum
        string RedNedeni
        string MuayeneNotu
    }
    CalismaSaati {
        int Id PK
        int Gun
        bool KapaliMi
        time Acilis
        time Kapanis
    }
```

**Tasarım notları**
- `Veteriner–Uzmanlik` ve `Veteriner–Hizmet` çoka-çok ilişkilerdir (EF Core ara tabloları: `VeterinerUzmanliklari`, `VeterinerHizmetleri`).
- Randevu, oluşturulduğu andaki **süre ve ücreti** kendi üzerine kopyalar. Hizmetin fiyatı sonradan değişse bile geçmiş randevular ve ciro raporu bozulmaz.
- Randevunun `Bitis` alanı tutulduğu için çakışma kontrolü tek koşula iner: `yeni.Baslangic < mevcut.Bitis && yeni.Bitis > mevcut.Baslangic`.
- Randevusu olan hizmet, hekim veya hayvan silinemez (`DeleteBehavior.Restrict` + uygulama içi kontrol).
- `Durum` alanı veritabanında okunabilir metin olarak saklanır (Bekliyor, Onaylandi, Reddedildi, Tamamlandi, IptalEdildi).

---

## 3. Ekran Görüntüleri

| | |
|---|---|
| ![Ana sayfa](docs/ekran/ana-sayfa.png) <br/> Ana sayfa | ![Çalışma saatleri](docs/ekran/calisma-saatleri.png) <br/> Admin – klinik çalışma saatleri |
| ![Üye ol](docs/ekran/uye-ol.png) <br/> Üye ol (istemci tarafı doğrulama) | ![Hayvanlarım](docs/ekran/hayvanlarim.png) <br/> Hayvanlarım |
| ![Aşı takvimi](docs/ekran/hayvan-detay.png) <br/> Hayvan detayı (fotoğraf) ve aşı takvimi | ![Randevu al](docs/ekran/randevu-al.png) <br/> Randevu al – uygun saatler |
| ![Çakışma uyarısı](docs/ekran/randevu-cakisma.png) <br/> Uygun olmayan saat uyarısı | ![Randevularım](docs/ekran/randevularim.png) <br/> Randevularım |
| ![Hekim paneli](docs/ekran/hekim-paneli.png) <br/> Hekim paneli – onay/ret | ![Muayene notu](docs/ekran/muayene-notu.png) <br/> Muayene notu |
| ![Admin paneli](docs/ekran/admin-panel.png) <br/> Admin paneli | ![Veteriner formu](docs/ekran/veteriner-form.png) <br/> Veteriner ekleme (uzmanlık, hizmet, müsaitlik) |

---

## 4. REST API

API, entity yerine **DTO** döndürür (`Models/Dtos/ApiDtolari.cs`) ve uygun HTTP durum kodlarını kullanır. Korumalı uçlarda giriş yapılmamışsa login sayfasına yönlendirme yerine **401**, yetki yoksa **403** döner.

| Metot | Uç | Açıklama | Yetki | Durum kodları |
|---|---|---|---|---|
| GET | `/api/hizmetler` | Tüm hizmetler | Herkes | 200 |
| GET | `/api/hizmetler/{id}` | Tek hizmet | Herkes | 200, 404 |
| POST | `/api/hizmetler` | Yeni hizmet | Admin | 201, 400, 401, 403 |
| GET | `/api/veterinerler?uzmanlik=Cerrahi` | Hekimler (LINQ ile uzmanlık filtresi) | Herkes | 200 |
| GET | `/api/veterinerler/uygun?hizmetId=1&tarih=2026-12-08` | Belirli tarihte, seçilen hizmet için uygun hekimler ve boş saatler | Herkes | 200, 400, 404 |
| GET | `/api/hayvanlar/{id}/asilar` | Kendi hayvanının aşı geçmişi ve yaklaşan aşıları | Üye | 200, 401, 404 |
| GET | `/api/raporlar/hizmetler?baslangic=&bitis=` | Hizmet türüne göre randevu sayısı ve ciro (LINQ `GroupBy`) | Admin | 200, 400, 401, 403 |

### Örnek 1 – LINQ filtresi

**İstek**
```http
GET https://localhost:7002/api/veterinerler?uzmanlik=Cerrahi
```
**Cevap – 200 OK**
```json
[
  {
    "id": 1,
    "adSoyad": "Emre Çelik",
    "unvan": "Veteriner Hekim",
    "uzmanliklar": ["Cerrahi", "Dermatoloji", "Egzotik Hayvan", "Küçük Hayvan"],
    "hizmetler": ["Aşı", "Çip Takma", "Genel Muayene", "Kısırlaştırma"]
  }
]
```

### Örnek 2 – Kayıt oluşturma (201)

**İstek** (Admin oturumu ile)
```http
POST https://localhost:7002/api/hizmetler
Content-Type: application/json

{ "ad": "Ultrason", "sureDakika": 30, "ucret": 1200 }
```
**Cevap – 201 Created**
```http
Location: https://localhost:7002/api/hizmetler/7
```
```json
{ "id": 7, "ad": "Ultrason", "sureDakika": 30, "ucret": 1200, "aciklama": null }
```
Aynı istek tekrar gönderilirse: **400 Bad Request** – `{ "mesaj": "Bu isimde bir hizmet zaten var." }`

### Örnek 3 – Hatalı istekler
```http
GET https://localhost:7002/api/hizmetler/999          → 404 { "mesaj": "999 numaralı hizmet bulunamadı." }
GET https://localhost:7002/api/veterinerler/uygun     → 400 { "mesaj": "hizmetId ve tarih (yyyy-MM-dd) parametreleri zorunludur." }
GET https://localhost:7002/api/raporlar/hizmetler     → 401 (giriş yapılmamış)
```

---

## 5. MCP Sunucusu (Yapay Zekâ Entegrasyonu)

Uygulama `/mcp` adresinde bir MCP sunucusu sunar (Streamable HTTP). Araçlar `Mcp/VetKlinikMcpAraclari.cs` dosyasındadır ve MVC/API ile **aynı servis katmanını** kullanır.

| Araç | Parametreler | Açıklama |
|---|---|---|
| `hizmetleri_listele` | – | Hizmetleri id, süre ve ücretle listeler |
| `uygun_saatler` | `hizmetId`, `tarih` | O gün boş olan hekim ve saatleri listeler |
| `asi_takvimi` | `hayvanAdi` | Hayvanın geçmiş ve yaklaşan aşılarını döner |
| `randevu_olustur` ✍️ | `hayvanAdi`, `hizmetId`, `veterinerId`, `tarih`, `saat` | **Veri yazar.** "Bekliyor" durumunda randevu oluşturur; çakışma varsa nedenini ve uygun saatleri açıklar |

### Yetkilendirme
Yapay zekâ istemcisi tarayıcı gibi giriş yapamadığı için her üye **"Yapay Zekâ Bağlantısı"** sayfasından kendine kişisel bir anahtar oluşturur. İstemci her istekte bu anahtarı gönderir:
```
Authorization: Bearer <kişisel anahtar>
```
`Mcp/McpAnahtarMiddleware.cs` anahtardan kullanıcıyı bulur; anahtar yoksa **401**, kullanıcı üye değilse **403** döner. Araçlar yalnızca **o kullanıcının** hayvanlarını ve randevularını görebilir.

### MCP Inspector ile test
```powershell
$env:NODE_OPTIONS="--use-system-ca"
npx.cmd @modelcontextprotocol/inspector
```
- Transport: **Streamable HTTP**, URL: `http://localhost:5102/mcp`
- Settings → Custom Headers: `Authorization: Bearer <anahtar>`

| | |
|---|---|
| ![asi_takvimi](docs/ekran/mcp-asi-takvimi.png) <br/> `asi_takvimi("Rıfkı")` | ![uygun_saatler](docs/ekran/mcp-uygun-saatler.png) <br/> `uygun_saatler(1, "2026-12-08")` |
| ![randevu_olustur](docs/ekran/mcp-randevu-olustur.png) <br/> `randevu_olustur` – başarılı | ![çakışma](docs/ekran/mcp-cakisma.png) <br/> `randevu_olustur` – çakışma uyarısı |

---

## 6. Kurulum

1. PostgreSQL bağlantı dizesini **User Secrets** ile girin (parola depoya konmaz):
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=vetklinik;Username=postgres;Password=..." --project VetKlinik
   ```
2. Veritabanını oluşturun:
   ```bash
   dotnet ef database update --project VetKlinik
   ```
3. Çalıştırın: `dotnet run --project VetKlinik --launch-profile https` → `https://localhost:7002`

Hayvan fotoğrafları `VetKlinik/wwwroot/uploads/hayvanlar` klasörüne kaydedilir (bu klasör `.gitignore` ile depoya alınmaz).

İlk açılışta roller (Admin, Veteriner, Uye), admin hesabı, örnek hizmetler, uzmanlıklar ve klinik çalışma saatleri otomatik oluşturulur.

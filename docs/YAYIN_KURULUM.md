# Yayın ve kurulum

Her ofis için ayrı site ve ayrı veritabanı kurulur. Şifreler ve bağlantı bilgisi bu belgeye, git'e ya da sohbete yazılmaz; doğrudan sunucuya girilir.

## Hostingde gerekenler
- Windows + IIS, **ASP.NET Core 10.0.16 veya üstü** (Hosting Bundle), MSSQL 2019 veya üstü
- Ortam değişkeni tanımlama (panelden ya da `web.config` ile) ve klasöre yazma izni verme
- Ücretsiz SSL, sunucu Türkiye'de (KVKK), veritabanını da kapsayan günlük yedek
- Tek istekte 30 MB yükleme (IIS varsayılanı)
- Uygulama sitenin **kökünde** çalışmalı (alt klasörde logo, manifest ve PWA yolları çalışmaz)

## Paketi hazırlama (geliştirme bilgisayarında)
Önce tüm testler yeşil olmalı. `publish/` klasörü git'e girmez.

```powershell
Remove-Item -Recurse -Force publish -ErrorAction SilentlyContinue
```
```powershell
dotnet publish EmlakOfisi.WebUI -c Release -o publish/site
```
```powershell
dotnet tool run dotnet-ef migrations script --idempotent -p EmlakOfisi.DataAccessLayer -s EmlakOfisi.WebUI -o publish/veritabani.sql
```

- `publish/site`: sunucuya yüklenecek dosyalar.
- `publish/veritabani.sql`: tabloları kurar. Tekrar çalıştırılabilir; sadece eksik adımları uygular. İlk kurulumda da güncellemede de aynı dosya kullanılır.

Hostingde .NET 10.0.16 yoksa çalışma zamanı pakete eklenebilir (**henüz denenmedi**): publish komutuna `-r win-x64 --self-contained true` eklenir. Uygulama havuzu 64 bit olmalı ve sunucuda yine IIS'in ASP.NET Core modülü bulunmalı. Paketin ürettiği `web.config` farklıdır (`processPath` `.\EmlakOfisi.WebUI.exe` olur), sunucudaki buna göre güncellenir. Bu durumda .NET güvenlik güncellemeleri için paketi bizim yenilememiz gerekir.

## İlk kurulum
1. **Alan adı ve SSL:** Alan adını siteye bağla, SSL'i kur, panelden "HTTP'yi HTTPS'e yönlendir" ayarını aç. HTTPS olmadan giriş yapılamaz.
2. **Veritabanı:** Panelden boş veritabanı ve kullanıcısını aç. SSMS ile bağlan, **sol üstte doğru veritabanının seçili olduğunu kontrol et**, `veritabani.sql` dosyasını çalıştır. **Hata çıkarsa dur**, siteyi açma (SSMS hatadan sonra da devam eder). Tablolar yokken uygulama açılmaz. `sqlcmd` kullanılırsa `-I -b` eklenir.
3. **Dosyalar:** `publish/site` içindekileri sitenin kök klasörüne yükle.
4. **Klasör izni:** Sitenin kökünde `App_Data` klasörünü aç, uygulama havuzuna yazma izni ver. İçindeki `uploads` (fotoğraflar), `documents` (kontratlar) ve `keys` (oturum anahtarları) klasörlerini uygulama kendisi açar. Yeni kurulum başka bir ofisin `App_Data` klasörü kopyalanarak yapılmaz; `keys` siteler arasında **paylaşılmaz** (bir sitenin oturumu diğerinde geçerli olabilir).
5. **Ayarlar:** Aşağıdaki ortam değişkenlerini tanımla.

   | Ad | Değer |
   |---|---|
   | `ConnectionStrings__DefaultConnection` | Hosting firmasının verdiği bağlantı bilgisi |
   | `Bootstrap__AdminUserName` | İlk adminin kullanıcı adı |
   | `Bootstrap__AdminEmail` | İlk adminin e-postası |
   | `Bootstrap__AdminPassword` | Geçici şifre (en az 8 karakter, küçük harf ve rakam) |

   Bağlantı varsayılan olarak şifrelidir. Sertifika hatası çıkarsa önce firmadan geçerli sertifika istenir; olmazsa bağlantı bilgisine `TrustServerCertificate=True` eklenir (sunucunun kimliği doğrulanmaz, daha zayıf).

   `ASPNETCORE_ENVIRONMENT` tanımlanmaz ya da `Production` olur. **`Development` yapılmaz.**

   Panelde ortam değişkeni bölümü yoksa sunucudaki `web.config` içinde `<aspNetCore ... />` satırı şöyle açılır (değerlerde `&` yerine `&amp;`, `"` yerine `&quot;`, `<` yerine `&lt;` yazılır):

   ```xml
   <aspNetCore processPath="dotnet" arguments=".\EmlakOfisi.WebUI.dll" stdoutLogEnabled="false" stdoutLogFile=".\logs\stdout" hostingModel="inprocess">
     <environmentVariables>
       <environmentVariable name="ConnectionStrings__DefaultConnection" value="..." />
     </environmentVariables>
   </aspNetCore>
   ```
   Bu durumda `web.config` şifre içerir: bilgisayara, git'e ya da e-postaya kopyalanmaz.
6. **İlk giriş:** Siteyi aç, geçici şifreyle gir. Uygulama şifreyi değiştirmeni ister.
7. **Üç `Bootstrap__*` değişkenini sunucudan sil** (`web.config` kullandıysan satırları oradan sil) ve siteyi yeniden başlat.

## Kurulumdan sonra kontrol
- [ ] Sunucudaki ASP.NET Core sürümü 10.0.16 veya üstü (firmadan yazılı yanıt ya da `dotnet --list-runtimes`; eski sürümde site hata vermeden açılır ama güvenlik açığı kalır)
- [ ] Üç `Bootstrap__*` ayarı silindi
- [ ] `http://` adresi `https://` adresine yönleniyor
- [ ] Müşteri ve portföy ekleniyor, Türkçe arama çalışıyor ("izmir" ve "İZMİR" aynı sonuç)
- [ ] Fotoğraf ve kontrat yükleniyor, açılıyor
- [ ] Site panelden yeniden başlatılınca oturum açık kalıyor (`App_Data/keys` içinde dosya var)
- [ ] `https://<site>/App_Data/keys/` ve `https://<site>/web.config` açılmıyor (404)
- [ ] iPhone: Safari > Paylaş > "Ana Ekrana Ekle", giriş, fotoğraf, kontrat PDF'i, sesle yazma
- [ ] Android: Chrome > "Uygulamayı yükle", aynı denemeler
- [ ] Yedekten bir kez deneme amaçlı dönüldü

Kontrol sırasında eklenen kayıtlar sahte olmalı.

## Güncelleme
1. Sitenin köküne `app_offline.htm` adlı bir dosya koy (içine "Kısa süreli bakım" yaz). Uygulama durur, dosya kilitleri kalkar.
2. Site kapalıyken veritabanının ve `App_Data` klasörünün yedeğini al. Eski uygulama dosyalarını da sakla (geri dönüş için). `web.config` ve `App_Data/keys` gizli bilgi içerir: sunucuda kalır ya da şifreli yerde saklanır.
3. Yeni `veritabani.sql` dosyasını çalıştır. Hata çıkarsa dur ve "Geri dönüş" adımlarına geç. Veri silebilecek bir değişiklik varsa önceden ayrıca onaylanmış olmalı.
4. `publish/site` içindekileri yükle. **Dokunulmayacaklar:**
   - `App_Data`: fotoğraflar, kontratlar ve anahtarlar. Yükleme aracında "hedefteki fazla dosyaları sil" seçeneği kapalı olmalı.
   - `web.config`: şifre içerebilir, üzerine yazılmaz.
   - `appsettings.json`: sunucuda ofis adı ya da logo değiştirildiyse üzerine yazılmaz.

   Bu iki ayar dosyası yeni sürümle karşılaştırılır; yeni bir ayar geldiyse elle eklenir.
5. `app_offline.htm` dosyasını sil, siteyi aç ve kontrol et.

## Geri dönüş
- Sorun sadece uygulamadaysa: `app_offline.htm` koy, sakladığın eski dosyaları geri yükle.
- Veritabanı da geri alınacaksa: güncelleme öncesi veritabanı, `App_Data` ve uygulama dosyaları **birlikte** geri yüklenir. **Yedekten sonra girilen kayıtlar kaybolur**; önce bu kayıtlar not alınır.

## Yedekleme
Veritabanı ve `App_Data` **birlikte** yedeklenmeli; biri eksikse fotoğraf ve kontratlar kayıtlarla eşleşmez. Hosting yedeğine ek olarak düzenli aralıkla başka bir yere de kopya alınması önerilir. Yedekler gerçek müşteri verisi içerir, şifreli ve erişimi kısıtlı bir yerde durmalı.

`App_Data/keys` içindeki dosyalar oturum açmaya yarayan gizli anahtarlardır ve şifrelenmeden saklanır; kimseyle paylaşılmaz. Sızdığından şüphelenilirse klasörün içi silinip site yeniden başlatılır; herkes yeniden giriş yapar.

## Site açılmıyorsa
| Belirti | Olası sebep |
|---|---|
| HTTP 500.19 | ASP.NET Core Hosting Bundle kurulu değil ya da `web.config` bozuk |
| HTTP 500.31 | .NET 10 çalışma zamanı yok |
| HTTP 500.32 | 32/64 bit uyumsuzluğu |
| HTTP 500.30 | Bağlantı bilgisi yanlış, SQL sertifikasına güvenilmiyor, tablolar kurulmamış ya da ayar eksik |
| Site açılıyor ama ilk admin giremiyor | `Bootstrap__*` ayarlarından biri eksik ya da şifre kurala uymuyor |
| Giriş sayfası hata veriyor | `App_Data` klasörüne yazma izni yok |
| Giriş sayfası sürekli geri geliyor | HTTPS yok |
| Her yeniden başlatmada oturum düşüyor | `App_Data/keys` siliniyor ya da ortam yanlışlıkla `Development` |

Ayrıntılı hata için `web.config` içinde `stdoutLogEnabled="true"` yapılır, kökte `logs` klasörü açılıp yazma izni verilir, hata okunduktan sonra ayar **geri kapatılır** ve `logs` silinir.

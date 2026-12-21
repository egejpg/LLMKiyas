# 📘 Kurulum Rehberi

Bu rehber, bilgisayarında hiçbir geliştirme aracı olmayan birinin bile LLM Kıyas'ı adım adım çalıştırabilmesi için yazıldı.

- [1. Gereksinimler](#1-gereksinimler)
- [2. Yol A — Hazır exe ile çalıştırma](#2-yol-a--hazır-exe-ile-çalıştırma)
- [3. Yol B — Kaynak koddan çalıştırma](#3-yol-b--kaynak-koddan-çalıştırma)
- [4. API anahtarlarını alma](#4-api-anahtarlarını-alma)
- [5. Yerel (açık kaynak) modeller: Ollama ve LM Studio](#5-yerel-açık-kaynak-modeller-ollama-ve-lm-studio)
- [6. Anahtarları uygulamaya girme ve ilk karşılaştırma](#6-anahtarları-uygulamaya-girme-ve-ilk-karşılaştırma)
- [7. Kendi exe'ni üretme (yayınlama)](#7-kendi-exeni-üretme-yayınlama)
- [8. Sorun giderme](#8-sorun-giderme)
- [9. Uygulamayı kaldırma / sıfırlama](#9-uygulamayı-kaldırma--sıfırlama)

---

## 1. Gereksinimler

| | Hazır exe (Yol A) | Kaynak koddan (Yol B) |
|---|---|---|
| İşletim sistemi | Windows 10 veya 11 (64-bit) | Windows 10 veya 11 |
| .NET | **Gerekmez** (exe'nin içinde) | .NET 10 SDK |
| Git | Gerekmez | Önerilir (ZIP olarak da indirilebilir) |
| İnternet | Bulut modelleri için gerekli; yalnızca Ollama/LM Studio kullanırsanız gerekmez | Aynı |
| Disk | ~150 MB | ~1 GB (SDK dahil) |

> macOS ve Linux desteklenmez; uygulama Windows'a özgü WPF teknolojisiyle yazılmıştır.

---

## 2. Yol A — Hazır exe ile çalıştırma

1. Depodaki [**Releases**](https://github.com/egejpg/LLMKiyas/releases/latest) sayfasını açın.
2. **Assets** altından `LLMKiyas-<sürüm>-win-x64.zip` dosyasını indirin.
   (ARM işlemcili bir bilgisayarınız varsa ve `win-arm64` dosyası varsa onu seçin.)
3. Zip dosyasına sağ tıklayın → **Tümünü ayıkla** → bir klasör seçin (ör. `Belgeler\LLMKiyas`).
   > Zip'in içinden doğrudan çalıştırmayın; önce dışarı çıkarın.
4. `LLMKiyas.exe` dosyasına çift tıklayın.
5. **"Windows bilgisayarınızı korudu"** mavi uyarısı çıkarsa:
   **Ek bilgi** bağlantısına tıklayın → **Yine de çalıştır**.
   Bu uyarı, uygulama ücretli bir kod imzalama sertifikasıyla imzalanmadığı için gösterilir. Kaynak kodun tamamı bu depodadır.
6. Uygulama açıldı. [4. bölüme](#4-api-anahtarlarını-alma) geçin.

İsterseniz exe'ye sağ tıklayıp **Başlat'a sabitle** veya **Masaüstüne kısayol oluştur** diyebilirsiniz.

---

## 3. Yol B — Kaynak koddan çalıştırma

### 3.1 .NET 10 SDK'yı kurun

**Kolay yol (winget, Windows 10/11'de hazır gelir):** PowerShell veya Terminal açın ve şunu çalıştırın:

```powershell
winget install Microsoft.DotNet.SDK.10
```

**Alternatif:** <https://dotnet.microsoft.com/download/dotnet/10.0> adresinden **SDK → Windows → x64 Installer**'ı indirip kurun.

Kurulumdan sonra **terminali kapatıp yeniden açın** ve kontrol edin:

```powershell
dotnet --list-sdks
```

Çıktıda `10.0.xxx` ile başlayan bir satır görmelisiniz.

### 3.2 Projeyi indirin

**Git ile:**

```powershell
git clone https://github.com/egejpg/LLMKiyas.git
cd LLMKiyas
```

Git yoksa: `winget install Git.Git` ile kurabilir **ya da** GitHub sayfasında yeşil **Code → Download ZIP** düğmesiyle indirip klasöre çıkarabilirsiniz.

### 3.3 Çalıştırın

Projenin ana klasöründeyken (`LLMKiyas.sln` dosyasının olduğu yer):

```powershell
dotnet run --project src/LLMKiyas
```

İlk çalıştırmada NuGet paketleri otomatik indirilir (internet gerekir, birkaç saniye–dakika sürebilir).

### 3.4 Bir editörle açmak (isteğe bağlı)

| Editör | Nasıl? |
|---|---|
| **Visual Studio 2026** | `LLMKiyas.sln` dosyasına çift tıklayın → üstte başlangıç projesi `LLMKiyas` seçili olsun → **F5**. Kurulumda **.NET masaüstü geliştirme** iş yükü seçilmiş olmalı. |
| **Visual Studio Code** | Klasörü açın → **C# Dev Kit** eklentisini kurun → `F5` veya terminalde `dotnet run --project src/LLMKiyas`. |
| **JetBrains Rider** | `LLMKiyas.sln`'yi açın → yapılandırma olarak `LLMKiyas`'ı seçin → Run. |

> Visual Studio 2022, .NET 10'u resmi olarak desteklemez. Hata alırsanız Visual Studio 2026'yı kullanın veya komut satırından çalıştırın.

### 3.5 Testleri çalıştırın (isteğe bağlı)

```powershell
dotnet test
```

Tüm testler API anahtarı veya internet olmadan çalışır; hepsinin **Başarılı** olması gerekir.

---

## 4. API anahtarlarını alma

API anahtarı, uygulamanın sizin adınıza bir yapay zekâ servisine bağlanmasını sağlayan gizli bir paroladır.
**Kimseyle paylaşmayın, ekran görüntüsünde göstermeyin, koda yazmayın.**

Başlamak için aşağıdaki **iki ücretsiz** anahtar yeterlidir.

### 4.1 Google Gemini (ücretsiz)

1. <https://aistudio.google.com/apikey> adresine gidin ve Google hesabınızla giriş yapın.
2. Kullanım koşullarını onaylayın (ilk girişte).
3. **Create API key** (API anahtarı oluştur) düğmesine tıklayın. Bir proje seçmeniz istenirse varsayılanı kabul edin.
4. Oluşan anahtarı (`AIza...` ile başlar) **kopyalayın**.

> Ücretsiz katmanda dakikalık/günlük istek sınırı vardır; ders projesi ve denemeler için fazlasıyla yeterlidir.
> Bazı ülkelerde/hesaplarda ücretsiz katman kısıtlı olabilir; `HTTP 403` alırsanız bunu deneyin: AI Studio'da faturalandırma ayarlarını kontrol edin veya Groq/Ollama kullanın.

### 4.2 Groq (ücretsiz, çok hızlı)

1. <https://console.groq.com> adresine gidin, Google/GitHub hesabıyla veya e-postayla kayıt olun.
2. Sol menüden **API Keys**'e (<https://console.groq.com/keys>) gidin.
3. **Create API Key** → bir isim verin (ör. `llm-kiyas`) → **Submit**.
4. Gösterilen anahtarı (`gsk_...` ile başlar) **hemen kopyalayın** — bu ekran kapandıktan sonra bir daha gösterilmez.

Groq, açık kaynak modelleri (OpenAI'ın açık ağırlıklı GPT-OSS modelleri, Llama, Qwen vb.) özel donanımında çok hızlı çalıştırır.

### 4.3 Diğer sağlayıcılar (isteğe bağlı)

| Sağlayıcı | Anahtar sayfası | Not |
|---|---|---|
| OpenRouter | <https://openrouter.ai/keys> | Tek anahtarla yüzlerce model. Adı `:free` ile biten modeller ücretsizdir (ör. ⟳ ile listeyi getirip seçin). |
| OpenAI | <https://platform.openai.com/api-keys> | Ücretli; kullanmadan önce hesaba bakiye yüklemek gerekir. |
| DeepSeek | <https://platform.deepseek.com/api_keys> | Ücretli, düşük fiyatlı. |
| Anthropic Claude | <https://console.anthropic.com/settings/keys> | Ücretli. |

---

## 5. Yerel (açık kaynak) modeller: Ollama ve LM Studio

Yerel modeller **tamamen ücretsizdir**, **internet gerektirmez** ve verileriniz bilgisayarınızdan çıkmaz.
Hız, bilgisayarınızın donanımına (özellikle ekran kartı ve RAM) bağlıdır.

### 5.1 Ollama

**Kolay yol (önerilen, terminal gerekmez):** Uygulamada bir paneli **Ollama (yerel)** yapın ve panelde çıkan düğmeye basın:

- **Ollama'yı kur** → resmî kurulum dosyasını (~2 GB) ollama.com'dan ilerleme çubuğuyla indirir, dijital imzasının
  "Ollama Inc." tarafından atıldığını doğruladıktan sonra sessizce kurar (bu olmazsa `winget` ile dener), başlatır ve modeli indirir.
- **Başlat** → kurulu ama kapalı Ollama'yı arka planda başlatır. Ollama kuruluysa uygulama bunu kendisi de yapar.
- **Modeli indir** → seçili modeli ilerleme çubuğuyla indirir.

Yönetici izni gerekmez (Ollama kullanıcı klasörüne kurulur: `%LOCALAPPDATA%\Programs\Ollama`). Kurulum sırasında yaklaşık 8 GB boş alan gerekir; sonrasında Ollama yaklaşık 4 GB + model yer kaplar.
İnternet hızına göre toplam 10–30 dakika sürer (gerçek denemede kurulum dosyası + 2 GB'lık model yaklaşık 25 dakika sürdü).
Başka bir model indirmek için panelde model adını yazıp **Modeli indir**'e basın ya da **Ayarlar → Sunucu Adresleri →
Ollama'yı kur / model indir…** düğmesini kullanın.

**Elle kurulum (isteğe bağlı):**

1. <https://ollama.com/download> → **Download for Windows** → kurulumu tamamlayın.
   Kurulumdan sonra Ollama arka planda çalışır (görev çubuğunun sağında lama simgesi).
2. Bir terminal açın ve bir model indirin:

   ```powershell
   ollama pull llama3.2
   ```

   | Model | Boyut | Öneri |
   |---|---|---|
   | `llama3.2` (3B) | ~2 GB | 8 GB RAM'li bilgisayarlar için iyi başlangıç |
   | `gemma3` | ~3 GB | Dengeli |
   | `qwen3` | ~5 GB | Türkçe ve mantık sorularında güçlü |
   | `mistral` | ~4 GB | Genel amaçlı |

3. Çalıştığını doğrulayın:

   ```powershell
   ollama list
   ```

4. Uygulamada bir paneli **Ollama (yerel)** yapın, model kutusunun yanındaki **⟳** düğmesine basın: indirdiğiniz modeller listelenir.

> Model adını panele `llama3.2` veya `llama3.2:latest` olarak yazabilirsiniz.
> Ollama başka bir bilgisayarda çalışıyorsa: **Ayarlar → Sunucu Adresleri** → Ollama → `http://<ip-adresi>:11434`.

### 5.2 LM Studio

1. <https://lmstudio.ai> adresinden indirip kurun, içinden bir model indirin.
2. Sol menüde **Developer** (geliştirici) sekmesi → **Start Server** (varsayılan port 1234).
3. Uygulamada bir paneli **LM Studio (yerel)** yapın, **⟳** ile modelleri getirin.

---

## 6. Anahtarları uygulamaya girme ve ilk karşılaştırma

1. Uygulamada sağ üstteki **Ayarlar** düğmesine tıklayın (veya `Ctrl + ,`).
2. **API Anahtarları** sekmesinde ilgili sağlayıcının kutusuna anahtarı yapıştırın (`Ctrl + V`).
3. Yanındaki **Test et** düğmesine basın:
   - `✓ Bağlantı başarılı · N model` → her şey yolunda.
   - `✗ API anahtarı geçersiz (HTTP 401)` → anahtarı yeniden kopyalayın.
4. **Kaydet**'e basın. Anahtarlar şifrelenerek saklanır; bir sonraki açılışta tekrar girmeniz gerekmez.
5. Ana ekranda **Şablon** listesinden bir test promptu seçin (ör. *Mantık · Tavuk ve inek*) veya kendi sorunuzu yazın.
6. **Gönder**'e basın veya `Ctrl + Enter`. Üç panel aynı anda yanıt vermeye başlar.

Anahtarı olmayan bir panel varsa uygulama gönderimden önce uyarır; o paneli **Aktif** kutusundan kapatabilirsiniz.

---

## 7. Kendi exe'ni üretme (yayınlama)

Projenin ana klasöründe:

```powershell
.\publish.ps1
```

Bu betik önce testleri çalıştırır, sonra **.NET kurulumu gerektirmeyen tek bir exe** üretir:

```
artifacts\LLMKiyas-1.0.0-win-x64\LLMKiyas.exe
artifacts\LLMKiyas-1.0.0-win-x64.zip
```

ARM64 veya 32-bit için: `.\publish.ps1 -Runtime win-arm64` / `.\publish.ps1 -Runtime win-x86`

> PowerShell "betik çalıştırma devre dışı" hatası verirse, yalnızca o oturum için izin verin:
> `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass` ve tekrar deneyin.

---

## 8. Sorun giderme

### Uygulama içi hata mesajları

| Mesaj | Sebep | Çözüm |
|---|---|---|
| `... için API anahtarı girilmemiş` | Anahtar kaydedilmemiş | Ayarlar → API Anahtarları → yapıştır → Kaydet |
| `API anahtarı geçersiz (HTTP 401)` | Anahtar yanlış/iptal edilmiş | Yeni anahtar oluşturup tekrar girin; başta/sonda boşluk olmamalı |
| `Erişim reddedildi (HTTP 403)` | Bölge kısıtı veya yetkisiz anahtar | Sağlayıcının konsolunda hesap/bölge ayarlarını kontrol edin |
| `Bulunamadı (HTTP 404)` | Model adı hatalı ya da kaldırılmış | Paneldeki **⟳** ile güncel modelleri getirip seçin |
| `Hız veya kota sınırı aşıldı (HTTP 429)` | Ücretsiz katman limiti | 1 dakika bekleyin, daha küçük model seçin |
| `Sağlayıcı sunucusunda hata (HTTP 5xx)` | Servis geçici olarak sorunlu | Biraz sonra **Tekrar dene** |
| `Ollama bu bilgisayarda kurulu değil` | Ollama yok | Paneldeki **Ollama'yı kur** düğmesi |
| `Ollama kurulu ama çalışmıyor` | Ollama kapalı | Paneldeki **Başlat** düğmesi |
| `"x" modeli henüz indirilmemiş` | Model indirilmemiş | Paneldeki **Modeli indir** düğmesi |
| `Kurulum dosyasının dijital imzası doğrulanamadı` | İndirilen dosya bozuk veya değiştirilmiş | Tekrar deneyin; sürerse <https://ollama.com/download> adresinden elle kurun |
| `Zaman aşımı: N saniye içinde ...` | Model yavaş (özellikle yerel) | Ana ekrandaki **Zaman aşımı** değerini artırın (ör. 300) |
| `Model token sınırına yanıt yazamadan ulaştı` | Düşünen model tüm token'ları düşünmeye harcadı | **Maks. token**'ı artırın (ör. 8192) |
| `Model yanıt vermeyi reddetti (filtre: SAFETY)` | Güvenlik filtresi | Prompt'u yeniden ifade edin |
| `Kayıtlı API anahtarları çözülemedi` | Veri klasörü başka kullanıcıdan kopyalanmış / Windows yeniden kurulmuş | Anahtarları yeniden girin |

### Derleme / kurulum sorunları

| Belirti | Çözüm |
|---|---|
| `'dotnet' tanınan bir komut değil` | .NET SDK kurulu değil veya terminal yeniden açılmadı. Bölüm 3.1. |
| `NETSDK1045: Geçerli .NET SDK'sı .NET 10.0 hedeflemeyi desteklemiyor` | Eski SDK var; .NET 10 SDK kurun. |
| `NU1101` / paket bulunamadı | İnternet bağlantısını veya kurumsal proxy'yi kontrol edin; `dotnet nuget locals all --clear` ve tekrar deneyin. |
| Simgeler kare/boş görünüyor | Windows 10'da "Segoe MDL2 Assets" fontu gerekir (varsayılan olarak yüklüdür). Windows güncellemelerini yapın. |
| Antivirüs exe'yi engelliyor | İmzasız tek dosyalık exe'ler bazen yanlış alarm verir; kaynak koddan derleyebilir veya istisna ekleyebilirsiniz. |

### Günlük (log) dosyası

Beklenmeyen hatalar `%APPDATA%\LLMKiyas\errors.log` dosyasına yazılır. Uygulamanın sağ altındaki 📁 düğmesi bu klasörü açar.
Hata bildirirken bu dosyanın içeriğini ekleyin (anahtar içermez).

---

## 9. Uygulamayı kaldırma / sıfırlama

Uygulama kurulum yapmaz ve kayıt defterine yazmaz. Tüm verileri tek bir klasördedir:

```
%APPDATA%\LLMKiyas\
├─ settings.json     # ayarlar (tema, paneller, fiyatlar, sunucu adresleri)
├─ secrets.dat       # DPAPI ile şifreli API anahtarları
├─ history.db        # karşılaştırma geçmişi (SQLite)
├─ templates.json    # kendi prompt şablonlarınız
└─ errors.log        # hata günlüğü (varsa)
```

- **Sıfırlamak için:** uygulamayı kapatın ve bu klasörü silin. Bir sonraki açılışta varsayılan ayarlarla başlar.
- **Kaldırmak için:** yukarıdaki klasörü ve exe'nin bulunduğu klasörü silin.

> Geliştiriciler için: `LLMKIYAS_DATA_DIR` ortam değişkeni ayarlanırsa veriler o klasörde tutulur (testlerde gerçek verilerinize dokunmamak için kullanışlıdır).

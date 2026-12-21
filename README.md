<div align="center">

<img src="docs/images/logo.png" width="96" alt="LLM Kıyas logosu" />

# LLM Kıyas

**Bir prompt · üç model · yan yana karşılaştırma**

Aynı soruyu üç farklı yapay zekâ modeline (LLM) **aynı anda** gönderen, yanıtları **canlı olarak** yan yana gösteren
ve hız, token ve maliyet açısından karşılaştıran bir Windows masaüstü uygulaması.

C# · .NET 10 · WPF (MVVM) · Görsel Programlama dersi projesi

[![Derleme ve Test](https://github.com/egejpg/LLMKiyas/actions/workflows/build.yml/badge.svg)](https://github.com/egejpg/LLMKiyas/actions/workflows/build.yml)
[![Lisans: MIT](https://img.shields.io/badge/Lisans-MIT-blue.svg)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![Dil](https://img.shields.io/badge/dil-T%C3%BCrk%C3%A7e%20%7C%20English-E30A17)

🇹🇷 **Türkçe** · 🇬🇧 [English](README.en.md)

</div>

![Ana ekran (koyu tema)](docs/images/ana-ekran-koyu.png)

---

## İçindekiler

- [Özellikler](#özellikler)
- [Hızlı başlangıç](#hızlı-başlangıç)
  - [Yol 1: Hazır exe'yi indir (en kolayı)](#yol-1-hazır-exeyi-indir-en-kolayı)
  - [Yol 2: Kaynak koddan çalıştır](#yol-2-kaynak-koddan-çalıştır)
- [Ücretsiz modellere bağlanma (5 dakika)](#ücretsiz-modellere-bağlanma-5-dakika)
- [Desteklenen sağlayıcılar](#desteklenen-sağlayıcılar)
- [Kullanım özeti](#kullanım-özeti)
- [Ekran görüntüleri](#ekran-görüntüleri)
- [Proje yapısı](#proje-yapısı)
- [Testler](#testler)
- [Güvenlik ve gizlilik](#güvenlik-ve-gizlilik)
- [Sık karşılaşılan sorunlar](#sık-karşılaşılan-sorunlar)
- [Bilinen sınırlamalar](#bilinen-sınırlamalar)
- [Lisans](#lisans)

Ayrıntılı belgeler:
📘 [Kurulum Rehberi](docs/KURULUM.md) · 📗 [Kullanım Kılavuzu](docs/KULLANIM.md) · 📙 [Mimari ve Kod Yapısı](docs/MIMARI.md)

---

## Özellikler

| | Özellik | Açıklama |
|---|---|---|
| ⚡ | **Paralel ve canlı yanıt** | Prompt üç modele aynı anda gider; yanıtlar ChatGPT'deki gibi kelime kelime akarak (streaming) gelir. |
| 🔌 | **8 sağlayıcı, tek arayüz** | Google Gemini, Groq, Ollama (yerel), OpenRouter, OpenAI, DeepSeek, Anthropic Claude, LM Studio (yerel). |
| 📊 | **Performans ölçümleri** | İlk token süresi, toplam süre, girdi/çıktı token sayısı, üretim hızı (token/sn) ve tahmini maliyet. |
| 🏅 | **Otomatik rozetler** | "En hızlı", "İlk yanıt" ve "En ucuz" modeller her karşılaştırmadan sonra işaretlenir. |
| ✍️ | **Biçimli yanıtlar** | Yanıtlardaki Markdown gerçek biçimiyle gösterilir: **kalın**, *italik*, başlıklar, listeler, kod blokları, tablolar, alıntılar, bağlantılar. Akış sırasında da canlı biçimlenir; Ayarlar'dan kapatılabilir. |
| 🧠 | **Düşünme süreci** | Akıl yürüten (reasoning) modellerin düşünme metni ayrı bir bölümde gösterilir. |
| 🎛️ | **Parametreler** | Sistem promptu, sıcaklık (temperature), maksimum token ve zaman aşımı. |
| 🔐 | **Güvenli anahtar saklama** | API anahtarları Windows DPAPI ile şifrelenir; koda veya proje klasörüne asla yazılmaz. Tek tıkla "Test et". |
| 🗂️ | **Geçmiş** | Her karşılaştırma SQLite veritabanına kaydedilir; Türkçe karakter duyarlı arama, tekrar çalıştırma, silme. |
| 📤 | **Dışa aktarma** | Markdown, HTML (şık rapor sayfası) ve CSV (Excel uyumlu, Türkçe karakter sorunsuz). |
| 📝 | **Prompt şablonları** | 12 hazır test promptu (kod, mantık, çeviri, özet, JSON…) ve kendi şablonlarını kaydetme. |
| 🌐 | **Türkçe / English** | Arayüz iki dillidir; araç çubuğundaki **TR/EN** düğmesiyle yeniden başlatmadan anında değişir. İlk açılışta Windows dili algılanır. Hazır şablonlar, hata mesajları, raporlar ve sayı biçimleri de dile uyar. |
| 🌗 | **Koyu / açık tema** | Windows 11 Fluent görünümü; pencere daralınca paneller otomatik olarak alt alta dizilir. |
| 🦙 | **Tek tıkla yerel model** | Ollama kurulu değilse panelde **Ollama'yı kur**, kapalıysa **Başlat**, model yoksa **Modeli indir** düğmesi çıkar. Terminal gerekmez: kurulum (dijital imzası doğrulanan resmî kurulum dosyası, olmazsa winget), başlatma ve model indirme ilerleme çubuğuyla uygulamanın içinden yapılır. |
| 🛡️ | **Hata dayanıklılığı** | Bir model hata verse de diğerleri çalışır; hatalar seçili dilde ve çözüm önerili gösterilir. |

---

## Hızlı başlangıç

### Yol 1: Hazır exe'yi indir (en kolayı)

> .NET veya Visual Studio kurmanıza **gerek yoktur.**

1. [**Releases**](https://github.com/egejpg/LLMKiyas/releases/latest) sayfasından `LLMKiyas-x.y.z-win-x64.zip` dosyasını indirin.
2. Zip'i bir klasöre çıkarın (ör. `Belgeler\LLMKiyas`).
3. `LLMKiyas.exe`'ye çift tıklayın.
   - Windows *"Bilgisayarınız korundu"* (SmartScreen) uyarısı gösterirse: **Ek bilgi → Yine de çalıştır**.
     Bu uyarı, uygulama dijital olarak imzalanmadığı için çıkar; kaynak kodun tamamı bu depodadır.

### Yol 2: Kaynak koddan çalıştır

**Gereksinimler:** Windows 10 veya 11, [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) ve Git.

```powershell
# 1) .NET 10 SDK yüklü değilse (bir kez):
winget install Microsoft.DotNet.SDK.10

# 2) Projeyi indir
git clone https://github.com/egejpg/LLMKiyas.git
cd LLMKiyas

# 3) Çalıştır
dotnet run --project src/LLMKiyas
```

Visual Studio 2026 kullanıyorsanız `LLMKiyas.sln` dosyasını açıp **F5**'e basmanız yeterlidir.
Ayrıntılar ve diğer editörler için: [Kurulum Rehberi](docs/KURULUM.md).

Kendi tek dosyalık exe'nizi üretmek için: `.\publish.ps1` → `artifacts\` klasörüne bakın.

---

## Ücretsiz modellere bağlanma (5 dakika)

Uygulama ilk açıldığında paneller **Google Gemini** (`gemini-flash-latest`), **Groq** (`openai/gpt-oss-20b`) ve yine
**Groq** (`openai/gpt-oss-120b`) olarak ayarlıdır. Yani **iki ücretsiz anahtarla** hiçbir şey kurmadan üç modeli karşılaştırabilirsiniz:

| Sağlayıcı | Ne yapmalı? | Süre |
|---|---|---|
| **Google Gemini** | [aistudio.google.com/apikey](https://aistudio.google.com/apikey) → Google hesabıyla giriş → **Create API key** → anahtarı kopyala | 1 dk |
| **Groq** | [console.groq.com/keys](https://console.groq.com/keys) → kayıt ol → **Create API Key** → kopyala | 1 dk |

Ardından uygulamada **Ayarlar → API Anahtarları** sekmesine anahtarları yapıştırın, **Test et** ile doğrulayın ve **Kaydet**'e basın.
Bir prompt yazıp **Ctrl+Enter** — hepsi bu.

### İsteğe bağlı: internetsiz, anahtarsız yerel model (Ollama) — tek tık

Bir panelin sağlayıcısını **Ollama (yerel)** yapın. Uygulama durumu kendisi algılar ve panelde tek bir düğme gösterir:

| Durum | Düğme | Ne yapar? |
|---|---|---|
| Ollama kurulu değil | **Ollama'yı kur** | Resmî kurulum dosyasını (~2 GB) ollama.com'dan ilerleme çubuğuyla indirir, **dijital imzasının "Ollama Inc." tarafından atıldığını doğrular** ve sessizce kurar; bu olmazsa Windows Paket Yöneticisi (`winget`) ile dener. Ardından başlatır ve modeli indirir. Yönetici izni gerekmez. |
| Kurulu ama kapalı | **Başlat** | Ollama'yı arka planda başlatır (zaten kuruluysa uygulama bunu otomatik de yapar). |
| Model indirilmemiş | **Modeli indir** | Seçili modeli (ör. `llama3.2`, ~2 GB) ilerleme çubuğuyla indirir. |

Her adımdan önce ne indirileceği ve ne kadar yer kaplayacağı sorulur; **İptal** ile istediğiniz an durdurabilirsiniz.
Aynı işlem **Ayarlar → Sunucu Adresleri → Ollama'yı kur / model indir…** düğmesiyle de yapılabilir.

![Ollama modeli panelden indiriliyor](docs/images/ollama-setup.png)

> 💡 Sadece bir anahtarınız varsa da sorun yok: diğer panelleri farklı bir sağlayıcıya çevirebilir ya da "Aktif" kutusunu kaldırarak kapatabilirsiniz.
> Aynı sağlayıcının üç farklı modelini de karşılaştırabilirsiniz (ör. üç panel de Groq, farklı modeller).

---

## Desteklenen sağlayıcılar

| Sağlayıcı | Ücret | API türü | Örnek modeller | Anahtar |
|---|---|---|---|---|
| Google Gemini | Ücretsiz katman | Gemini API | `gemini-flash-latest`, `gemini-pro-latest` | [AI Studio](https://aistudio.google.com/apikey) |
| Groq | Ücretsiz katman | OpenAI uyumlu | `openai/gpt-oss-20b`, `openai/gpt-oss-120b` | [Groq Console](https://console.groq.com/keys) |
| Ollama | Ücretsiz (yerel) | Ollama API | `llama3.2`, `qwen3`, `gemma3`, `mistral` | Gerekmez |
| LM Studio | Ücretsiz (yerel) | OpenAI uyumlu | Yüklediğiniz herhangi bir model | Gerekmez |
| OpenRouter | `:free` modeller ücretsiz | OpenAI uyumlu | `openrouter/auto`, `...:free` | [OpenRouter](https://openrouter.ai/keys) |
| OpenAI | Ücretli | OpenAI | `gpt-5-mini`, `gpt-5` | [OpenAI](https://platform.openai.com/api-keys) |
| DeepSeek | Ücretli (düşük) | OpenAI uyumlu | `deepseek-chat`, `deepseek-reasoner` | [DeepSeek](https://platform.deepseek.com/api_keys) |
| Anthropic Claude | Ücretli | Messages API | `claude-haiku-5-5`, `claude-sonnet-5-5` | [Anthropic](https://console.anthropic.com/settings/keys) |

Model adları zamanla değişir. Bu yüzden her panelde bir **⟳ (modelleri getir)** düğmesi vardır: sağlayıcının o anki
model listesini API'den çeker. Model kutusuna istediğiniz model adını elle de yazabilirsiniz.

---

## Kullanım özeti

| Kısayol | İşlev |
|---|---|
| `Ctrl + Enter` | Prompt'u aktif panellere gönder |
| `Esc` | Çalışan istekleri durdur (o ana kadar gelen yanıt korunur) |
| `Ctrl + H` | Geçmiş penceresi |
| `Ctrl + ,` | Ayarlar |
| `Ctrl + +` / `Ctrl + -` | Yanıt yazı boyutunu büyüt / küçült |
| 🌐 **TR / EN** düğmesi | Arayüz dilini değiştir (Ayarlar → Genel → *Dil / Language* ile de seçilebilir) |

**Ölçümler ne anlama geliyor?**

- **İlk token:** İsteği gönderdikten sonra ilk kelimenin gelme süresi (algılanan hız).
- **Toplam:** Yanıtın tamamlanma süresi.
- **Token (girdi → çıktı):** Sağlayıcının bildirdiği token sayıları. Başında `≈` varsa sağlayıcı bildirmemiştir, metin uzunluğundan tahmin edilmiştir.
- **Hız:** Saniyede üretilen çıktı token'ı. Modelin ilk çıktısından (düşünen modellerde düşünmenin başladığı andan) itibaren ölçülür.
- **Maliyet:** Ayarlar → Fiyatlar tablosuna girdiğiniz fiyatlara göre hesaplanır. Yerel modeller her zaman "Ücretsiz"dir.

Tüm ayrıntılar: [Kullanım Kılavuzu](docs/KULLANIM.md)

---

## Ekran görüntüleri

**Biçimli (Markdown) yanıtlar** — başlık, liste, alıntı, tablo, kod bloğu ve bağlantılar:

![Markdown yanıtlar](docs/images/markdown.png)

| Açık tema | Dar pencerede alt alta düzen |
|---|---|
| ![Açık tema](docs/images/ana-ekran-acik.png) | ![Dar pencere](docs/images/dar-pencere.png) |

| Geçmiş | Ayarlar — API anahtarları |
|---|---|
| ![Geçmiş](docs/images/gecmis.png) | ![Ayarlar](docs/images/ayarlar-anahtarlar.png) |

| Anlaşılır hata mesajları | Ayarlar — Fiyatlar |
|---|---|
| ![Hata mesajı](docs/images/hata-mesaji.png) | ![Fiyatlar](docs/images/ayarlar-fiyatlar.png) |

| İngilizce arayüz | İngilizce geçmiş |
|---|---|
| ![English UI](docs/images/en-main-dark.png) | ![English history](docs/images/en-history.png) |

---

## Proje yapısı

```
LLMKiyas/
├─ LLMKiyas.sln
├─ publish.ps1                      # Tek dosyalık exe üretir (artifacts/)
├─ src/
│  ├─ LLMKiyas.Core/                # Arayüzden bağımsız iş mantığı (test edilebilir)
│  │  ├─ Providers/                 # ILlmProvider + Gemini, OpenAI-uyumlu, Anthropic, Ollama
│  │  ├─ Comparison/                # StreamRunner (akış + süre ölçümü), metrikler, kayıt modelleri
│  │  ├─ History/                   # SQLite geçmiş deposu
│  │  ├─ Export/                    # Markdown / HTML / CSV dışa aktarma
│  │  ├─ Templates/                 # Hazır (TR + EN) ve kullanıcı prompt şablonları
│  │  ├─ Formatting/                # Markdown ayrıştırma (Markdig) ve güvenli HTML
│  │  ├─ Localization/              # Loc sınıfı + tr.json / en.json çeviri tabloları
│  │  └─ Storage/                   # Ayarlar modeli, JSON dosya deposu, veri klasörü
│  └─ LLMKiyas/                     # WPF uygulaması (MVVM)
│     ├─ Views/                     # MainWindow, SettingsWindow, HistoryWindow, InputDialog
│     ├─ ViewModels/                # MainViewModel, PanelViewModel, SettingsViewModel, HistoryViewModel
│     ├─ Services/                  # DPAPI anahtar deposu, tema, diyaloglar, günlük
│     ├─ Helpers/                   # Dönüştürücüler (converter) ve davranışlar (behavior)
│     └─ Themes/                    # Koyu/açık renk paletleri ve stiller
├─ tests/LLMKiyas.Tests/            # xUnit testleri (sahte HTTP sunucusuyla, anahtarsız)
└─ docs/                            # Kurulum, kullanım, mimari belgeleri ve görseller
```

Katmanlar, akış (streaming) mantığı ve yeni bir sağlayıcının nasıl ekleneceği: [Mimari ve Kod Yapısı](docs/MIMARI.md)

---

## Testler

```powershell
dotnet test
```

73 birim testi, **hiçbir API anahtarı veya internet bağlantısı gerektirmeden** çalışır. Testler, sağlayıcıların gerçek
akış (SSE / NDJSON) biçimlerini taklit eden sahte bir HTTP işleyicisi kullanır ve şunları doğrular:

- Dört API ailesinin akış ayrıştırması ve token kullanım bilgisinin okunması
- HTTP hatalarının anlaşılır mesajlara çevrilmesi (401, 404, 429…), Türkçe ve İngilizce
- Çeviri tablolarının eksiksizliği: iki dilde aynı anahtarlar ve yer tutucular, kodda/XAML'de kullanılan her anahtarın tabloda olması
- `temperature` desteklemeyen modeller için otomatik yeniden deneme
- Zaman aşımı, kullanıcı iptali (kısmi yanıtın korunması) ve boş yanıt durumları
- SQLite geçmişi (Türkçe büyük/küçük harf duyarsız arama dahil)
- Markdown biçimlendirme: HTML'e çevirme, ham HTML/`javascript:` bağlantılarının etkisizleştirilmesi, yarım kalmış akış metni
- Markdown/HTML/CSV dışa aktarma, iki dilde de (CSV'de tırnak kaçışı, Excel formül enjeksiyonu koruması, UTF-8 BOM)
- Bozuk ayar dosyasından kurtulma ve ayar değerlerinin sınırlandırılması

GitHub Actions her push'ta projeyi derler, testleri çalıştırır ve tek dosyalık exe'yi yapı çıktısı (artifact) olarak üretir.

---

## Güvenlik ve gizlilik

- **API anahtarları** `%APPDATA%\LLMKiyas\secrets.dat` dosyasında, Windows **DPAPI** (CurrentUser) ile şifrelenmiş olarak durur.
  Dosya başka bir Windows kullanıcısına veya bilgisayara kopyalansa bile çözülemez.
- Anahtarlar **hiçbir zaman** proje klasörüne, ayar dosyasına, geçmişe veya dışa aktarılan raporlara yazılmaz.
  Bu depoyu paylaşmanız anahtarlarınızı sızdırmaz.
- Promptlarınız yalnızca seçtiğiniz sağlayıcılara gönderilir. Ollama / LM Studio kullanırsanız hiçbir veri bilgisayarınızdan çıkmaz.
- Geçmiş yerel bir SQLite dosyasında (`history.db`) tutulur; Ayarlar → Genel'den klasörü açabilir veya Geçmiş penceresinden silebilirsiniz.
- CSV dışa aktarımında `=`, `+`, `-`, `@` ile başlayan hücreler Excel formülü olarak çalışmasın diye etkisizleştirilir.

---

## Sık karşılaşılan sorunlar

| Belirti | Çözüm |
|---|---|
| `API anahtarı geçersiz (HTTP 401)` | Anahtarı yeniden kopyalayın (başında/sonunda boşluk olmasın), Ayarlar'da **Test et**'e basın. |
| `Hız veya kota sınırı aşıldı (HTTP 429)` | Ücretsiz katman limitine ulaştınız; bir dakika bekleyin veya başka model seçin. |
| `Bulunamadı (HTTP 404)` | Model adı yanlış veya kaldırılmış. Paneldeki **⟳** ile güncel listeyi getirin. |
| `Ollama bu bilgisayarda kurulu değil` / `kurulu ama çalışmıyor` | Paneldeki **Ollama'yı kur** / **Başlat** düğmesine basın. |
| `"x" modeli henüz indirilmemiş` | Paneldeki **Modeli indir** düğmesine basın. |
| Ollama kurulumu başarısız | İnternet bağlantısını ve yaklaşık 8 GB boş alan olduğunu kontrol edin; olmazsa [ollama.com/download](https://ollama.com/download) adresinden elle kurun. |
| `Model token sınırına yanıt yazamadan ulaştı` | Düşünen modeller token harcar; **Maks. token** değerini artırın (ör. 8192). |
| Kaynak koddan derlerken `NETSDK1045` | .NET 10 SDK kurulu değil: `winget install Microsoft.DotNet.SDK.10` |
| Windows yeniden kurulduktan sonra anahtarlar kayboldu | DPAPI anahtarları Windows hesabına bağlıdır; anahtarları yeniden girin. |

Daha fazlası: [Kurulum Rehberi → Sorun giderme](docs/KURULUM.md#8-sorun-giderme)

---

## Bilinen sınırlamalar

- Yanıtlardaki matematik formülleri (LaTeX, ör. `$x^2$`) biçimlendirilmez, metin olarak görünür. Kod bloklarında sözdizimi renklendirmesi yoktur.
- Maliyet yalnızca **tahmindir** ve Ayarlar → Fiyatlar'a girdiğiniz değerlere dayanır (fiyatlar sık değiştiği için uygulama hazır fiyat içermez).
- Sağlayıcı token sayısı bildirmezse (ör. bazı yerel sunucular) sayılar `≈` ile işaretlenmiş yaklaşık değerlerdir (4 karakter ≈ 1 token).
- Uygulama tek turluk (tek mesajlık) karşılaştırma yapar; sohbet geçmişi tutmaz.
- Yalnızca Windows'ta çalışır (WPF).

---

## Lisans

[MIT](LICENSE) — dilediğiniz gibi kullanabilir, değiştirebilir ve dağıtabilirsiniz.

# 📙 Mimari ve Kod Yapısı

Bu belge, projeyi geliştirmek veya incelemek isteyenler (ve ders değerlendirmesi) için uygulamanın nasıl tasarlandığını anlatır.

- [Genel bakış](#genel-bakış)
- [Katmanlar](#katmanlar)
- [Bir karşılaştırmanın yaşam döngüsü](#bir-karşılaştırmanın-yaşam-döngüsü)
- [Sağlayıcı soyutlaması](#sağlayıcı-soyutlaması)
- [Akış (streaming) ve arayüz güncellemesi](#akış-streaming-ve-arayüz-güncellemesi)
- [Veri saklama](#veri-saklama)
- [MVVM ve WPF ayrıntıları](#mvvm-ve-wpf-ayrıntıları)
- [Çoklu dil (yerelleştirme)](#çoklu-dil-yerelleştirme)
- [Hata yönetimi](#hata-yönetimi)
- [Test stratejisi](#test-stratejisi)
- [Yeni bir sağlayıcı eklemek](#yeni-bir-sağlayıcı-eklemek)
- [Kullanılan teknolojiler](#kullanılan-teknolojiler)

---

## Genel bakış

```mermaid
flowchart LR
    subgraph WPF["LLMKiyas (WPF, net10.0-windows)"]
        V[Views<br/>XAML pencereler] -- "Binding / Command" --> VM[ViewModels]
        VM --> S[Services<br/>SecretStore · Theme · Dialogs]
    end
    subgraph Core["LLMKiyas.Core (net10.0, arayüzden bağımsız)"]
        P[Providers<br/>ILlmProvider]
        R[Comparison<br/>StreamRunner · Metrics]
        H[History<br/>SQLite]
        E[Export<br/>MD · HTML · CSV]
        T[Templates]
        ST[Storage<br/>AppSettings · JSON]
    end
    VM --> R --> P
    VM --> H
    VM --> E
    VM --> T
    S --> ST
    P -- HTTPS / HTTP --> API[(Gemini · Groq · OpenAI<br/>Claude · Ollama · ...)]
    Tests[LLMKiyas.Tests<br/>xUnit] --> Core
```

Çözüm üç projeden oluşur:

| Proje | Hedef | Sorumluluk |
|---|---|---|
| `src/LLMKiyas.Core` | `net10.0` | Tüm iş mantığı: API istemcileri, akış ölçümü, geçmiş, dışa aktarma, şablonlar, ayar modeli. **WPF'e bağımlı değildir**, bu yüzden birim testleriyle doğrudan test edilebilir. |
| `src/LLMKiyas` | `net10.0-windows` | WPF arayüzü (MVVM), Windows'a özgü servisler (DPAPI, tema, dosya diyalogları). |
| `tests/LLMKiyas.Tests` | `net10.0` | Core için xUnit testleri. |

---

## Katmanlar

### Core

| Klasör | Önemli tipler | Açıklama |
|---|---|---|
| `Providers/` | `ILlmProvider`, `LlmProviderBase`, `OpenAiCompatibleProvider`, `GeminiProvider`, `AnthropicProvider`, `OllamaProvider`, `ProviderCatalog`, `ProviderFactory` | Her API ailesi için bir istemci; ortak HTTP, SSE okuma ve hata çevirisi temel sınıfta. |
| `Comparison/` | `StreamRunner`, `RunOutcome`, `ResponseMetrics`, `ModelPrice`, `ComparisonRecord`, `ResultRecord` | Tek bir model çalıştırmasını ölçer, hataları/iptali/zaman aşımını sonuca çevirir. |
| `History/` | `HistoryRepository`, `ComparisonSummary` | SQLite ile kaydetme, arama, silme. |
| `Export/` | `ComparisonExporter`, `ExportFormat` | Markdown, HTML, CSV üretimi ve dile göre sayı/süre biçimlendirme. |
| `Templates/` | `TemplateStore`, `PromptTemplate` | Türkçe ve İngilizce hazır şablonlar + `templates.json`. |
| `Localization/` | `Loc`, `AppLanguage`, `tr.json`, `en.json` | Çeviri tabloları (gömülü kaynak), etkin dil ve kültür. |
| `Local/` | `OllamaSetup`, `OllamaStatus`, `AuthenticodeVerifier` | Ollama'nın durumunu (kurulu mu, çalışıyor mu, model var mı) algılar; resmî kurulum dosyasını ilerlemeyle indirip imzasını `WinVerifyTrust` ile doğruladıktan sonra kurar (olmazsa `winget`; o ilerleme vermediği için yedektir), takılan indirmeyi 60 sn sonra keser, `ollama serve` ile başlatır, `/api/pull` NDJSON akışından katman bazında toplanan ilerlemeyle model indirir. |
| `Formatting/` | `MarkdownSupport` | Markdig ardışık düzeni, güvenli ayrıştırma (ham HTML kapalı, yalnızca http/https/mailto bağlantıları, resimler yüklenmez) ve HTML üretimi. |
| `Storage/` | `AppSettings`, `JsonFileStore`, `AppPaths` | Ayar modeli, güvenli JSON okuma/yazma, veri klasörü. |

### WPF uygulaması

| Klasör | İçerik |
|---|---|
| `Views/` | `MainWindow`, `SettingsWindow`, `HistoryWindow`, `InputDialog` (XAML + ince code-behind) |
| `Controls/` | `MarkdownView`: Markdig sözdizim ağacını WPF `FlowDocument`'e (Paragraph, List, Table, Hyperlink…) çeviren salt okunur `RichTextBox`. Akış sırasında en fazla 120 ms'de bir yeniden çizer; renkler tema kaynaklarına bağlıdır. |
| `ViewModels/` | `MainViewModel` (karşılaştırma yönetimi), `PanelViewModel` (tek panel, akış tamponu), `SettingsViewModel`, `HistoryViewModel` |
| `Services/` | `AppServices` (servis kabı), `SecretStore` (DPAPI), `ThemeService`, `Dialogs`, `Logger`, `OllamaSetupFlow` (paneller ve Ayarlar için ortak Ollama kurulum akışı: onay, tek seferde tek işlem, otomatik başlatma) |
| `Helpers/` | Değer dönüştürücüler, `AutoScrollBehavior`, `PasswordBoxHelper`, `LocalizationSource` + `{h:Tr}` işaretleme uzantısı |
| `Themes/` | `Dark.xaml`, `Light.xaml` (renk paletleri), `Styles.xaml` (kart, düğme, metin stilleri) |

---

## Bir karşılaştırmanın yaşam döngüsü

```mermaid
sequenceDiagram
    actor K as Kullanıcı
    participant M as MainViewModel
    participant P as PanelViewModel (×3)
    participant R as StreamRunner
    participant L as ILlmProvider
    participant H as HistoryRepository

    K->>M: Ctrl+Enter (SendCommand)
    M->>M: Anahtar kontrolü, ChatRequest oluştur
    par Her aktif panel için paralel
        M->>P: RunAsync(request, timeout, ct)
        P->>R: Task.Run(StreamRunner.RunAsync)
        R->>L: StreamAsync(request)
        loop Her parça
            L-->>R: StreamChunk (metin / düşünme / kullanım)
            R-->>P: onText → tampona ekle
        end
        Note over P: DispatcherTimer 60 ms'de bir<br/>tamponu arayüze aktarır
        R-->>P: RunOutcome (metin, ölçümler, hata)
    end
    M->>M: Task.WhenAll → ComparisonRecord, rozetler
    M->>H: Save(record)
```

1. `MainViewModel.SendAsync` aktif panelleri seçer, eksik API anahtarı varsa kullanıcıyı uyarır.
2. Her panel için `PanelViewModel.RunAsync` **aynı anda** başlatılır; `Task.WhenAll` ile hepsi beklenir.
3. `StreamRunner` bir `Stopwatch` başlatır, ilk görünür metinde **ilk token süresini** kaydeder, akış bitince toplam süreyi ölçer.
4. Kullanım (token) bilgisi akış içinde gelir; gelmezse metin uzunluğundan tahmin edilir (`≈`).
5. Sonuçlar `ComparisonRecord` olarak birleştirilir, rozetler hesaplanır ve geçmişe kaydedilir.

---

## Sağlayıcı soyutlaması

```csharp
public interface ILlmProvider
{
    ProviderInfo Info { get; }
    IAsyncEnumerable<StreamChunk> StreamAsync(ChatRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct = default);
}
```

Sekiz sağlayıcı yalnızca **dört istemci sınıfıyla** desteklenir; çünkü OpenAI, Groq, OpenRouter, DeepSeek ve LM Studio aynı
*Chat Completions* biçimini kullanır. Farklılıklar `ProviderInfo` içindeki verilerle ifade edilir:

| `ProviderInfo` alanı | Örnek kullanım |
|---|---|
| `Kind` | Hangi istemci sınıfının kullanılacağı |
| `DefaultBaseUrl` | Kullanıcı Ayarlar'dan değiştirebilir |
| `MaxTokensField` | OpenAI/Groq `max_completion_tokens`, diğerleri `max_tokens` ister |
| `RequestStreamUsage` | Akış sonunda token kullanımı istensin mi (`stream_options.include_usage`) |
| `RequiresApiKey`, `IsLocal` | Anahtar kontrolü, "Ücretsiz" maliyet, bağlantı hatası ipuçları |

| İstemci | Uç nokta | Akış biçimi | Token bilgisi |
|---|---|---|---|
| `OpenAiCompatibleProvider` | `POST {base}/chat/completions` | SSE, `data: {...}`, `[DONE]` | `usage` veya Groq'un `x_groq.usage` alanı |
| `GeminiProvider` | `POST {base}/models/{model}:streamGenerateContent?alt=sse` | SSE | `usageMetadata` (düşünme token'ları dahil) |
| `AnthropicProvider` | `POST {base}/messages` | SSE, olay tipleri (`message_start`, `content_block_delta`, `message_delta`) | `message_start` + `message_delta` |
| `OllamaProvider` | `POST {base}/api/chat` | Satır satır JSON (NDJSON) | `prompt_eval_count`, `eval_count` |

Ortak davranışlar `LlmProviderBase` içindedir:

- `SendAsync` — `HttpCompletionOption.ResponseHeadersRead` ile isteği gönderir (gövde beklenmeden akış başlar), bağlantı hatalarını ve HTTP hata kodlarını seçili dilde anlaşılır bir `LlmException`'a çevirir.
- `ReadSseDataAsync` / `ReadLinesAsync` — akışı satır satır, iptal edilebilir şekilde okur.
- `SendWithTemperatureFallbackAsync` — bazı akıl yürüten modeller `temperature` parametresini reddeder; hata mesajı bunu söylüyorsa istek sıcaklıksız **bir kez** tekrarlanır.
- `ExtractErrorMessage` — farklı API'lerin hata JSON'larından (`error.message`, Ollama'nın `error` dizesi, Gemini'nin dizi biçimi) mesajı çıkarır.

Tek bir paylaşılan `HttpClient` (`ProviderFactory.SharedHttpClient`) kullanılır; zaman aşımı istemci düzeyinde değil, her istek için `CancellationToken` ile yönetilir.

---

## Akış (streaming) ve arayüz güncellemesi

Her token geldiğinde arayüzü güncellemek (saniyede yüzlerce kez) WPF'i yavaşlatır. Bu yüzden:

1. `StreamRunner` **arka plan iş parçacığında** (`Task.Run`) çalışır.
2. Gelen metin, kilitli (`Lock`) bir `StringBuilder` tamponuna eklenir.
3. UI iş parçacığındaki `DispatcherTimer` **60 ms'de bir** tamponu boşaltıp `ResponseText` özelliğine ekler.
4. `AutoScrollBehavior` metin kutusunu, kullanıcı yukarı kaydırmadıysa en alta kaydırır.

Böylece üç model aynı anda hızla yazarken bile arayüz akıcı kalır.

**İptal:** `CancellationTokenSource` hem kullanıcının *Durdur* düğmesine hem de zaman aşımına bağlıdır
(`CreateLinkedTokenSource` + `CancelAfter`). `StreamRunner` hangisinin tetiklendiğine bakarak sonucu *Durduruldu* veya
*Zaman aşımı* hatası olarak ayırır; o ana kadar gelen metin korunur.

---

## Veri saklama

Tüm veriler `%APPDATA%\LLMKiyas\` altındadır (`LLMKIYAS_DATA_DIR` ortam değişkeniyle değiştirilebilir).

| Dosya | Biçim | Yazan | Notlar |
|---|---|---|---|
| `settings.json` | JSON | `JsonFileStore` | Atomik yazma (önce `.tmp`, sonra taşıma). Bozuksa `.bozuk` yedeği alınır, varsayılanlarla devam edilir. Değerler `Normalize()` ile sınırlandırılır. |
| `secrets.dat` | DPAPI ile şifreli JSON | `SecretStore` | `DataProtectionScope.CurrentUser` + uygulamaya özgü ek entropi. |
| `history.db` | SQLite | `HistoryRepository` | `Comparisons` (1) — (N) `Results`, `ON DELETE CASCADE`. Arama için Türkçe kültürle küçük harfe çevirip `ı`→`i` eşleyen özel `tr_lower()` SQL fonksiyonu kayıtlıdır (hem `istanbul`→`İstanbul` hem `italy`→`ITALY` eşleşir). |
| `templates.json` | JSON | `TemplateStore` | Yalnızca kullanıcı şablonları; hazır şablonlar koddadır. |
| `errors.log` | Metin | `Logger` | Beklenmeyen hatalar (anahtar içermez). |

```mermaid
erDiagram
    Comparisons ||--o{ Results : "içerir"
    Comparisons {
        INTEGER Id PK
        TEXT CreatedAt
        TEXT Prompt
        TEXT SystemPrompt
        REAL Temperature
        INTEGER MaxTokens
    }
    Results {
        INTEGER Id PK
        INTEGER ComparisonId FK
        INTEGER Slot
        TEXT ProviderId
        TEXT Model
        INTEGER Status
        TEXT Response
        TEXT Error
        INTEGER TtftMs
        INTEGER TotalMs
        INTEGER InputTokens
        INTEGER OutputTokens
        REAL TokensPerSecond
        TEXT CostUsd
    }
```

`CostUsd` hassasiyet kaybı olmasın diye `decimal` olarak, metin biçiminde saklanır.

---

## MVVM ve WPF ayrıntıları

- **CommunityToolkit.Mvvm** kaynak üreteçleri kullanılır: `[ObservableProperty]` (C# 14 *partial property* sözdizimi) ve `[RelayCommand]`
  (asenkron komutlar dahil). Böylece `INotifyPropertyChanged` ve `ICommand` için tekrar eden kod yazılmaz.
- Code-behind yalnızca görünümle ilgili işleri yapar: klavye kısayolları, pencere boyutu, açılır menüyü konumlandırma.
- **Tema:** .NET 9 ile gelen WPF **Fluent** teması (`Application.ThemeMode`) standart kontrolleri Windows 11 görünümüne getirir.
  Uygulamaya özgü renkler (kart, panel vurgu renkleri, hata/başarı) `Dark.xaml` / `Light.xaml` paletlerinde `DynamicResource` olarak tanımlıdır;
  `ThemeService` ikisini birlikte değiştirir. Yükleme sırası önemlidir: önce Fluent + palet, sonra Fluent stillerine dayanan `Styles.xaml`.
- **Duyarlı düzen:** `ItemsControl` + `UniformGrid` (`Columns` bağlı). Pencere genişliği 1100 pikselin altına inince `PanelColumns = 1` olur,
  `DataTrigger` ile `ScrollViewer` kaydırma açılır ve paneller sabit yüksekliğe geçer.
- **Kültür:** Seçili dile göre `tr-TR` veya `en-US` kültürü ve her pencerenin `Language` özelliği ayarlanır; sayılar `0,7` / `0.7` biçiminde gösterilir.
- Simgeler `Segoe Fluent Icons` (Windows 11) / `Segoe MDL2 Assets` (Windows 10) fontlarından gelir; ek görsel dosya gerekmez.

---

## Çoklu dil (yerelleştirme)

Arayüz Türkçe ve İngilizcedir; dil **yeniden başlatmadan** değişir.

```
tr.json / en.json  ──(gömülü kaynak)──►  Loc  (Core, statik)
                                          │  Language, Culture, T(key), LanguageChanged
          ┌───────────────────────────────┼──────────────────────────────┐
          ▼                               ▼                              ▼
  XAML: {h:Tr Main.Send}        ViewModel: Loc.T("Run.Timeout", s)   Export / hata mesajları
  └► LocalizationSource["Main.Send"]   └► LanguageChanged → metinleri yenile
```

- **Çeviri tabloları:** `src/LLMKiyas.Core/Localization/tr.json` ve `en.json` — düz `"Anahtar": "Metin"` sözlükleri, derlemeye gömülür.
  Yer tutucular `string.Format` biçimindedir (`"{0} sn"`). Bir anahtar seçili dilde yoksa Türkçesi, o da yoksa anahtarın kendisi gösterilir.
- **`Loc` (Core):** Etkin dil, kültür (`tr-TR` / `en-US`) ve `T(key, args)`. Dil değişince `LanguageChanged` olayını yayınlar.
  Core katmanı WPF'e bağımlı olmadığı için hata mesajları, raporlar ve biçimlendirme de aynı tabloyu kullanır.
- **XAML:** `{h:Tr Anahtar}` işaretleme uzantısı, `LocalizationSource` tekil nesnesinin dizinleyicisine (`[Anahtar]`) bir `Binding` döndürür.
  Dil değişince kaynak `PropertyChanged("Item[]")` yayınlar ve **tüm** bağlı metinler kendiliğinden güncellenir.
- **ViewModel'ler:** Kod içinde üretilen metinler (durum satırı, panel uyarıları) `LanguageChanged`'de yeniden hesaplanır.
  `PanelViewModel` uyarıyı metin olarak değil **anahtar + argüman** olarak saklar; böylece dil değişince yeniden çevrilebilir.
- **Kayıtlı veriler çevrilmez:** Geçmişteki promptlar ve model yanıtları olduğu gibi kalır; yalnızca etiketler değişir.

**Yeni bir dil eklemek** (ör. Almanca):

1. `en.json`'u `de.json` olarak kopyalayıp çevirin (anahtarlara ve `{0}` yer tutucularına dokunmayın).
2. `AppLanguage` enum'ına `German` ekleyin; `Loc` içindeki `Code`, `Culture` ve `DetectSystemLanguage` eşleştirmelerine ekleyin.
3. `TemplateStore`'a (isteğe bağlı) Almanca hazır şablon listesi ekleyin.
4. `dotnet test` — `LocalizationTests` her iki tablonun aynı anahtarlara ve yer tutuculara sahip olduğunu, kodda/XAML'de
   kullanılan her anahtarın tabloda bulunduğunu denetler.

---

## Hata yönetimi

| Katman | Yaklaşım |
|---|---|
| Sağlayıcı | Tüm ağ/HTTP hataları `LlmException`'a çevrilir; mesaj seçili dilde bir ipucu + sağlayıcının kendi mesajını içerir. |
| `StreamRunner` | Hiçbir istisnayı dışarı sızdırmaz; her şeyi `RunOutcome.Status` + `Error` olarak döndürür. Boş yanıtlar için sebebe göre açıklama üretir (güvenlik filtresi, token sınırı). |
| ViewModel | Bir panelin hatası diğerlerini etkilemez. Dosya/veritabanı hataları kullanıcıya mesajla bildirilir ve günlüğe yazılır. |
| Uygulama | `DispatcherUnhandledException`, `TaskScheduler.UnobservedTaskException` ve `AppDomain.UnhandledException` yakalanır, `errors.log`'a yazılır; uygulama mümkünse çalışmaya devam eder. |

---

## Test stratejisi

Gerçek API'leri testlerde çağırmak anahtar, internet ve para gerektirir; sonuçlar da her seferinde değişir. Bunun yerine:

- `FakeHandler` (`HttpMessageHandler`) sağlayıcıların belgelenmiş akış biçimlerini birebir taklit eden yanıtlar döndürür ve gönderilen istekleri kaydeder.
  Böylece hem **yanıt ayrıştırma** hem de **istek gövdesi/başlıkları** (doğru URL, `Authorization`, `x-goog-api-key`, `anthropic-version`, `max_completion_tokens`…) doğrulanır.
- `ScriptedProvider` (sahte `ILlmProvider`) gecikmeli parçalar üreterek `StreamRunner`'ın zaman aşımı, iptal ve ölçüm mantığını test eder.
- `HistoryRepository` testleri geçici klasörde gerçek bir SQLite dosyası kullanır.
- `OllamaSetupTests` sahte dosya sistemi (`OllamaEnvironment`) ve sahte HTTP ile her durumu, model indirme ilerlemesini/hatalarını ve
  imza doğrulamasını (imzalı, imzasız ve bir baytı değiştirilmiş dosya) dener; testler gerçekten hiçbir şey kurmaz.
- `LocalizationTests` çeviri tablolarını, İngilizce biçimlendirme/dışa aktarmayı ve kaynak koddaki tüm çeviri anahtarlarını denetler.
  Dil uygulama genelinde statik olduğu için test paralelliği kapalıdır (`DisableTestParallelization`).

```powershell
dotnet test                      # tüm testler
dotnet test --filter Provider    # yalnızca sağlayıcı testleri
```

---

## Yeni bir sağlayıcı eklemek

**OpenAI uyumlu bir servisse** (çoğu servis öyledir: Mistral, Together, Fireworks, xAI, yerel vLLM…) kod yazmanız gerekmez,
`src/LLMKiyas.Core/Providers/ProviderInfo.cs` dosyasındaki `ProviderCatalog` sınıfına bir tanım eklemeniz yeterlidir:

```csharp
public static readonly ProviderInfo Mistral = new()
{
    Id = "mistral",
    Name = "Mistral AI",
    Kind = ProviderKind.OpenAiCompatible,
    DefaultBaseUrl = "https://api.mistral.ai/v1",
    SuggestedModels = ["mistral-small-latest"],
    ApiKeyUrl = "https://console.mistral.ai/api-keys",
};

public static IReadOnlyList<ProviderInfo> All { get; } =
    [Gemini, Groq, Ollama, OpenRouter, OpenAI, DeepSeek, Anthropic, LmStudio, Mistral];
```

Ardından `tr.json` ve `en.json`'a sağlayıcının açıklamasını ekleyin (`"Provider.mistral": "Avrupa merkezli model sağlayıcısı."`).
Sağlayıcı otomatik olarak panel listesine, Ayarlar'daki anahtar ve adres sekmelerine eklenir.

**Farklı bir API biçimiyse:**

1. `ProviderKind`'a yeni bir değer ekleyin.
2. `LlmProviderBase`'den türeyen bir sınıf yazın; `StreamAsync` içinde `SendAsync` + `ReadSseDataAsync`/`ReadLinesAsync` kullanın,
   her parçayı `StreamChunk.FromText`, `FromReasoning` veya `Usage`/`FinishReason` içeren bir `StreamChunk` olarak döndürün.
3. `ListModelsAsync`'i uygulayın (anahtar testi de bunu kullanır).
4. `ProviderFactory.Create` içindeki `switch`'e ekleyin.
5. `tests/LLMKiyas.Tests/ProviderTests.cs` içine sağlayıcının örnek akışıyla bir test yazın.

---

## Kullanılan teknolojiler

| Teknoloji | Neden? |
|---|---|
| **.NET 10 (LTS)** | Uzun süreli destek; `IAsyncEnumerable`, `System.Text.Json`, `Lock` gibi modern API'ler. |
| **WPF + Fluent teması** | Görsel programlama dersi için olgun, XAML tabanlı, veri bağlama (data binding) güçlü bir masaüstü çatısı. |
| **CommunityToolkit.Mvvm** | Microsoft'un resmi MVVM araç seti; kaynak üreteçleriyle az kod. |
| **Microsoft.Data.Sqlite** | Sunucusuz, tek dosyalık veritabanı; ek kurulum gerektirmez. |
| **Markdig** | Hızlı ve CommonMark uyumlu Markdown ayrıştırıcı; tablolar, görev listeleri ve üstü çizili metin eklentileriyle. |
| **System.Security.Cryptography.ProtectedData** | Windows DPAPI ile anahtar şifreleme. |
| **xUnit** | Birim testleri. |
| **GitHub Actions** | Her push'ta derleme, test ve exe üretimi. |

Sağlayıcı SDK'ları (OpenAI, Google, Anthropic NuGet paketleri) bilinçli olarak **kullanılmadı**: tek bir `HttpClient` ve ortak bir soyutlama ile
sekiz sağlayıcıyı desteklemek hem bağımlılıkları azaltır hem de akış protokollerinin nasıl çalıştığını görünür kılar.

using System.Runtime.CompilerServices;
using LLMKiyas.Core.Comparison;
using LLMKiyas.Core.Export;
using LLMKiyas.Core.History;
using LLMKiyas.Core.Providers;
using LLMKiyas.Core.Storage;
using LLMKiyas.Core.Templates;

namespace LLMKiyas.Tests;

public class CoreServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "llmkiyas-test-" + Guid.NewGuid().ToString("N"));

    public CoreServiceTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* geçici klasör */ }
    }

    /// <summary>İstenen parçaları istenen gecikmeyle döndüren sahte sağlayıcı.</summary>
    private sealed class ScriptedProvider(IEnumerable<StreamChunk> chunks, int delayMs = 0, Exception? throwAtEnd = null) : ILlmProvider
    {
        public ProviderInfo Info => ProviderCatalog.Groq;

        public async IAsyncEnumerable<StreamChunk> StreamAsync(ChatRequest request, [EnumeratorCancellation] CancellationToken ct = default)
        {
            foreach (var c in chunks)
            {
                if (delayMs > 0) await Task.Delay(delayMs, ct);
                yield return c;
            }
            if (throwAtEnd is not null) throw throwAtEnd;
        }

        public Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
    }

    private static readonly ChatRequest Req = new() { Model = "m", Prompt = "soru" };

    [Fact]
    public async Task Runner_CollectsTextUsageAndMetrics()
    {
        var provider = new ScriptedProvider(
        [
            StreamChunk.FromReasoning("hmm"),
            StreamChunk.FromText("Mer"),
            StreamChunk.FromText("haba"),
            new StreamChunk { Usage = new TokenUsage(10, 400), FinishReason = "stop" },
        ], delayMs: 20);

        var streamed = "";
        var outcome = await StreamRunner.RunAsync(provider, Req, TimeSpan.FromSeconds(10), new ModelPrice(1m, 2m),
            t => streamed += t, null, CancellationToken.None);

        Assert.Equal(RunStatus.Completed, outcome.Status);
        Assert.Equal("Merhaba", outcome.Text);
        Assert.Equal("Merhaba", streamed);
        Assert.Equal("hmm", outcome.Reasoning);
        Assert.NotNull(outcome.Metrics.TimeToFirstTokenMs);
        Assert.True(outcome.Metrics.TotalMs >= outcome.Metrics.TimeToFirstTokenMs);
        Assert.Equal(10, outcome.Metrics.InputTokens);
        Assert.Equal(400, outcome.Metrics.OutputTokens);
        Assert.False(outcome.Metrics.TokensEstimated);
        Assert.True(outcome.Metrics.TokensPerSecond > 0);
        Assert.Equal(10 * 1m / 1_000_000m + 400 * 2m / 1_000_000m, outcome.Metrics.CostUsd);
    }

    /// <summary>
    /// Düşünen modeller (ör. Groq gpt-oss) çıktı token'larının çoğunu düşünmeye harcar; görünür yanıt en sonda,
    /// birkaç milisaniyede gelir. Hız, görünür yanıtın başladığı andan ölçülürse 854 token / 0,07 sn ≈ 12.000 tok/sn
    /// gibi anlamsız bir değer çıkıyordu. Hız düşünmenin başladığı andan ölçülmeli.
    /// </summary>
    [Fact]
    public void Metrics_SpeedIncludesReasoningTime()
    {
        // Gerçek Groq ölçümü: düşünme 300 ms'de başladı, görünür yanıt 1420 ms'de, akış 1490 ms'de bitti.
        var m = ResponseMetrics.Calculate(1420, 1490, 111, 854, "p", null, "yanıt", null, firstOutputMs: 300);
        Assert.Equal(1420, m.TimeToFirstTokenMs);
        Assert.InRange(m.TokensPerSecond!.Value, 700, 730); // 854 / 1,19 sn

        // Tüm çıktı aynı anda geldiyse (ölçüm aralığı çok kısa) toplam süre baz alınır.
        var burst = ResponseMetrics.Calculate(780, 780, 134, 246, "p", null, "yanıt", null, firstOutputMs: 760);
        Assert.InRange(burst.TokensPerSecond!.Value, 315, 316); // 246 / 0,78 sn

        // Düşünmeyen model: davranış eskisiyle aynı (ilk token sonrası süre).
        var plain = ResponseMetrics.Calculate(500, 2500, 10, 100, "p", null, "yanıt", null);
        Assert.Equal(50, plain.TokensPerSecond!.Value, 3);
    }

    [Fact]
    public async Task Runner_MeasuresSpeedFromFirstReasoningChunk()
    {
        // Uzun düşünme (~400 ms), ardından ~80 ms'de gelen kısa yanıt. Eski hesap 500 / 0,08 sn ≈ 6000 tok/sn verirdi.
        var chunks = new List<StreamChunk>();
        for (var i = 0; i < 10; i++) chunks.Add(StreamChunk.FromReasoning("düşün "));
        chunks.Add(StreamChunk.FromText("Cevap"));
        chunks.Add(StreamChunk.FromText(" tamam"));
        chunks.Add(new StreamChunk { Usage = new TokenUsage(10, 500), FinishReason = "stop" });

        var outcome = await StreamRunner.RunAsync(new ScriptedProvider(chunks, delayMs: 40), Req, TimeSpan.FromSeconds(10), null,
            null, null, CancellationToken.None);

        Assert.Equal(RunStatus.Completed, outcome.Status);
        // Düşünme ~400 ms sürdü; hız 500 token / ~0,4+ sn ≈ en fazla birkaç bin olmalı, on binler değil.
        Assert.InRange(outcome.Metrics.TokensPerSecond!.Value, 100, 1500);
    }

    [Fact]
    public async Task Runner_EstimatesTokensWhenProviderDoesNotReport()
    {
        var outcome = await StreamRunner.RunAsync(new ScriptedProvider([StreamChunk.FromText(new string('a', 40))]),
            Req, TimeSpan.FromSeconds(5), null, null, null, CancellationToken.None);
        Assert.True(outcome.Metrics.TokensEstimated);
        Assert.Equal(10, outcome.Metrics.OutputTokens);
        Assert.Null(outcome.Metrics.CostUsd);
    }

    [Fact]
    public async Task Runner_Timeout_IsReportedAsError()
    {
        var provider = new ScriptedProvider([StreamChunk.FromText("a"), StreamChunk.FromText("b")], delayMs: 2000);
        var outcome = await StreamRunner.RunAsync(provider, Req, TimeSpan.FromMilliseconds(150), null, null, null, CancellationToken.None);
        Assert.Equal(RunStatus.Error, outcome.Status);
        Assert.Contains("Zaman aşımı", outcome.Error);
    }

    [Fact]
    public async Task Runner_UserCancel_KeepsPartialText()
    {
        using var cts = new CancellationTokenSource();
        var provider = new ScriptedProvider([StreamChunk.FromText("kısmi"), StreamChunk.FromText(" metin")], delayMs: 100);
        var outcome = await StreamRunner.RunAsync(provider, Req, TimeSpan.FromSeconds(10), null,
            _ => cts.Cancel(), null, cts.Token);
        Assert.Equal(RunStatus.Cancelled, outcome.Status);
        Assert.Equal("kısmi", outcome.Text);
    }

    [Fact]
    public async Task Runner_ProviderError_IsCaught()
    {
        var provider = new ScriptedProvider([StreamChunk.FromText("x")], throwAtEnd: new LlmException("Kota doldu", 429));
        var outcome = await StreamRunner.RunAsync(provider, Req, TimeSpan.FromSeconds(5), null, null, null, CancellationToken.None);
        Assert.Equal(RunStatus.Error, outcome.Status);
        Assert.Equal("Kota doldu", outcome.Error);
        Assert.Equal("x", outcome.Text);
    }

    [Fact]
    public async Task Runner_ErrorBeforeAnyOutput_HasNoTokenOrCostEstimate()
    {
        var provider = new ScriptedProvider([], throwAtEnd: new LlmException("Bulunamadı", 404));
        var outcome = await StreamRunner.RunAsync(provider, Req, TimeSpan.FromSeconds(5), ModelPrice.Free, null, null, CancellationToken.None);
        Assert.Equal(RunStatus.Error, outcome.Status);
        Assert.Null(outcome.Metrics.InputTokens);
        Assert.Null(outcome.Metrics.OutputTokens);
        Assert.Null(outcome.Metrics.CostUsd);
    }

    [Fact]
    public async Task Runner_EmptyAnswerWithLengthFinish_ExplainsMaxTokens()
    {
        var provider = new ScriptedProvider([StreamChunk.FromReasoning("uzun düşünce"), new StreamChunk { FinishReason = "MAX_TOKENS" }]);
        var outcome = await StreamRunner.RunAsync(provider, Req, TimeSpan.FromSeconds(5), null, null, null, CancellationToken.None);
        Assert.Equal(RunStatus.Error, outcome.Status);
        Assert.Contains("Maksimum token", outcome.Error);
    }

    private static ComparisonRecord SampleRecord(string prompt = "İstanbul'un nüfusu nedir?") => new()
    {
        CreatedAt = new DateTime(2026, 12, 17, 14, 30, 0),
        Prompt = prompt,
        SystemPrompt = "Kısa yaz",
        Temperature = 0.7,
        MaxTokens = 1024,
        Results =
        [
            new() { Slot = 1, ProviderId = "gemini", ProviderName = "Google Gemini", Model = "gemini-flash-latest", Status = RunStatus.Completed,
                    Response = "Yaklaşık 15,7 milyon; \"resmî\" veri.", TtftMs = 420, TotalMs = 1800, InputTokens = 12, OutputTokens = 30, TokensPerSecond = 21.4, CostUsd = 0.00012m },
            new() { Slot = 2, ProviderId = "groq", ProviderName = "Groq", Model = "openai/gpt-oss-20b", Status = RunStatus.Error,
                    Error = "Hız veya kota sınırı aşıldı", TotalMs = 300 },
            new() { Slot = 3, ProviderId = "ollama", ProviderName = "Ollama (yerel)", Model = "llama3.2", Status = RunStatus.Completed,
                    Response = "=SUM(A1) yaklaşık 16 milyon", TtftMs = 900, TotalMs = 5200, InputTokens = 20, OutputTokens = 50, TokensEstimated = true, CostUsd = 0m },
        ],
    };

    [Fact]
    public void History_SaveGetSearchDelete()
    {
        var repo = new HistoryRepository(Path.Combine(_dir, "h.db"));
        var id = repo.Save(SampleRecord());
        repo.Save(SampleRecord("Ankara hakkında bilgi ver"));

        Assert.Equal(2, repo.Count());
        var loaded = repo.Get(id)!;
        Assert.Equal("İstanbul'un nüfusu nedir?", loaded.Prompt);
        Assert.Equal("Kısa yaz", loaded.SystemPrompt);
        Assert.Equal(3, loaded.Results.Count);
        Assert.Equal(RunStatus.Error, loaded.Results[1].Status);
        Assert.Equal(0.00012m, loaded.Results[0].CostUsd);
        Assert.True(loaded.Results[2].TokensEstimated);
        Assert.Null(loaded.Results[1].TtftMs);

        // Türkçe büyük/küçük harf duyarsız arama: "istanbul" → "İstanbul"
        Assert.Single(repo.Search("istanbul"));
        Assert.Single(repo.Search("ANKARA"));
        Assert.Equal(2, repo.Search("llama3.2").Count);   // model adında arama
        Assert.Equal(2, repo.Search("RESMÎ").Count);       // yanıt metninde arama
        Assert.Equal(2, repo.Search(null).Count);
        Assert.Equal("gemini-flash-latest · openai/gpt-oss-20b · llama3.2", repo.Search(null)[0].Models);

        repo.Delete(id);
        Assert.Null(repo.Get(id));
        Assert.Equal(1, repo.Count());
        repo.Clear();
        Assert.Equal(0, repo.Count());
    }

    [Fact]
    public void Export_AllFormats()
    {
        var records = new[] { SampleRecord() };

        var md = ComparisonExporter.ToMarkdown(records);
        Assert.Contains("# LLM Kıyas Raporu", md);
        Assert.Contains("| 2 | Groq | `openai/gpt-oss-20b` | Hata |", md);
        Assert.Contains("⚠️ Hız veya kota sınırı aşıldı", md);

        var html = ComparisonExporter.ToHtml(records);
        Assert.Contains("<!DOCTYPE html>", html);
        Assert.Contains("&quot;res", html); // HTML kodlaması
        Assert.DoesNotContain("<script", html);

        var csv = ComparisonExporter.ToCsv(records);
        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, lines.Length); // başlık + 3 sonuç
        Assert.StartsWith("Tarih;Prompt;", lines[0]);
        Assert.Contains("\"Yaklaşık 15,7 milyon; \"\"resmî\"\" veri.\"", csv); // tırnak kaçışı
        Assert.Contains("'=SUM(A1)", csv); // formül enjeksiyonu engellendi

        var path = Path.Combine(_dir, "rapor.csv");
        ComparisonExporter.ExportToFile(records, ExportFormat.Csv, path);
        var bytes = File.ReadAllBytes(path);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]); // Excel için UTF-8 BOM
    }

    [Fact]
    public void Formatting_IsTurkish()
    {
        Assert.Equal("850 ms", ComparisonExporter.FormatMs(850));
        Assert.Equal("1,50 sn", ComparisonExporter.FormatMs(1500));
        Assert.Equal("Ücretsiz", ComparisonExporter.FormatCost(0m));
        Assert.Equal("≈1.234", ComparisonExporter.FormatTokens(1234, true));
    }

    [Fact]
    public void Templates_SaveAndLoadUserTemplates()
    {
        var store = new TemplateStore(Path.Combine(_dir, "templates.json"));
        Assert.Equal(TemplateStore.BuiltIn.Count, store.LoadAll().Count);

        store.SaveUserTemplates([new PromptTemplate { Name = "Benim", Prompt = "Özel prompt ğüşıöç" }]);
        var all = store.LoadAll();
        Assert.Equal(TemplateStore.BuiltIn.Count + 1, all.Count);
        Assert.Equal("Özel prompt ğüşıöç", all[^1].Prompt);
        Assert.False(all[^1].IsBuiltIn);
    }

    [Fact]
    public void Settings_CorruptFileFallsBackToDefaults()
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ bozuk json ");
        Assert.Null(JsonFileStore.Load<AppSettings>(path));
        Assert.True(File.Exists(path + ".bozuk"));
    }

    [Fact]
    public void Settings_RoundTripAndNormalize()
    {
        var path = Path.Combine(_dir, "settings.json");
        var s = new AppSettings { Temperature = 5, MaxTokens = 1, Theme = AppTheme.Light, Panels = [new() { ProviderId = "yok" }] };
        s.Prices.Add(new PriceEntry { ProviderId = "groq", Model = "openai/gpt-oss-20b", InputPerMillion = 0.1m, OutputPerMillion = 0.5m });
        JsonFileStore.Save(path, s);

        var loaded = JsonFileStore.Load<AppSettings>(path)!.Normalize();
        Assert.Equal(2, loaded.Temperature);
        Assert.Equal(16, loaded.MaxTokens);
        Assert.Equal(AppTheme.Light, loaded.Theme);
        Assert.Equal(3, loaded.Panels.Count);
        Assert.Equal("gemini", loaded.Panels[0].ProviderId); // bilinmeyen sağlayıcı varsayılana döner
        Assert.Equal(new ModelPrice(0.1m, 0.5m), loaded.GetPrice(ProviderCatalog.Groq, " openai/gpt-oss-20b "));
        Assert.Equal(ModelPrice.Free, loaded.GetPrice(ProviderCatalog.Ollama, "herhangi"));
        Assert.Null(loaded.GetPrice(ProviderCatalog.OpenAI, "gpt-5"));
    }
}

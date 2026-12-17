using System.Net;
using System.Text.RegularExpressions;
using LLMKiyas.Core.Comparison;
using LLMKiyas.Core.Export;
using LLMKiyas.Core.History;
using LLMKiyas.Core.Localization;
using LLMKiyas.Core.Providers;
using LLMKiyas.Core.Templates;

// Dil seçimi statik (uygulama genelinde tek dil) olduğu için testler sırayla çalışır.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace LLMKiyas.Tests;

public sealed partial class LocalizationTests : IDisposable
{
    public LocalizationTests() => Loc.Language = AppLanguage.Turkish;

    public void Dispose() => Loc.Language = AppLanguage.Turkish;

    [GeneratedRegex(@"\{(\d+)(:[^}]*)?\}")]
    private static partial Regex Placeholder();

    [Fact]
    public void Tables_HaveSameKeys_NoEmptyValues_AndSamePlaceholders()
    {
        var tr = Loc.GetTable(AppLanguage.Turkish);
        var en = Loc.GetTable(AppLanguage.English);

        Assert.Empty(tr.Keys.Except(en.Keys));
        Assert.Empty(en.Keys.Except(tr.Keys));

        foreach (var (key, trValue) in tr)
        {
            var enValue = en[key];
            Assert.False(string.IsNullOrWhiteSpace(trValue), $"Boş Türkçe çeviri: {key}");
            Assert.False(string.IsNullOrWhiteSpace(enValue), $"Boş İngilizce çeviri: {key}");

            var trArgs = Placeholder().Matches(trValue).Select(m => m.Groups[1].Value).Distinct().Order();
            var enArgs = Placeholder().Matches(enValue).Select(m => m.Groups[1].Value).Distinct().Order();
            Assert.True(trArgs.SequenceEqual(enArgs), $"Yer tutucular farklı: {key}");
        }
    }

    /// <summary>Kodda ve XAML'de kullanılan her çeviri anahtarı tabloda olmalı (yazım hatalarını yakalar).</summary>
    [Fact]
    public void EveryKeyUsedInSource_Exists()
    {
        var root = FindRepoRoot();
        var table = Loc.GetTable(AppLanguage.Turkish);
        var used = new HashSet<string>();
        var patterns = new[]
        {
            new Regex("""Loc\.T\("([A-Za-z0-9_.]+)"[,)]"""),
            new Regex("""\{h:Tr ([A-Za-z0-9_.]+)\}"""),
            new Regex("""(?:SetNotice|Loc\.Get\([^,]+,)\s*\(?"([A-Za-z0-9_.]+)"[,)]"""),
            new Regex("""Loc\.T\([^"()]*\? "([A-Za-z0-9_.]+)" : "([A-Za-z0-9_.]+)"\)"""),
        };

        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".cs") || f.EndsWith(".xaml"))
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
        {
            var text = File.ReadAllText(file);
            foreach (var regex in patterns)
                foreach (Match m in regex.Matches(text))
                    for (var g = 1; g < m.Groups.Count; g++)
                        if (m.Groups[g].Success) used.Add(m.Groups[g].Value);
        }

        // Dinamik oluşturulan anahtarlar
        foreach (var p in ProviderCatalog.All) used.Add("Provider." + p.Id);
        foreach (var code in new[] { 400, 401, 403, 404, 408, 413, 429 }) used.Add($"Error.Http{code}");
        foreach (var k in new[] { "Csv.Date", "Csv.Response", "Csv.Yes", "Csv.No", "Language.Name" }) used.Add(k);

        Assert.True(used.Count > 150, $"Beklenenden az anahtar bulundu ({used.Count}); desenler kırılmış olabilir.");
        var missing = used.Where(k => !table.ContainsKey(k)).Order().ToList();
        Assert.True(missing.Count == 0, "Tabloda olmayan anahtarlar: " + string.Join(", ", missing));
    }

    [Fact]
    public void English_Formatting()
    {
        Loc.Language = AppLanguage.English;
        Assert.Equal("850 ms", ComparisonExporter.FormatMs(850));
        Assert.Equal("1.50 s", ComparisonExporter.FormatMs(1500));
        Assert.Equal("Free", ComparisonExporter.FormatCost(0m));
        Assert.Equal("< $0.0001", ComparisonExporter.FormatCost(0.00001m));
        Assert.Equal("$0.0012", ComparisonExporter.FormatCost(0.0012m));
        Assert.Equal("≈1,234", ComparisonExporter.FormatTokens(1234, true));
        Assert.Equal("21.4 tok/s", ComparisonExporter.FormatTps(21.4));
        Assert.Equal("Ollama (local)", ProviderCatalog.Ollama.DisplayName);
        Assert.Equal("Groq", ProviderCatalog.Groq.DisplayName);
    }

    [Fact]
    public void LanguageSwitch_RaisesEvent_AndChangesCulture()
    {
        var raised = 0;
        EventHandler handler = (_, _) => raised++;
        Loc.LanguageChanged += handler;
        try
        {
            Loc.Language = AppLanguage.English;
            Loc.Language = AppLanguage.English; // aynı dil: olay tekrar tetiklenmez
            Assert.Equal(1, raised);
            Assert.Equal("en-US", Loc.Culture.Name);
            Assert.Equal("Send", Loc.T("Main.Send"));

            Loc.Language = AppLanguage.Turkish;
            Assert.Equal(2, raised);
            Assert.Equal("Gönder", Loc.T("Main.Send"));
            Assert.Equal("tr-TR", Loc.Culture.Name);
        }
        finally
        {
            Loc.LanguageChanged -= handler;
        }
    }

    [Fact]
    public void MissingKey_FallsBackToKey()
    {
        Assert.Equal("Yok.Boyle.Bir.Anahtar", Loc.T("Yok.Boyle.Bir.Anahtar"));
    }

    [Fact]
    public void English_Export()
    {
        Loc.Language = AppLanguage.English;
        var record = new ComparisonRecord
        {
            CreatedAt = new DateTime(2026, 12, 17, 18, 50, 0),
            Prompt = "How many legs?",
            Temperature = 0.7,
            MaxTokens = 4096,
            Results =
            [
                new ResultRecord { Slot = 1, ProviderId = "groq", ProviderName = "Groq", Model = "m", Status = RunStatus.Completed,
                    Response = "74, roughly", TtftMs = 200, TotalMs = 1500, InputTokens = 10, OutputTokens = 20, TokensPerSecond = 12.5, CostUsd = 0.5m },
                new ResultRecord { Slot = 2, ProviderId = "gemini", ProviderName = "Google Gemini", Model = "g", Status = RunStatus.Error,
                    Error = "Invalid API key", TotalMs = 100 },
            ],
        };

        var md = ComparisonExporter.ToMarkdown([record]);
        Assert.Contains("# LLM Kıyas Report", md);
        Assert.Contains("## Comparison — 2026-12-17 18:50", md);
        Assert.Contains("**Temperature:** 0.7", md);
        Assert.Contains("| 1 | Groq | `m` | Completed | 200 ms | 1.50 s |", md);

        var html = ComparisonExporter.ToHtml([record]);
        Assert.Contains("<html lang=\"en\">", html);
        Assert.Contains("<th>Provider</th>", html);

        var csv = ComparisonExporter.ToCsv([record]);
        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("Date,Prompt,System Prompt,Temperature,", lines[0]);
        Assert.Contains("\"74, roughly\"", csv);      // virgül içeren hücre tırnaklanır
        Assert.Contains(",0.7,", lines[1]);            // ondalık nokta
        Assert.Contains(",No,", lines[1]);             // "Token tahmini" sütunu İngilizce
        Assert.Contains("Error", lines[2]);
    }

    [Fact]
    public async Task English_ProviderErrors()
    {
        Loc.Language = AppLanguage.English;
        var (http, _) = FakeHandler.Create(_ =>
            FakeHandler.Text("""{"error":{"message":"bad key"}}""", HttpStatusCode.Unauthorized, "application/json"));
        var provider = ProviderFactory.Create(ProviderCatalog.Groq, null, "key", http);
        var ex = await Assert.ThrowsAsync<LlmException>(() => provider.ListModelsAsync());
        Assert.StartsWith("Invalid API key (HTTP 401): bad key", ex.Message);

        var noKey = ProviderFactory.Create(ProviderCatalog.OpenAI, null, null, http);
        var ex2 = await Assert.ThrowsAsync<LlmException>(() => noKey.ListModelsAsync());
        Assert.Contains("No API key has been entered for OpenAI", ex2.Message);
    }

    [Fact]
    public void Templates_ExistInBothLanguages()
    {
        var tr = TemplateStore.BuiltInFor(AppLanguage.Turkish);
        var en = TemplateStore.BuiltInFor(AppLanguage.English);
        Assert.Equal(tr.Count, en.Count);
        Assert.Contains(en, t => t.Name == "Chickens and cows" && t.Prompt.Contains("74 legs"));
        Assert.All(en, t => Assert.True(t.IsBuiltIn));

        Loc.Language = AppLanguage.English;
        Assert.Same(en, TemplateStore.BuiltIn);
        Assert.Equal("My Templates · Mine", new PromptTemplate { Name = "Mine", Prompt = "x" }.DisplayName);
    }

    [Fact]
    public void HistorySearch_MatchesTurkishAndEnglishCasing()
    {
        Assert.Equal(HistoryRepository.Fold("ITALY"), HistoryRepository.Fold("italy"));
        Assert.Equal(HistoryRepository.Fold("İSTANBUL"), HistoryRepository.Fold("istanbul"));
        Assert.Equal(HistoryRepository.Fold("Kısa"), HistoryRepository.Fold("KISA"));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "LLMKiyas.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("LLMKiyas.sln bulunamadı");
    }
}

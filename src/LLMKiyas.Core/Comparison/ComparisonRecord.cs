using LLMKiyas.Core.Localization;
namespace LLMKiyas.Core.Comparison;

/// <summary>Bir prompt'un üç modele gönderildiği tek bir karşılaştırma.</summary>
public sealed class ComparisonRecord
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string Prompt { get; set; } = "";
    public string? SystemPrompt { get; set; }
    public double Temperature { get; set; }
    public int MaxTokens { get; set; }
    public List<ResultRecord> Results { get; set; } = [];

    public string ModelsSummary => string.Join(" · ", Results.Select(r => r.Model));

    public string TemperatureText => Temperature.ToString("0.0#", Loc.Culture);

    /// <summary>Etkin dilin tarih biçiminde oluşturulma zamanı.</summary>
    public string CreatedAtText => CreatedAt.ToString(Loc.T("Format.DateTime"), Loc.Culture);

    /// <summary>Geçmiş ekranındaki başlık ve parametre satırları.</summary>
    public string HeaderText => Loc.T("History.Comparison", CreatedAtText);
    public string ParametersText => Loc.T("History.Parameters", TemperatureText, MaxTokens);
}

/// <summary>Karşılaştırmadaki tek bir modelin sonucu.</summary>
public sealed class ResultRecord
{
    /// <summary>Panel sırası (1, 2, 3).</summary>
    public int Slot { get; set; }
    public string ProviderId { get; set; } = "";
    public string ProviderName { get; set; } = "";
    public string Model { get; set; } = "";
    public RunStatus Status { get; set; }
    public string Response { get; set; } = "";
    public string? Error { get; set; }
    public long? TtftMs { get; set; }
    public long TotalMs { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    public bool TokensEstimated { get; set; }
    public double? TokensPerSecond { get; set; }
    public decimal? CostUsd { get; set; }

    public static ResultRecord From(int slot, string providerId, string providerName, string model, RunOutcome outcome) => new()
    {
        Slot = slot,
        ProviderId = providerId,
        ProviderName = providerName,
        Model = model,
        Status = outcome.Status,
        Response = outcome.Text,
        Error = outcome.Error,
        TtftMs = outcome.Metrics.TimeToFirstTokenMs,
        TotalMs = outcome.Metrics.TotalMs,
        InputTokens = outcome.Metrics.InputTokens,
        OutputTokens = outcome.Metrics.OutputTokens,
        TokensEstimated = outcome.Metrics.TokensEstimated,
        TokensPerSecond = outcome.Metrics.TokensPerSecond,
        CostUsd = outcome.Metrics.CostUsd,
    };

    public string StatusText => Status switch
    {
        RunStatus.Completed => Loc.T("State.Completed"),
        RunStatus.Cancelled => Loc.T("State.Cancelled"),
        _ => Loc.T("State.Error"),
    };
}

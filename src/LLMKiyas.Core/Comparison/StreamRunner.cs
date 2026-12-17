using System.Diagnostics;
using System.Text;
using LLMKiyas.Core.Providers;

namespace LLMKiyas.Core.Comparison;

public enum RunStatus
{
    Completed,
    Error,
    Cancelled,
}

/// <summary>Tek bir model çalıştırmasının sonucu.</summary>
public sealed record RunOutcome
{
    public required RunStatus Status { get; init; }
    public string Text { get; init; } = "";
    public string Reasoning { get; init; } = "";
    public string? Error { get; init; }
    public string? FinishReason { get; init; }
    public required ResponseMetrics Metrics { get; init; }

    /// <summary>Yanıt, token sınırına ulaşıldığı için kesildi mi?</summary>
    public bool WasTruncated => FinishReason is not null &&
        (FinishReason.Equals("length", StringComparison.OrdinalIgnoreCase) ||
         FinishReason.Equals("max_tokens", StringComparison.OrdinalIgnoreCase) ||
         FinishReason.Equals("MAX_TOKENS", StringComparison.OrdinalIgnoreCase));
}

/// <summary>Bir sağlayıcıdan akışı okur, süreleri ölçer, hataları yakalar.</summary>
public static class StreamRunner
{
    public static async Task<RunOutcome> RunAsync(
        ILlmProvider provider,
        ChatRequest request,
        TimeSpan timeout,
        ModelPrice? price,
        Action<string>? onText,
        Action<string>? onReasoning,
        CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeout > TimeSpan.Zero) timeoutCts.CancelAfter(timeout);

        var text = new StringBuilder();
        var reasoning = new StringBuilder();
        TokenUsage? usage = null;
        string? finishReason = null;
        long? ttft = null;
        var sw = Stopwatch.StartNew();

        RunStatus status;
        string? error = null;
        try
        {
            await foreach (var chunk in provider.StreamAsync(request, timeoutCts.Token).ConfigureAwait(false))
            {
                if (!string.IsNullOrEmpty(chunk.Reasoning))
                {
                    reasoning.Append(chunk.Reasoning);
                    onReasoning?.Invoke(chunk.Reasoning);
                }
                if (!string.IsNullOrEmpty(chunk.Text))
                {
                    ttft ??= sw.ElapsedMilliseconds;
                    text.Append(chunk.Text);
                    onText?.Invoke(chunk.Text);
                }
                if (chunk.Usage is not null) usage = usage is null ? chunk.Usage : usage.Merge(chunk.Usage);
                if (chunk.FinishReason is not null) finishReason = chunk.FinishReason;
            }
            status = RunStatus.Completed;
            if (text.Length == 0)
            {
                error = finishReason switch
                {
                    "SAFETY" or "PROHIBITED_CONTENT" or "content_filter" or "refusal" =>
                        $"Model yanıt vermeyi reddetti (filtre: {finishReason}).",
                    _ when IsLengthFinish(finishReason) =>
                        "Model token sınırına yanıt yazamadan ulaştı (düşünme için harcamış olabilir). Maksimum token değerini artırın.",
                    _ => "Model boş yanıt döndürdü.",
                };
                status = RunStatus.Error;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            status = RunStatus.Cancelled;
            error = "Kullanıcı tarafından durduruldu.";
        }
        catch (OperationCanceledException)
        {
            status = RunStatus.Error;
            error = $"Zaman aşımı: {timeout.TotalSeconds:0} saniye içinde yanıt tamamlanmadı.";
        }
        catch (LlmException ex)
        {
            status = RunStatus.Error;
            error = ex.Message;
        }
        catch (Exception ex)
        {
            status = RunStatus.Error;
            error = $"Beklenmeyen hata: {ex.Message}";
        }
        sw.Stop();

        var output = text.ToString();
        return new RunOutcome
        {
            Status = status,
            Text = output,
            Reasoning = reasoning.ToString(),
            Error = error,
            FinishReason = finishReason,
            Metrics = ResponseMetrics.Calculate(ttft, sw.ElapsedMilliseconds, usage?.InputTokens, usage?.OutputTokens,
                request.Prompt, request.SystemPrompt, output, price),
        };
    }

    private static bool IsLengthFinish(string? reason) =>
        reason is not null && (reason.Equals("length", StringComparison.OrdinalIgnoreCase) ||
                               reason.Equals("max_tokens", StringComparison.OrdinalIgnoreCase));
}

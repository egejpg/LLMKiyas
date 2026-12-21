using LLMKiyas.Core.Local;
using LLMKiyas.Core.Localization;
using LLMKiyas.Core.Providers;

namespace LLMKiyas.Services;

/// <summary>Panelde/ayarlarda gösterilecek tek tık eylemi.</summary>
public enum LocalAction
{
    None,
    /// <summary>Ollama'yı kur, başlat ve modeli indir.</summary>
    Install,
    /// <summary>Kurulu Ollama'yı başlat.</summary>
    Start,
    /// <summary>Eksik modeli indir.</summary>
    PullModel,
}

/// <summary>
/// "Ollama'yı kur / başlat / modeli indir" akışı: onay pencereleri, adımlar ve aynı anda tek işlem kuralı.
/// Hem model panelleri hem Ayarlar penceresi bunu kullanır.
/// </summary>
public static class OllamaSetupFlow
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>Bir kurulum/başlatma/indirme bittiğinde tetiklenir; Ollama kullanan tüm paneller durumlarını yeniler.</summary>
    public static event EventHandler? Changed;

    public static OllamaSetup Create(AppServices services) =>
        new(ProviderFactory.SharedHttpClient, services.Settings.GetBaseUrl(ProviderCatalog.Ollama));

    public static LocalAction ActionFor(OllamaStatus status) => status switch
    {
        OllamaStatus.NotInstalled => LocalAction.Install,
        OllamaStatus.NotRunning => LocalAction.Start,
        OllamaStatus.ModelMissing => LocalAction.PullModel,
        _ => LocalAction.None,
    };

    /// <summary>Başka bir Ollama işlemi sürüyor mu?</summary>
    public static bool IsBusy => Gate.CurrentCount == 0;

    /// <summary>Kurulum veya indirme öncesi kullanıcıdan onay alır (boyut, bellek, kaynak bilgisiyle).</summary>
    public static bool Confirm(LocalAction action, string model)
    {
        var size = OllamaSetup.EstimatedSizeGb(model) is { } gb
            ? Loc.T("Ollama.Confirm.ModelSize", gb.ToString("0.#", Loc.Culture))
            : Loc.T("Ollama.Confirm.ModelSizeUnknown");
        return action switch
        {
            LocalAction.Install => Dialogs.Confirm(Loc.T("Ollama.Confirm.Install", model, size)),
            LocalAction.PullModel => Dialogs.Confirm(Loc.T("Ollama.Confirm.Pull", model, size)),
            _ => true,
        };
    }

    /// <summary>
    /// Eylemi uygular. Kurulumda: kur → başlat → model yoksa indir. Başarılıysa true;
    /// başka bir işlem sürüyorsa false (kullanıcıya bildirilir).
    /// </summary>
    public static async Task<bool> RunAsync(OllamaSetup setup, LocalAction action, string model,
        IProgress<OllamaProgress> progress, CancellationToken ct)
    {
        if (action == LocalAction.None) return true;
        if (!await Gate.WaitAsync(0, ct))
        {
            Dialogs.Info(Loc.T("Ollama.Busy"));
            return false;
        }

        try
        {
            if (action == LocalAction.Install)
                await setup.InstallAsync(progress, ct);

            if (action is LocalAction.Install or LocalAction.Start)
            {
                progress.Report(new OllamaProgress(Loc.T("Ollama.Step.Start")));
                if (!await setup.StartAsync(ct))
                    throw new LlmException(Loc.T("Ollama.StartFailed"));
            }

            if (!string.IsNullOrWhiteSpace(model) &&
                (action == LocalAction.PullModel || await setup.GetStatusAsync(model, ct) == OllamaStatus.ModelMissing))
            {
                progress.Report(new OllamaProgress(Loc.T("Ollama.Step.PullPrepare")));
                await setup.PullModelAsync(model, progress, ct);

                // Yeni indirilen bir modelin ilk yüklenişi uzun sürer (gerçek denemede RTX 5060'ta 60 sn'yi aştı ve ilk
                // karşılaştırma zaman aşımına düştü; sonraki yüklemeler ~4,5 sn). Bu yüzden modeli burada, karşılaştırmanın
                // zaman aşımından bağımsız olarak belleğe alıyoruz.
                progress.Report(new OllamaProgress(Loc.T("Ollama.Step.Load")));
                await setup.LoadModelAsync(model, TimeSpan.FromMinutes(5), ct);
            }
            return true;
        }
        finally
        {
            Gate.Release();
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Ollama kurulu ama kapalıysa sessizce başlatır (uygulama açılışında ve göndermeden önce).
    /// Kurulu değilse veya uzak sunucuysa hiçbir şey yapmaz.
    /// </summary>
    public static async Task<bool> EnsureStartedAsync(AppServices services, CancellationToken ct = default)
    {
        var setup = Create(services);
        if (await setup.IsRunningAsync(ct)) return true;
        if (!setup.IsLocalAddress || setup.FindExecutable() is null) return false;
        if (!await Gate.WaitAsync(0, ct)) return false;
        try
        {
            return await setup.StartAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Logger.Log("Ollama başlatılamadı", ex);
            return false;
        }
        finally
        {
            Gate.Release();
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }
}

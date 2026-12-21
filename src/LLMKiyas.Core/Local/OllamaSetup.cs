using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Runtime.Versioning;
using System.Text.Json;
using LLMKiyas.Core.Localization;
using LLMKiyas.Core.Providers;

namespace LLMKiyas.Core.Local;

/// <summary>Bir Ollama sunucusunun, seçilen model açısından durumu.</summary>
public enum OllamaStatus
{
    /// <summary>Bu bilgisayarda Ollama kurulu değil (ve sunucu yanıt vermiyor).</summary>
    NotInstalled,
    /// <summary>Kurulu ama çalışmıyor.</summary>
    NotRunning,
    /// <summary>Çalışıyor ama seçilen model indirilmemiş.</summary>
    ModelMissing,
    /// <summary>Çalışıyor ve model hazır.</summary>
    Ready,
    /// <summary>Uzak bir sunucu yanıt vermiyor; bu bilgisayardan kurulamaz/başlatılamaz.</summary>
    RemoteUnreachable,
}

/// <summary>Kurulum/indirme ilerlemesi. <see cref="Fraction"/> null ise süre bilinmiyor (belirsiz ilerleme).</summary>
public sealed record OllamaProgress(string Message, double? Fraction = null);

/// <summary>Ollama'nın aranacağı yerler; testlerde sahte değerler verilir.</summary>
public sealed record OllamaEnvironment(string LocalAppData, string ProgramFiles, string PathVariable, Func<string, bool> FileExists)
{
    public static OllamaEnvironment Current => new(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetEnvironmentVariable("PATH") ?? "",
        File.Exists);
}

/// <summary>
/// Ollama'yı tek tıkla hazır hâle getirir: bulur, başlatır, kurar ve model indirir.
/// Amaç, uygulamayı indiren herkesin terminal kullanmadan yerel model çalıştırabilmesi.
/// </summary>
/// <remarks>
/// Kurulum sırası: önce Windows Paket Yöneticisi (winget, paket bütünlüğünü kendisi doğrular), olmazsa
/// ollama.com'daki resmî kurulum dosyası indirilir, <b>dijital imzası Ollama adına geçerli değilse çalıştırılmaz</b>.
/// Ollama varsayılan olarak kullanıcı klasörüne kurulur, yönetici izni gerektirmez.
/// </remarks>
public sealed class OllamaSetup(HttpClient http, string baseUrl, OllamaEnvironment? environment = null)
{
    public const string WingetPackageId = "Ollama.Ollama";
    public const string InstallerUrl = "https://ollama.com/download/OllamaSetup.exe";
    public const string DownloadPageUrl = "https://ollama.com/download";
    /// <summary>Kurulum dosyasının imzasında bulunması gereken yayıncı adı.</summary>
    public const string ExpectedPublisher = "Ollama";

    private readonly OllamaEnvironment _env = environment ?? OllamaEnvironment.Current;
    public string BaseUrl { get; } = baseUrl.TrimEnd('/');

    /// <summary>Adres bu bilgisayarı mı gösteriyor? (Değilse kurma/başlatma önerilmez.)</summary>
    public bool IsLocalAddress =>
        Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) &&
        (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase));

    // ---------------- Bulma ve durum ----------------

    /// <summary>ollama.exe'nin yolunu döndürür; kurulu değilse null.</summary>
    public string? FindExecutable()
    {
        var candidates = new List<string>
        {
            Path.Combine(_env.LocalAppData, "Programs", "Ollama", "ollama.exe"), // varsayılan (kullanıcı başına) kurulum
            Path.Combine(_env.ProgramFiles, "Ollama", "ollama.exe"),
        };
        foreach (var dir in _env.PathVariable.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            candidates.Add(Path.Combine(dir.Trim('"'), "ollama.exe"));
        return candidates.FirstOrDefault(_env.FileExists);
    }

    /// <summary>Sunucu yanıt veriyor mu? (kısa zaman aşımıyla)</summary>
    public async Task<bool> IsRunningAsync(CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            using var response = await http.GetAsync($"{BaseUrl}/api/version", timeout.Token).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>İndirilmiş modellerin adları (ör. "llama3.2:latest").</summary>
    public async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct = default)
    {
        var json = await http.GetFromJsonAsync<JsonElement>($"{BaseUrl}/api/tags", ct).ConfigureAwait(false);
        var list = new List<string>();
        if (json.TryGetProperty("models", out var models) && models.ValueKind == JsonValueKind.Array)
            foreach (var m in models.EnumerateArray())
                if (m.TryGetProperty("name", out var name) && name.GetString() is { } s) list.Add(s);
        return list;
    }

    /// <summary>"llama3.2" ile "llama3.2:latest" aynı modeldir.</summary>
    public static bool ModelMatches(string installed, string requested)
    {
        static string Normalize(string name)
        {
            name = name.Trim();
            return name.Contains(':') ? name : name + ":latest";
        }
        return string.Equals(Normalize(installed), Normalize(requested), StringComparison.OrdinalIgnoreCase);
    }

    public async Task<OllamaStatus> GetStatusAsync(string model, CancellationToken ct = default)
    {
        if (!await IsRunningAsync(ct).ConfigureAwait(false))
        {
            if (!IsLocalAddress) return OllamaStatus.RemoteUnreachable;
            return FindExecutable() is null ? OllamaStatus.NotInstalled : OllamaStatus.NotRunning;
        }
        if (string.IsNullOrWhiteSpace(model)) return OllamaStatus.Ready;
        try
        {
            var models = await ListModelsAsync(ct).ConfigureAwait(false);
            return models.Any(m => ModelMatches(m, model)) ? OllamaStatus.Ready : OllamaStatus.ModelMissing;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            return OllamaStatus.Ready; // liste alınamadıysa engelleme; çalıştırınca gerçek hata görünür
        }
    }

    /// <summary>Önerilen modellerin yaklaşık indirme boyutu (GB); bilinmiyorsa null.</summary>
    public static double? EstimatedSizeGb(string model) => model.Trim().ToLowerInvariant() switch
    {
        "llama3.2" or "llama3.2:latest" or "llama3.2:3b" => 2.0,
        "llama3.2:1b" => 1.3,
        "qwen3" or "qwen3:latest" or "qwen3:8b" => 5.2,
        "qwen3:4b" => 2.5,
        "gemma3" or "gemma3:latest" or "gemma3:4b" => 3.3,
        "gemma3:1b" => 0.8,
        "mistral" or "mistral:latest" => 4.4,
        _ => null,
    };

    // ---------------- Başlatma ----------------

    /// <summary>
    /// Kurulu Ollama sunucusunu ("ollama serve") pencere açmadan arka planda başlatır ve yanıt verene kadar bekler.
    /// </summary>
    /// <remarks>
    /// Ollama'nın masaüstü uygulaması yerine doğrudan sunucu başlatılır; uygulama açılışta kendi penceresini
    /// gösterebildiği için kullanıcının karşısına beklenmedik bir pencere çıkmasın.
    /// </remarks>
    [SupportedOSPlatform("windows")]
    public async Task<bool> StartAsync(CancellationToken ct = default)
    {
        if (await IsRunningAsync(ct).ConfigureAwait(false)) return true;
        var exe = FindExecutable() ?? throw new LlmException(Loc.T("Ollama.NotInstalled"));

        // Kurulum dosyası işi bitince Ollama'nın kendi uygulamasını açar; o zaten sunucuyu başlatıyorsa ikinci bir
        // sunucu başlatmak yerine onu bekleriz (aynı portu ikisi birden kullanamaz).
        if (!IsOllamaProcessRunning())
        {
            using (Process.Start(new ProcessStartInfo(exe, "serve")
                   {
                       UseShellExecute = false,
                       CreateNoWindow = true,
                       WindowStyle = ProcessWindowStyle.Hidden,
                       WorkingDirectory = Path.GetDirectoryName(exe)!,
                   })) { }
        }

        // İlk açılışta (özellikle kurulumdan hemen sonra) Ollama ekran kartını tanır; bu, gerçek denemede ~30 sn sürdü.
        for (var i = 0; i < StartWaitSeconds * 2; i++)
        {
            await Task.Delay(500, ct).ConfigureAwait(false);
            if (await IsRunningAsync(ct).ConfigureAwait(false)) return true;
        }
        return false;
    }

    /// <summary>Sunucunun yanıt vermesi için en fazla beklenen süre.</summary>
    public const int StartWaitSeconds = 120;

    private static bool IsOllamaProcessRunning()
    {
        foreach (var name in new[] { "ollama", "ollama app" })
        {
            var processes = Process.GetProcessesByName(name);
            var any = processes.Length > 0;
            foreach (var p in processes) p.Dispose();
            if (any) return true;
        }
        return false;
    }

    // ---------------- Kurulum ----------------

    /// <summary>winget komutunun argümanları (sessiz, onaysız, kullanıcıya soru sormadan).</summary>
    public static string WingetArguments =>
        $"install --id {WingetPackageId} --exact --silent --accept-package-agreements --accept-source-agreements --disable-interactivity";

    /// <summary>Inno Setup kurulum dosyası için sessiz kurulum argümanları.</summary>
    public const string InstallerArguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-";

    /// <summary>
    /// Ollama'yı kurar. Önce ollama.com'daki resmî kurulum dosyası indirilir (ilerleme çubuğuyla), dijital imzası
    /// doğrulanır ve sessizce kurulur; bu yol başarısız olursa winget denenir.
    /// </summary>
    /// <remarks>
    /// winget de güvenlidir (kendi bildirimindeki SHA-256 ile doğrular) ama indirme ilerlemesini dışarı vermez:
    /// gerçek denemede 2 GB'lık kurulum dosyası 13 dakika boyunca hiçbir ilerleme göstermeden indi. Bu yüzden yedek.
    /// </remarks>
    [SupportedOSPlatform("windows")]
    public async Task InstallAsync(IProgress<OllamaProgress>? progress, CancellationToken ct = default)
    {
        if (FindExecutable() is not null) return;
        try
        {
            await InstallFromOfficialInstallerAsync(progress, ct).ConfigureAwait(false);
            return;
        }
        catch (Exception ex) when (ex is LlmException or HttpRequestException or IOException or TimeoutException
                                         or OperationCanceledException // bağlantı zaman aşımı
                                   && !ct.IsCancellationRequested)
        {
            progress?.Report(new OllamaProgress(Loc.T("Ollama.Step.Winget")));
            try
            {
                await RunHiddenAsync("winget", WingetArguments, ct).ConfigureAwait(false);
            }
            catch (Win32Exception)
            {
                // winget yok (eski Windows 10 veya kaldırılmış).
            }
            if (FindExecutable() is null) throw;
        }
    }

    [SupportedOSPlatform("windows")]
    private async Task InstallFromOfficialInstallerAsync(IProgress<OllamaProgress>? progress, CancellationToken ct)
    {
        var file = Path.Combine(Path.GetTempPath(), $"OllamaSetup-{Guid.NewGuid():N}.exe");
        try
        {
            await DownloadAsync(InstallerUrl, file, progress, ct).ConfigureAwait(false);

            progress?.Report(new OllamaProgress(Loc.T("Ollama.Step.Verify")));
            if (!AuthenticodeVerifier.IsTrustedAndSignedBy(file, ExpectedPublisher, out var signer))
                throw new LlmException(Loc.T("Ollama.BadSignature", signer ?? "—"));

            progress?.Report(new OllamaProgress(Loc.T("Ollama.Step.Install")));
            var exit = await RunHiddenAsync(file, InstallerArguments, ct).ConfigureAwait(false);
            if (FindExecutable() is null)
                throw new LlmException(Loc.T("Ollama.InstallFailed", exit));
        }
        finally
        {
            try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>İndirme sırasında hiç veri gelmeden beklenebilecek en uzun süre.</summary>
    public static TimeSpan DownloadStallTimeout { get; set; } = TimeSpan.FromSeconds(60);

    internal async Task DownloadAsync(string url, string target, IProgress<OllamaProgress>? progress, CancellationToken ct)
    {
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new LlmException(Loc.T("Ollama.DownloadFailed", (int)response.StatusCode));
        var total = response.Content.Headers.ContentLength;
        await using var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var dest = File.Create(target);
        var buffer = new byte[81920];
        long done = 0;
        var lastReport = 0L;
        int read;
        // Bağlantı takılırsa (60 sn boyunca hiç veri gelmezse) sonsuza kadar beklemek yerine hata verilir.
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        while (true)
        {
            stall.CancelAfter(DownloadStallTimeout);
            try
            {
                read = await source.ReadAsync(buffer, stall.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new TimeoutException(Loc.T("Ollama.DownloadStalled"));
            }
            if (read == 0) break;
            await dest.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
            done += read;
            if (done - lastReport > 2_000_000 || done == total)
            {
                lastReport = done;
                progress?.Report(new OllamaProgress(Loc.T("Ollama.Step.Download", FormatBytes(done), total is { } t ? FormatBytes(t) : "?"),
                    total is > 0 ? (double)done / total.Value : null));
            }
        }
    }

    /// <summary>Bir programı pencere açmadan çalıştırır, bitmesini bekler; iptal edilirse sonlandırır.</summary>
    [SupportedOSPlatform("windows")]
    private static async Task<int> RunHiddenAsync(string file, string arguments, CancellationToken ct)
    {
        using var process = Process.Start(new ProcessStartInfo(file, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        }) ?? throw new Win32Exception();
        // Çıktı tamponu dolup süreç kilitlenmesin diye okunur (içeriği gerekmez).
        _ = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        _ = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw;
        }
        return process.ExitCode;
    }

    // ---------------- Model indirme ----------------

    /// <summary>
    /// Modeli belleğe yükler (Ollama API'sinde boş prompt'lu /api/generate isteği). En iyi çabayla yapılır:
    /// süre dolar veya hata olursa false döner; kullanıcı iptal ederse OperationCanceledException fırlatır.
    /// </summary>
    public async Task<bool> LoadModelAsync(string model, TimeSpan timeout, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            using var response = await http.PostAsync($"{BaseUrl}/api/generate",
                JsonContent.Create(new { model, keep_alive = "10m" }), cts.Token).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return false;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    /// <summary>Modeli Ollama'nın kendi API'siyle indirir (terminalde "ollama pull" ile aynı), ilerlemeyi bildirir.</summary>
    public async Task PullModelAsync(string model, IProgress<OllamaProgress>? progress, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/api/pull")
        {
            Content = JsonContent.Create(new { model, stream = true }),
        };
        using var response = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new LlmException(Loc.T("Ollama.PullFailed", model, ExtractError(body) ?? $"HTTP {(int)response.StatusCode}"));
        }

        var layers = new Dictionary<string, (long Total, long Completed)>();
        var success = false;
        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await foreach (var line in LlmProviderBase.ReadLinesAsync(stream, ct).ConfigureAwait(false))
        {
            var update = ParsePullLine(line, layers);
            if (update.Error is not null) throw new LlmException(Loc.T("Ollama.PullFailed", model, update.Error));
            if (update.Success) success = true;
            if (update.Progress is not null) progress?.Report(update.Progress);
        }
        if (!success) throw new LlmException(Loc.T("Ollama.PullFailed", model, Loc.T("Ollama.PullIncomplete")));
    }

    internal readonly record struct PullUpdate(OllamaProgress? Progress, bool Success, string? Error);

    /// <summary>/api/pull akışının tek satırını yorumlar; katmanların toplam/indirilen baytlarını biriktirir.</summary>
    internal static PullUpdate ParsePullLine(string line, Dictionary<string, (long Total, long Completed)> layers)
    {
        JsonElement root;
        try
        {
            using var doc = JsonDocument.Parse(line);
            root = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return default;
        }

        if (root.TryGetProperty("error", out var err)) return new PullUpdate(null, false, err.GetString() ?? "?");
        var status = root.TryGetProperty("status", out var s) ? s.GetString() ?? "" : "";
        if (status == "success") return new PullUpdate(new OllamaProgress(Loc.T("Ollama.Step.PullDone"), 1), true, null);

        if (root.TryGetProperty("digest", out var digest) && digest.GetString() is { } id &&
            root.TryGetProperty("total", out var totalEl) && totalEl.TryGetInt64(out var total) && total > 0)
        {
            var completed = root.TryGetProperty("completed", out var c) && c.TryGetInt64(out var cv) ? cv : 0;
            layers[id] = (total, Math.Min(completed, total));
            var sumTotal = layers.Values.Sum(l => l.Total);
            var sumDone = layers.Values.Sum(l => l.Completed);
            return new PullUpdate(new OllamaProgress(Loc.T("Ollama.Step.Pull", FormatBytes(sumDone), FormatBytes(sumTotal)),
                (double)sumDone / sumTotal), false, null);
        }

        // "pulling manifest", "verifying sha256 digest", "writing manifest" gibi kısa aşamalar
        var message = status.StartsWith("verifying", StringComparison.OrdinalIgnoreCase) ? Loc.T("Ollama.Step.PullVerify")
            : status.Contains("manifest", StringComparison.OrdinalIgnoreCase) ? Loc.T("Ollama.Step.PullPrepare")
            : null;
        return message is null ? default : new PullUpdate(new OllamaProgress(message), false, null);
    }

    private static string? ExtractError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("error", out var e) ? e.GetString() : null;
        }
        catch (JsonException)
        {
            return string.IsNullOrWhiteSpace(body) ? null : body.Trim();
        }
    }

    /// <summary>"1,2 GB" / "850 MB" biçiminde boyut (etkin dilin sayı biçimiyle).</summary>
    public static string FormatBytes(long bytes) => bytes >= 1_000_000_000
        ? (bytes / 1_000_000_000d).ToString("0.0", Loc.Culture) + " GB"
        : (bytes / 1_000_000d).ToString("0", Loc.Culture) + " MB";
}

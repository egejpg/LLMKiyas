using System.Diagnostics;
using System.Net;
using LLMKiyas.Core.Local;
using LLMKiyas.Core.Localization;
using LLMKiyas.Core.Providers;
using LLMKiyas.Core.Storage;

namespace LLMKiyas.Tests;

public sealed class OllamaSetupTests
{
    public OllamaSetupTests() => Loc.Language = AppLanguage.Turkish;

    private static OllamaEnvironment Env(params string[] existingFiles) =>
        new(@"C:\Users\x\AppData\Local", @"C:\Program Files", @"C:\Windows;C:\Tools\ollama-bin", f => existingFiles.Contains(f, StringComparer.OrdinalIgnoreCase));

    private static readonly string DefaultExe = @"C:\Users\x\AppData\Local\Programs\Ollama\ollama.exe";

    /// <summary>Sunucu kapalı: bağlantı reddedildi.</summary>
    private static HttpClient Offline() => FakeHandler.Create(_ => throw new HttpRequestException("bağlantı reddedildi")).Client;

    /// <summary>Sunucu açık; /api/tags verilen modelleri döndürür.</summary>
    private static HttpClient Online(params string[] models) => FakeHandler.Create(req => req.RequestUri!.AbsolutePath switch
    {
        "/api/version" => FakeHandler.Text("""{"version":"0.12.0"}""", HttpStatusCode.OK, "application/json"),
        "/api/tags" => FakeHandler.Text("{\"models\":[" + string.Join(",", models.Select(m => $"{{\"name\":\"{m}\"}}")) + "]}",
            HttpStatusCode.OK, "application/json"),
        _ => FakeHandler.Text("", HttpStatusCode.NotFound),
    }).Client;

    [Fact]
    public void FindExecutable_DefaultLocation_ThenPath()
    {
        Assert.Equal(DefaultExe, new OllamaSetup(Offline(), "http://localhost:11434", Env(DefaultExe)).FindExecutable());
        Assert.Equal(@"C:\Tools\ollama-bin\ollama.exe",
            new OllamaSetup(Offline(), "http://localhost:11434", Env(@"C:\Tools\ollama-bin\ollama.exe")).FindExecutable());
        Assert.Null(new OllamaSetup(Offline(), "http://localhost:11434", Env()).FindExecutable());
    }

    [Theory]
    [InlineData("http://localhost:11434", true)]
    [InlineData("http://127.0.0.1:11434/", true)]
    [InlineData("http://[::1]:11434", true)]
    [InlineData("http://192.168.1.20:11434", false)]
    [InlineData("https://ollama.example.com", false)]
    public void IsLocalAddress(string url, bool expected) =>
        Assert.Equal(expected, new OllamaSetup(Offline(), url, Env()).IsLocalAddress);

    [Theory]
    [InlineData("llama3.2:latest", "llama3.2", true)]
    [InlineData("llama3.2:latest", "Llama3.2:latest", true)]
    [InlineData("llama3.2:1b", "llama3.2", false)]
    [InlineData("qwen3:8b", "qwen3:8b", true)]
    [InlineData("llama3.2:latest", "llama3", false)]
    public void ModelMatches(string installed, string requested, bool expected) =>
        Assert.Equal(expected, OllamaSetup.ModelMatches(installed, requested));

    [Fact]
    public async Task Status_CoversEveryCase()
    {
        Assert.Equal(OllamaStatus.NotInstalled, await new OllamaSetup(Offline(), "http://localhost:11434", Env()).GetStatusAsync("llama3.2"));
        Assert.Equal(OllamaStatus.NotRunning, await new OllamaSetup(Offline(), "http://localhost:11434", Env(DefaultExe)).GetStatusAsync("llama3.2"));
        Assert.Equal(OllamaStatus.RemoteUnreachable, await new OllamaSetup(Offline(), "http://10.0.0.5:11434", Env(DefaultExe)).GetStatusAsync("llama3.2"));
        Assert.Equal(OllamaStatus.ModelMissing, await new OllamaSetup(Online("qwen3:latest"), "http://localhost:11434", Env()).GetStatusAsync("llama3.2"));
        Assert.Equal(OllamaStatus.Ready, await new OllamaSetup(Online("qwen3:latest", "llama3.2:latest"), "http://localhost:11434", Env()).GetStatusAsync("llama3.2"));
    }

    [Fact]
    public async Task PullModel_ReportsAggregatedProgress_AndSucceeds()
    {
        const string stream = """
            {"status":"pulling manifest"}
            {"status":"pulling aaa","digest":"sha256:aaa","total":2000000000,"completed":0}
            {"status":"pulling aaa","digest":"sha256:aaa","total":2000000000,"completed":1000000000}
            {"status":"pulling bbb","digest":"sha256:bbb","total":1000000,"completed":1000000}
            {"status":"pulling aaa","digest":"sha256:aaa","total":2000000000,"completed":2000000000}
            {"status":"verifying sha256 digest"}
            {"status":"writing manifest"}
            {"status":"success"}
            """;
        string? body = null;
        var (http, _) = FakeHandler.Create(req =>
        {
            body = req.Content!.ReadAsStringAsync().Result;
            return FakeHandler.Text(stream, HttpStatusCode.OK, "application/x-ndjson");
        });
        var reports = new List<OllamaProgress>();
        await new OllamaSetup(http, "http://localhost:11434", Env()).PullModelAsync("llama3.2", new SyncProgress(reports.Add));

        Assert.Contains("\"model\":\"llama3.2\"", body);
        var fractions = reports.Where(r => r.Fraction is not null).Select(r => r.Fraction!.Value).ToList();
        Assert.Equal(0, fractions[0]);
        Assert.InRange(fractions[1], 0.49, 0.51);              // 1 GB / 2 GB
        Assert.Equal(1, fractions[^1]);
        Assert.True(fractions.Zip(fractions.Skip(1)).All(p => p.Second >= p.First - 0.01), "ilerleme geri gitmemeli");
        Assert.Contains(reports, r => r.Message.Contains("1,0 GB / 2,0 GB"));
        Assert.Contains(reports, r => r.Message.Contains("doğrulanıyor"));
    }

    [Fact]
    public async Task PullModel_ErrorLine_Throws()
    {
        var (http, _) = FakeHandler.Create(_ => FakeHandler.Text("""
            {"status":"pulling manifest"}
            {"error":"pull model manifest: file does not exist"}
            """, HttpStatusCode.OK, "application/x-ndjson"));
        var ex = await Assert.ThrowsAsync<LlmException>(() =>
            new OllamaSetup(http, "http://localhost:11434", Env()).PullModelAsync("yok-boyle-model", null));
        Assert.Contains("yok-boyle-model", ex.Message);
        Assert.Contains("file does not exist", ex.Message);
    }

    [Fact]
    public async Task PullModel_StreamEndsWithoutSuccess_Throws()
    {
        var (http, _) = FakeHandler.Create(_ => FakeHandler.Text("""{"status":"pulling manifest"}""", HttpStatusCode.OK, "application/x-ndjson"));
        await Assert.ThrowsAsync<LlmException>(() => new OllamaSetup(http, "http://localhost:11434", Env()).PullModelAsync("llama3.2", null));
    }

    [Fact]
    public async Task Download_ReportsProgress_AndWritesFile()
    {
        var data = new byte[5_000_000];
        new Random(1).NextBytes(data);
        var (http, _) = FakeHandler.Create(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(data) });
        var file = Path.Combine(Path.GetTempPath(), $"indirme-{Guid.NewGuid():N}.bin");
        var reports = new List<OllamaProgress>();
        try
        {
            await new OllamaSetup(http, "http://localhost:11434", Env()).DownloadAsync("https://ollama.com/x", file, new SyncProgress(reports.Add), default);
            Assert.Equal(data, File.ReadAllBytes(file));
            Assert.Equal(1, reports[^1].Fraction);
            Assert.Contains("5 MB / 5 MB", reports[^1].Message); // ondalık birimler (Ollama ve indirme siteleri gibi)
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public async Task Download_StalledConnection_TimesOutInsteadOfHanging()
    {
        var old = OllamaSetup.DownloadStallTimeout;
        OllamaSetup.DownloadStallTimeout = TimeSpan.FromMilliseconds(300);
        var (http, _) = FakeHandler.Create(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StallingStream()) });
        var file = Path.Combine(Path.GetTempPath(), $"takilan-{Guid.NewGuid():N}.bin");
        try
        {
            var sw = Stopwatch.StartNew();
            var ex = await Assert.ThrowsAsync<TimeoutException>(() =>
                new OllamaSetup(http, "http://localhost:11434", Env()).DownloadAsync("https://ollama.com/x", file, null, default));
            Assert.InRange(sw.ElapsedMilliseconds, 250, 5000);
            Assert.Contains("60", ex.Message);
        }
        finally
        {
            OllamaSetup.DownloadStallTimeout = old;
            File.Delete(file);
        }
    }

    [Fact]
    public async Task Download_UserCancel_IsNotReportedAsStall()
    {
        var (http, _) = FakeHandler.Create(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StallingStream()) });
        var file = Path.Combine(Path.GetTempPath(), $"iptal-{Guid.NewGuid():N}.bin");
        using var cts = new CancellationTokenSource(200);
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                new OllamaSetup(http, "http://localhost:11434", Env()).DownloadAsync("https://ollama.com/x", file, null, cts.Token));
        }
        finally { File.Delete(file); }
    }

    /// <summary>İlk birkaç baytı verip sonra hiç veri göndermeyen (takılan) bağlantı.</summary>
    private sealed class StallingStream : Stream
    {
        private bool _sent;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (!_sent) { _sent = true; buffer.Span[0] = 0x4D; return 1; }
            await Task.Delay(Timeout.Infinite, ct);
            return 0;
        }
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) =>
            ReadAsync(buffer.AsMemory(offset, count), ct).AsTask();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public async Task LoadModel_SendsEmptyPromptLoad_AndIsBestEffort()
    {
        string? body = null, path = null;
        var (ok, _) = FakeHandler.Create(req =>
        {
            path = req.RequestUri!.AbsolutePath;
            body = req.Content!.ReadAsStringAsync().Result;
            return FakeHandler.Text("""{"model":"llama3.2","response":"","done":true,"done_reason":"load"}""", HttpStatusCode.OK, "application/json");
        });
        Assert.True(await new OllamaSetup(ok, "http://localhost:11434", Env()).LoadModelAsync("llama3.2", TimeSpan.FromSeconds(5)));
        Assert.Equal("/api/generate", path);
        Assert.Contains("\"model\":\"llama3.2\"", body);
        Assert.DoesNotContain("prompt", body);

        // Yavaş yükleme süreyi aşarsa kurulum başarısız sayılmaz, yalnızca false döner.
        var (slowAsync, _) = FakeHandler.Create(_ => throw new TaskCanceledException());
        Assert.False(await new OllamaSetup(slowAsync, "http://localhost:11434", Env()).LoadModelAsync("llama3.2", TimeSpan.FromMilliseconds(200)));
        Assert.False(await new OllamaSetup(Offline(), "http://localhost:11434", Env()).LoadModelAsync("llama3.2", TimeSpan.FromSeconds(5)));

        // Kullanıcı iptali ise yukarı iletilir.
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new OllamaSetup(slowAsync, "http://localhost:11434", Env()).LoadModelAsync("llama3.2", TimeSpan.FromSeconds(5), cts.Token));
    }

    [Fact]
    public void InstallCommands_AreSilentAndPinned()
    {
        Assert.Contains("--id Ollama.Ollama --exact", OllamaSetup.WingetArguments);
        Assert.Contains("--silent", OllamaSetup.WingetArguments);
        Assert.Contains("--disable-interactivity", OllamaSetup.WingetArguments);
        Assert.StartsWith("https://ollama.com/", OllamaSetup.InstallerUrl);
        Assert.Contains("/VERYSILENT", OllamaSetup.InstallerArguments);
    }

    [Fact]
    public void Authenticode_AcceptsSignedRejectsUnsignedAndTampered()
    {
        if (!OperatingSystem.IsWindows()) return;

        // Test sürecini çalıştıran .NET programı (dotnet.exe / testhost.exe) Microsoft imzalıdır.
        var signed = Process.GetCurrentProcess().MainModule!.FileName;
        Assert.True(AuthenticodeVerifier.IsTrustedAndSignedBy(signed, "Microsoft", out var signer), $"imzalayan: {signer}");
        Assert.False(AuthenticodeVerifier.IsTrustedAndSignedBy(signed, OllamaSetup.ExpectedPublisher, out _));

        var unsigned = Path.Combine(Path.GetTempPath(), $"imzasiz-{Guid.NewGuid():N}.exe");
        var tampered = Path.Combine(Path.GetTempPath(), $"bozuk-{Guid.NewGuid():N}.exe");
        try
        {
            File.WriteAllBytes(unsigned, [0x4D, 0x5A, 1, 2, 3]);
            Assert.False(AuthenticodeVerifier.IsTrustedAndSignedBy(unsigned, "Microsoft", out var none));
            Assert.Null(none);

            // İmzalı dosyanın ortasında bir bayt değiştirilirse imza artık geçersiz olmalı.
            var bytes = File.ReadAllBytes(signed);
            bytes[bytes.Length / 3] ^= 0xFF;
            File.WriteAllBytes(tampered, bytes);
            Assert.False(AuthenticodeVerifier.IsSignatureTrusted(tampered));
            Assert.False(AuthenticodeVerifier.IsTrustedAndSignedBy(tampered, "Microsoft", out _));
        }
        finally
        {
            File.Delete(unsigned);
            File.Delete(tampered);
        }
    }

    [Fact]
    public void DefaultPanels_NeedNoLocalInstall()
    {
        var panels = AppSettings.DefaultPanels();
        Assert.Equal(["gemini", "groq", "groq"], panels.Select(p => p.ProviderId));
        Assert.Equal("openai/gpt-oss-20b", panels[1].Model);
        Assert.Equal("openai/gpt-oss-120b", panels[2].Model);
        Assert.All(panels, p => Assert.False(ProviderCatalog.Find(p.ProviderId)!.IsLocal));
    }

    [Fact]
    public void EstimatedSize_KnownSuggestedModels()
    {
        foreach (var m in ProviderCatalog.Ollama.SuggestedModels)
            Assert.NotNull(OllamaSetup.EstimatedSizeGb(m));
        Assert.Null(OllamaSetup.EstimatedSizeGb("bilinmeyen-model"));
    }

    /// <summary>Progress&lt;T&gt; olayları iş parçacığı havuzunda geciktirir; testte anında toplamak için.</summary>
    private sealed class SyncProgress(Action<OllamaProgress> report) : IProgress<OllamaProgress>
    {
        public void Report(OllamaProgress value) => report(value);
    }
}

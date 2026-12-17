using System.IO;
using LLMKiyas.Core.History;
using LLMKiyas.Core.Providers;
using LLMKiyas.Core.Storage;
using LLMKiyas.Core.Templates;

namespace LLMKiyas.Services;

/// <summary>Uygulama genelinde paylaşılan servisler (ayarlar, anahtarlar, geçmiş, şablonlar).</summary>
public sealed class AppServices
{
    private Dictionary<string, string> _apiKeys;

    public AppServices()
    {
        Settings = (JsonFileStore.Load<AppSettings>(AppPaths.SettingsFile) ?? new AppSettings()).Normalize();
        Secrets = new SecretStore(AppPaths.SecretsFile);
        _apiKeys = Secrets.Load();
        History = new HistoryRepository(AppPaths.HistoryDatabase);
        Templates = new TemplateStore(AppPaths.TemplatesFile);
    }

    public AppSettings Settings { get; }
    public SecretStore Secrets { get; }
    public HistoryRepository History { get; }
    public TemplateStore Templates { get; }

    public string? GetApiKey(string providerId) =>
        _apiKeys.TryGetValue(providerId, out var key) && !string.IsNullOrWhiteSpace(key) ? key : null;

    public IReadOnlyDictionary<string, string> ApiKeys => _apiKeys;

    public void SetApiKeys(IDictionary<string, string> keys)
    {
        _apiKeys = new Dictionary<string, string>(keys, StringComparer.OrdinalIgnoreCase);
        Secrets.Save(_apiKeys);
    }

    public bool HasApiKey(ProviderInfo info) => !info.RequiresApiKey || GetApiKey(info.Id) is not null;

    public ILlmProvider CreateProvider(ProviderInfo info) =>
        ProviderFactory.Create(info, Settings.GetBaseUrl(info), GetApiKey(info.Id));

    public void SaveSettings()
    {
        try
        {
            JsonFileStore.Save(AppPaths.SettingsFile, Settings);
        }
        catch (IOException ex)
        {
            Logger.Log("Ayarlar kaydedilemedi", ex);
        }
    }
}

/// <summary>Beklenmeyen hataları errors.log dosyasına yazar.</summary>
public static class Logger
{
    private static readonly Lock Sync = new();

    public static void Log(string message, Exception? ex = null)
    {
        try
        {
            lock (Sync)
            {
                File.AppendAllText(AppPaths.ErrorLog,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
            }
        }
        catch
        {
            // Günlük yazılamazsa uygulamayı düşürmeyelim.
        }
    }
}

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LLMKiyas.Core.Storage;

/// <summary>JSON dosyalarını güvenli şekilde okur/yazar.</summary>
public static class JsonFileStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Türkçe karakterler okunabilir kalsın
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// Dosyayı okur. Dosya yoksa null döner; bozuksa yedeğini (.bozuk) alıp null döner,
    /// böylece uygulama varsayılan ayarlarla açılmaya devam eder.
    /// </summary>
    public static T? Load<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            return string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<T>(json, Options);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            try { File.Copy(path, path + ".bozuk", overwrite: true); } catch { /* yedek alınamazsa da devam */ }
            return null;
        }
    }

    /// <summary>Önce geçici dosyaya yazar, sonra yerine taşır (yarım kalmış dosya oluşmaz).</summary>
    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options), new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }
}

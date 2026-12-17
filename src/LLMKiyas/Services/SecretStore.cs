using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LLMKiyas.Services;

/// <summary>
/// API anahtarlarını Windows DPAPI ile şifreleyerek saklar.
/// Şifreli dosya yalnızca aynı Windows kullanıcısı tarafından çözülebilir; kopyalansa bile başka bilgisayarda açılamaz.
/// </summary>
public sealed class SecretStore(string filePath)
{
    // Ek entropi: başka bir uygulamanın aynı kullanıcı adına şifrelediği veriyle karışmasın.
    private static readonly byte[] Entropy = "LLMKiyas.ApiKeys.v1"u8.ToArray();

    /// <summary>Son okumada dosya bozuk/başka kullanıcıya ait olduğu için çözülemediyse true.</summary>
    public bool LastLoadFailed { get; private set; }

    public Dictionary<string, string> Load()
    {
        LastLoadFailed = false;
        var empty = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(filePath)) return empty;
        try
        {
            var encrypted = File.ReadAllBytes(filePath);
            var json = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(Encoding.UTF8.GetString(json));
            return dict is null ? empty : new Dictionary<string, string>(dict, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException)
        {
            LastLoadFailed = true;
            return empty;
        }
    }

    public void Save(IReadOnlyDictionary<string, string> keys)
    {
        var clean = keys.Where(k => !string.IsNullOrWhiteSpace(k.Value))
                        .ToDictionary(k => k.Key, k => k.Value.Trim());
        var json = JsonSerializer.SerializeToUtf8Bytes(clean);
        var encrypted = ProtectedData.Protect(json, Entropy, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
        var tmp = filePath + ".tmp";
        File.WriteAllBytes(tmp, encrypted);
        File.Move(tmp, filePath, overwrite: true);
    }
}

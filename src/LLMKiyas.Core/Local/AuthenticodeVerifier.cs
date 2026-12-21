using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography.X509Certificates;

namespace LLMKiyas.Core.Local;

/// <summary>
/// İndirilen bir programın Windows Authenticode imzasını doğrular: imza geçerli ve güvenilir bir sertifika zincirine
/// bağlı mı, imzalayan beklenen yayıncı mı? İnternetten indirilen kurulum dosyası ancak bu kontrolden geçerse çalıştırılır.
/// </summary>
[SupportedOSPlatform("windows")]
public static class AuthenticodeVerifier
{
    /// <summary>Dosya geçerli şekilde imzalı ve imzalayanın adı <paramref name="expectedPublisher"/> içeriyorsa true.</summary>
    /// <param name="signer">Bulunan imzalayanın adı (bilgi amaçlı; imza yoksa null).</param>
    public static bool IsTrustedAndSignedBy(string path, string expectedPublisher, out string? signer)
    {
        signer = GetSigner(path);
        return signer is not null &&
               signer.Contains(expectedPublisher, StringComparison.OrdinalIgnoreCase) &&
               IsSignatureTrusted(path);
    }

    /// <summary>İmzalayan sertifikanın "Kuruluş" (O) veya "Ortak ad" (CN) değeri; imza yoksa null.</summary>
    public static string? GetSigner(string path)
    {
        try
        {
#pragma warning disable SYSLIB0057 // Authenticode imzasından sertifika okumanın tek yerleşik yolu
            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
            var org = cert.SubjectName.EnumerateRelativeDistinguishedNames()
                .FirstOrDefault(r => r.GetSingleElementType().Value == "2.5.4.10")?.GetSingleElementValue();
            return org ?? cert.GetNameInfo(X509NameType.SimpleName, false);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null; // imzasız dosya
        }
    }

    /// <summary>WinVerifyTrust ile imzanın bütünlüğünü ve sertifika zincirini doğrular (dosya değiştirilmişse false).</summary>
    public static bool IsSignatureTrusted(string path)
    {
        var fileInfo = new WinTrustFileInfo
        {
            cbStruct = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
            pcwszFilePath = path,
        };
        var filePtr = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustFileInfo>());
        try
        {
            Marshal.StructureToPtr(fileInfo, filePtr, false);
            var data = new WinTrustData
            {
                cbStruct = (uint)Marshal.SizeOf<WinTrustData>(),
                dwUIChoice = 2,            // WTD_UI_NONE
                fdwRevocationChecks = 0,   // WTD_REVOKE_NONE (çevrimdışıyken de çalışsın)
                dwUnionChoice = 1,         // WTD_CHOICE_FILE
                pFile = filePtr,
                dwStateAction = 0,         // WTD_STATEACTION_IGNORE
                dwProvFlags = 0x00000080,  // WTD_CACHE_ONLY_URL_RETRIEVAL
            };
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
            return WinVerifyTrust(IntPtr.Zero, ref action, ref data) == 0;
        }
        finally
        {
            Marshal.DestroyStructure<WinTrustFileInfo>(filePtr);
            Marshal.FreeHGlobal(filePtr);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustFileInfo
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustData
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false)]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref WinTrustData data);
}

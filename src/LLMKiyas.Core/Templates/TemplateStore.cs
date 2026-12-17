using System.Text.Json;
using LLMKiyas.Core.Storage;

namespace LLMKiyas.Core.Templates;

/// <summary>Hazır veya kullanıcının kaydettiği bir prompt şablonu.</summary>
public sealed record PromptTemplate
{
    public required string Name { get; init; }
    public string Category { get; init; } = "Kendi Şablonlarım";
    public required string Prompt { get; init; }
    public string? SystemPrompt { get; init; }
    public bool IsBuiltIn { get; init; }

    public string DisplayName => $"{Category} · {Name}";
    public override string ToString() => DisplayName;
}

/// <summary>Hazır şablonları ve kullanıcı şablonlarını (templates.json) yönetir.</summary>
public sealed class TemplateStore(string filePath)
{
    public static IReadOnlyList<PromptTemplate> BuiltIn { get; } =
    [
        new()
        {
            IsBuiltIn = true, Category = "Kodlama", Name = "Fonksiyon yazdır",
            Prompt = "C# ile bir sayının asal olup olmadığını kontrol eden verimli bir fonksiyon yaz. Kodun nasıl çalıştığını kısaca açıkla ve zaman karmaşıklığını belirt.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Kodlama", Name = "Hata bul",
            Prompt = """
                Aşağıdaki C# kodunda bir hata var. Hatayı bul, neden oluştuğunu açıkla ve düzeltilmiş kodu yaz.

                int[] sayilar = { 3, 7, 1, 9 };
                int enBuyuk = 0;
                for (int i = 0; i <= sayilar.Length; i++)
                {
                    if (sayilar[i] > enBuyuk) enBuyuk = sayilar[i];
                }
                Console.WriteLine(enBuyuk);
                """,
        },
        new()
        {
            IsBuiltIn = true, Category = "Kodlama", Name = "SQL sorgusu",
            Prompt = "Ogrenciler(Id, Ad, Bolum) ve Notlar(OgrenciId, Ders, Not) tabloları var. Her bölümün not ortalamasını hesaplayan ve ortalaması 70'in üstünde olan bölümleri büyükten küçüğe sıralayan SQL sorgusunu yaz.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Mantık", Name = "Tavuk ve inek",
            Prompt = "Bir çiftlikte tavuklar ve inekler var. Toplam 30 kafa ve 74 bacak sayılıyor. Kaç tavuk ve kaç inek vardır? Adım adım çöz.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Mantık", Name = "Şaşırtmaca soru",
            Prompt = "Ayşe'nin 3 erkek kardeşi var. Her erkek kardeşinin 2 kız kardeşi var. Ayşe'nin kaç kız kardeşi vardır? Cevabını gerekçelendir.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Dil", Name = "Türkçe → İngilizce çeviri",
            Prompt = "Aşağıdaki metni doğal ve akıcı bir İngilizceye çevir:\n\n\"Görsel programlama dersi kapsamında, aynı soruyu farklı yapay zekâ modellerine sorarak cevaplarını hız, doğruluk ve maliyet açısından karşılaştıran bir masaüstü uygulaması geliştirdik.\"",
        },
        new()
        {
            IsBuiltIn = true, Category = "Dil", Name = "Metin özetleme",
            Prompt = "Aşağıdaki metni en fazla 3 madde halinde özetle:\n\n\"Büyük dil modelleri, çok büyük metin veri kümeleri üzerinde eğitilen ve bir sonraki kelimeyi tahmin ederek metin üreten yapay zekâ modelleridir. Soru cevaplama, çeviri, özetleme ve kod yazma gibi birçok görevde kullanılırlar. Ancak bazen gerçek olmayan bilgiler üretebilirler; bu duruma 'halüsinasyon' denir. Bu nedenle önemli kararlarda modelin çıktısının bir insan tarafından doğrulanması önerilir.\"",
        },
        new()
        {
            IsBuiltIn = true, Category = "Dil", Name = "Resmî e-posta",
            Prompt = "Hocama, ödev teslim tarihinin bir hafta uzatılmasını rica eden kısa, kibar ve resmî bir e-posta yaz. Sebep: aynı hafta üç sınavım var.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Yaratıcılık", Name = "Kısa şiir",
            Prompt = "Yapay zekâ ve insan arasındaki dostluğu anlatan, 4 kıtalık, kafiyeli kısa bir Türkçe şiir yaz.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Açıklama", Name = "Basitçe anlat",
            Prompt = "Kuantum bilgisayarların ne olduğunu 10 yaşındaki bir çocuğa anlatır gibi, günlük hayattan bir benzetmeyle açıkla.",
            SystemPrompt = "Sen sabırlı ve eğlenceli bir öğretmensin. Kısa cümleler kullan.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Bilgi", Name = "Doğruluk testi",
            Prompt = "Türkiye'nin en uzun nehri hangisidir, yaklaşık uzunluğu nedir ve hangi denize dökülür? Emin olmadığın bilgileri belirt.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Veri", Name = "JSON çıkarma",
            Prompt = "Aşağıdaki metinden kişi bilgilerini çıkar ve yalnızca geçerli bir JSON döndür (ad, soyad, yas, sehir, meslek alanları):\n\n\"Merhaba, ben Zeynep Kaya. 24 yaşındayım, İzmir'de yaşıyorum ve yazılım geliştirici olarak çalışıyorum.\"",
            SystemPrompt = "Yalnızca JSON çıktısı ver, açıklama ekleme.",
        },
    ];

    /// <summary>Kullanıcı şablonlarını dosyadan okur (dosya yoksa/bozuksa boş liste).</summary>
    public List<PromptTemplate> LoadUserTemplates() =>
        JsonFileStore.Load<List<PromptTemplate>>(filePath)?
            .Select(t => t with { IsBuiltIn = false })
            .ToList() ?? [];

    public void SaveUserTemplates(IEnumerable<PromptTemplate> templates) =>
        JsonFileStore.Save(filePath, templates.Where(t => !t.IsBuiltIn).ToList());

    /// <summary>Önce hazır şablonlar, sonra kullanıcı şablonları.</summary>
    public List<PromptTemplate> LoadAll() => [.. BuiltIn, .. LoadUserTemplates()];
}

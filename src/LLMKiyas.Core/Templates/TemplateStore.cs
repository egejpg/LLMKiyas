using System.Text.Json;
using LLMKiyas.Core.Localization;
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

    /// <summary>Listede görünen ad. Kullanıcı şablonlarının kategorisi etkin dilde gösterilir.</summary>
    public string DisplayName => $"{(IsBuiltIn ? Category : Loc.T("Templates.MyCategory"))} · {Name}";
    public override string ToString() => DisplayName;
}

/// <summary>Hazır şablonları ve kullanıcı şablonlarını (templates.json) yönetir.</summary>
public sealed class TemplateStore(string filePath)
{
    /// <summary>Etkin dildeki hazır şablonlar.</summary>
    public static IReadOnlyList<PromptTemplate> BuiltIn => BuiltInFor(Loc.Language);

    public static IReadOnlyList<PromptTemplate> BuiltInFor(AppLanguage language) =>
        language == AppLanguage.English ? English : Turkish;

    private static readonly IReadOnlyList<PromptTemplate> Turkish =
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

    private static readonly IReadOnlyList<PromptTemplate> English =
    [
        new()
        {
            IsBuiltIn = true, Category = "Coding", Name = "Write a function",
            Prompt = "Write an efficient C# function that checks whether a number is prime. Briefly explain how the code works and state its time complexity.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Coding", Name = "Find the bug",
            Prompt = """
                The following C# code has a bug. Find it, explain why it happens and write the corrected code.

                int[] numbers = { 3, 7, 1, 9 };
                int largest = 0;
                for (int i = 0; i <= numbers.Length; i++)
                {
                    if (numbers[i] > largest) largest = numbers[i];
                }
                Console.WriteLine(largest);
                """,
        },
        new()
        {
            IsBuiltIn = true, Category = "Coding", Name = "SQL query",
            Prompt = "There are two tables: Students(Id, Name, Department) and Grades(StudentId, Course, Grade). Write an SQL query that calculates the average grade of each department and lists the departments with an average above 70, from highest to lowest.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Logic", Name = "Chickens and cows",
            Prompt = "A farm has chickens and cows. There are 30 heads and 74 legs in total. How many chickens and how many cows are there? Solve it step by step.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Logic", Name = "Trick question",
            Prompt = "Sally has 3 brothers. Each of her brothers has 2 sisters. How many sisters does Sally have? Explain your answer.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Language", Name = "English → Turkish translation",
            Prompt = "Translate the following text into natural, fluent Turkish:\n\n\"For our visual programming course, we built a desktop application that asks different AI models the same question and compares their answers in terms of speed, accuracy and cost.\"",
        },
        new()
        {
            IsBuiltIn = true, Category = "Language", Name = "Summarize text",
            Prompt = "Summarize the following text in at most 3 bullet points:\n\n\"Large language models are AI models that are trained on very large collections of text and generate text by predicting the next word. They are used for many tasks such as question answering, translation, summarization and writing code. However, they sometimes produce information that is not true; this is called 'hallucination'. For this reason, it is recommended that a person verifies the model's output for important decisions.\"",
        },
        new()
        {
            IsBuiltIn = true, Category = "Language", Name = "Formal email",
            Prompt = "Write a short, polite and formal email to my professor asking for a one-week extension on an assignment deadline. Reason: I have three exams that same week.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Creativity", Name = "Short poem",
            Prompt = "Write a short rhyming poem of 4 stanzas about the friendship between artificial intelligence and humans.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Explaining", Name = "Explain simply",
            Prompt = "Explain what quantum computers are as if you were talking to a 10-year-old, using an analogy from everyday life.",
            SystemPrompt = "You are a patient and fun teacher. Use short sentences.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Knowledge", Name = "Accuracy test",
            Prompt = "What is the longest river that flows entirely within Turkey, roughly how long is it and which sea does it flow into? Point out anything you are not sure about.",
        },
        new()
        {
            IsBuiltIn = true, Category = "Data", Name = "Extract JSON",
            Prompt = "Extract the person's details from the text below and return only valid JSON (fields: firstName, lastName, age, city, occupation):\n\n\"Hi, I'm Emily Carter. I'm 24 years old, I live in Manchester and I work as a software developer.\"",
            SystemPrompt = "Output JSON only, with no explanation.",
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

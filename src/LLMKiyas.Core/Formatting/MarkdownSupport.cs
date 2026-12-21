using Markdig;
using Markdig.Renderers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace LLMKiyas.Core.Formatting;

/// <summary>
/// Model yanıtlarındaki Markdown'ı ayrıştırmak için ortak ayarlar. Hem arayüz (WPF) hem HTML dışa aktarma bunu kullanır.
/// </summary>
/// <remarks>
/// Model çıktısı güvenilmeyen metindir: ham HTML etiketleri metin olarak kalır (<see cref="MarkdownExtensions.DisableHtml"/>),
/// yalnızca http/https/mailto bağlantılarına izin verilir ve resimler yüklenmez (bağlantıya çevrilir).
/// </remarks>
public static class MarkdownSupport
{
    /// <summary>
    /// Kalın/italik/üstü çizili, tablolar, görev listeleri ve otomatik bağlantılar. Sohbet arayüzlerinde olduğu gibi
    /// tek satır sonu da satır sonu sayılır (modeller "Adım 1:\nAdım 2:" gibi satırları bu şekilde yazar).
    /// </summary>
    public static MarkdownPipeline Pipeline { get; } = new MarkdownPipelineBuilder()
        .UseEmphasisExtras()
        .UsePipeTables()
        .UseTaskLists()
        .UseAutoLinks()
        .UseSoftlineBreakAsHardlineBreak()
        .DisableHtml()
        .Build();

    /// <summary>Metni ayrıştırır; güvensiz bağlantıları etkisizleştirir, resimleri bağlantıya çevirir.</summary>
    public static MarkdownDocument Parse(string? markdown)
    {
        var doc = Markdown.Parse(markdown ?? "", Pipeline);
        foreach (var link in doc.Descendants<LinkInline>())
        {
            link.IsImage = false;
            if (!IsSafeUrl(link.Url)) link.Url = "";
        }
        return doc;
    }

    /// <summary>Markdown'ı güvenli HTML'e çevirir (dışa aktarılan raporlar için).</summary>
    public static string ToHtml(string? markdown)
    {
        var doc = Parse(markdown);
        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        Pipeline.Setup(renderer);
        renderer.Render(doc);
        writer.Flush();
        return writer.ToString();
    }

    /// <summary>Tarayıcıda açılmasına izin verilen bağlantılar: http, https ve mailto.</summary>
    public static bool IsSafeUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto);
}

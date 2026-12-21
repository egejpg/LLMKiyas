using LLMKiyas.Core.Comparison;
using LLMKiyas.Core.Export;
using LLMKiyas.Core.Formatting;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace LLMKiyas.Tests;

public sealed class MarkdownTests
{
    [Fact]
    public void ToHtml_FormatsCommonModelOutput()
    {
        const string md = """
            ## Çözüm

            **Sonuç:** Ayşe'nin *tek* bir kız kardeşi vardır.

            1. Erkek kardeşlerin 2 kız kardeşi var
            2. Biri Ayşe'dir

            - madde
            - `kod`

            | Model | Hız |
            |---|---:|
            | Groq | 700 |

            ```python
            print("merhaba")
            ```

            > alıntı

            ---
            ~~yanlış~~
            """;
        var html = MarkdownSupport.ToHtml(md);

        Assert.Contains("<h2", html);
        Assert.Contains("<strong>Sonuç:</strong>", html);
        Assert.Contains("<em>tek</em>", html);
        Assert.Contains("<ol>", html);
        Assert.Contains("<ul>", html);
        Assert.Contains("<code>kod</code>", html);
        Assert.Contains("<table>", html);
        Assert.Contains("<td style=\"text-align: right;\">700</td>", html);
        Assert.Contains("print(&quot;merhaba&quot;)", html);
        Assert.Contains("<blockquote>", html);
        Assert.Contains("<hr />", html);
        Assert.Contains("<del>yanlış</del>", html);
    }

    [Fact]
    public void SingleNewline_IsLineBreak()
    {
        // Modeller "Adım 1:\nAdım 2:" gibi satırları tek satır sonuyla ayırır; birleşmemeli.
        var html = MarkdownSupport.ToHtml("Adım 1: x\nAdım 2: y");
        Assert.Contains("Adım 1: x<br />", html);
    }

    [Fact]
    public void ToHtml_NeutralizesUnsafeContent()
    {
        var html = MarkdownSupport.ToHtml("""
            <script>alert(1)</script>

            <img src=x onerror=alert(1)>

            [tıkla](javascript:alert(1)) [güvenli](https://example.com) ![resim](https://tracker.example/pixel.png)
            """);

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", html);
        Assert.DoesNotContain("javascript:", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("href=\"https://example.com\"", html);
        // Resim yüklenmez, bağlantı olarak kalır (raporu açınca dış sunucuya istek gitmesin).
        Assert.Contains("href=\"https://tracker.example/pixel.png\"", html);
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("http://example.com/a?b=1", true)]
    [InlineData("mailto:a@b.com", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("file:///C:/Windows/system32/calc.exe", false)]
    [InlineData("vbscript:x", false)]
    [InlineData("relative/path", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSafeUrl(string? url, bool expected) => Assert.Equal(expected, MarkdownSupport.IsSafeUrl(url));

    [Fact]
    public void Parse_HandlesUnfinishedStreamingText()
    {
        // Akış sırasında metin yarıda kesilmiş olabilir: kapanmamış kod bloğu, yarım tablo, yarım vurgu.
        foreach (var partial in new[] { "```cs\nvar x = 1;", "| a | b |\n|---", "**yarım", "1. bir\n2.", "[bağ](https://ex" })
        {
            var doc = MarkdownSupport.Parse(partial);
            Assert.NotNull(doc);
        }
        Assert.IsType<FencedCodeBlock>(MarkdownSupport.Parse("```cs\nvar x = 1;")[0]);
    }

    [Fact]
    public void Parse_ProducesStructureForWpfRenderer()
    {
        var doc = MarkdownSupport.Parse("# Başlık\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\n[x](javascript:kötü)");
        Assert.Equal(1, Assert.IsType<HeadingBlock>(doc[0]).Level);
        Assert.IsType<Table>(doc[1]);
        var link = doc.Descendants<LinkInline>().Single();
        Assert.Equal("", link.Url);
    }

    [Fact]
    public void HtmlExport_RendersResponsesAsMarkdown()
    {
        var record = new ComparisonRecord
        {
            Prompt = "soru",
            Results = [new ResultRecord { Slot = 1, ProviderName = "Groq", Model = "m", Status = RunStatus.Completed, Response = "**kalın** <b>ham</b>" }],
        };
        var html = ComparisonExporter.ToHtml([record]);
        Assert.Contains("<div class=\"md\"><p><strong>kalın</strong> &lt;b&gt;ham&lt;/b&gt;</p>", html);
        Assert.Contains("<code class=\"model\">m</code>", html);
    }
}

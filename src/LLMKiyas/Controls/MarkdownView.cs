using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using LLMKiyas.Core.Formatting;
using LLMKiyas.Services;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MdBlock = Markdig.Syntax.Block;
using MdInline = Markdig.Syntax.Inlines.Inline;
using MdTable = Markdig.Extensions.Tables.Table;
using MdTableCell = Markdig.Extensions.Tables.TableCell;
using MdTableRow = Markdig.Extensions.Tables.TableRow;
using WpfBlock = System.Windows.Documents.Block;
using WpfInline = System.Windows.Documents.Inline;
using WpfList = System.Windows.Documents.List;
using WpfTable = System.Windows.Documents.Table;
using WpfTableCell = System.Windows.Documents.TableCell;
using WpfTableRow = System.Windows.Documents.TableRow;

namespace LLMKiyas.Controls;

/// <summary>
/// Model yanıtını Markdown olarak biçimlendirip gösteren salt okunur, seçilebilir metin alanı
/// (kalın/italik, başlıklar, listeler, kod blokları, alıntılar, tablolar, bağlantılar).
/// </summary>
/// <remarks>
/// Akış (streaming) sırasında metin saniyede onlarca kez değişir; her değişiklikte belgeyi yeniden kurmak yerine
/// en fazla <see cref="RenderInterval"/> aralıkla yeniden çizilir. Renkler tema kaynaklarına (DynamicResource)
/// bağlıdır, böylece koyu/açık tema değişince yeniden çizim gerekmez.
/// </remarks>
public sealed class MarkdownView : RichTextBox
{
    private static readonly TimeSpan RenderInterval = TimeSpan.FromMilliseconds(120);
    private static readonly FontFamily CodeFont = new("Cascadia Mono, Consolas, Courier New");

    public static readonly DependencyProperty MarkdownProperty = DependencyProperty.Register(
        nameof(Markdown), typeof(string), typeof(MarkdownView), new PropertyMetadata("", (d, _) => ((MarkdownView)d).OnMarkdownChanged()));

    public static readonly DependencyProperty RenderMarkdownProperty = DependencyProperty.Register(
        nameof(RenderMarkdown), typeof(bool), typeof(MarkdownView), new PropertyMetadata(true, (d, _) => ((MarkdownView)d).RenderNow()));

    public static readonly DependencyProperty AutoScrollProperty = DependencyProperty.Register(
        nameof(AutoScroll), typeof(bool), typeof(MarkdownView), new PropertyMetadata(false));

    /// <summary>Gösterilecek ham metin (Markdown).</summary>
    public string Markdown { get => (string)GetValue(MarkdownProperty); set => SetValue(MarkdownProperty, value); }

    /// <summary>false ise metin biçimlendirilmeden, olduğu gibi gösterilir.</summary>
    public bool RenderMarkdown { get => (bool)GetValue(RenderMarkdownProperty); set => SetValue(RenderMarkdownProperty, value); }

    /// <summary>Metin uzadıkça, kullanıcı en alttaysa en alta kaydırır.</summary>
    public bool AutoScroll { get => (bool)GetValue(AutoScrollProperty); set => SetValue(AutoScrollProperty, value); }

    private readonly DispatcherTimer _timer;
    private string _rendered = "";

    static MarkdownView()
    {
        FontSizeProperty.OverrideMetadata(typeof(MarkdownView),
            new FrameworkPropertyMetadata(SystemFonts.MessageFontSize, (d, _) => ((MarkdownView)d).RenderNow()));
    }

    public MarkdownView()
    {
        IsReadOnly = true;
        IsReadOnlyCaretVisible = false;
        IsDocumentEnabled = true; // bağlantılar tıklanabilsin
        IsUndoEnabled = false;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Document = NewDocument();
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = RenderInterval };
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            Render();
        };
    }

    private void OnMarkdownChanged()
    {
        var text = Markdown ?? "";
        // Yeni bir çalıştırma (metin temizlendi/kısaldı) veya akış dışı tek seferlik değişiklik: hemen çiz.
        if (text.Length == 0 || !text.StartsWith(_rendered, StringComparison.Ordinal) || _rendered.Length == 0)
        {
            RenderNow();
            return;
        }
        if (!_timer.IsEnabled) _timer.Start();
    }

    private void RenderNow()
    {
        // Stil uygulanırken (kurucu tamamlanmadan) FontSize değişebilir.
        if (_timer is null) return;
        _timer.Stop();
        Render();
    }

    private void Render()
    {
        var text = Markdown ?? "";
        var wasNearBottom = VerticalOffset + ViewportHeight >= ExtentHeight - 40;
        var offset = VerticalOffset;
        _rendered = text;

        var doc = NewDocument();
        try
        {
            if (RenderMarkdown) AddBlocks(doc.Blocks, MarkdownSupport.Parse(text));
            else AddPlainText(doc.Blocks, text);
        }
        catch (Exception ex)
        {
            // Biçimlendirme hiçbir zaman yanıtı göstermeye engel olmamalı.
            Logger.Log("Markdown çizilemedi", ex);
            doc.Blocks.Clear();
            AddPlainText(doc.Blocks, text);
        }
        Document = doc;

        // Belge değişince kaydırma konumu sıfırlanır: akışı takip ediyorsak en alta, değilse eski konuma dön.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (AutoScroll && (wasNearBottom || text.Length < 2)) ScrollToEnd();
            else ScrollToVerticalOffset(offset);
        });
    }

    private FlowDocument NewDocument()
    {
        var doc = new FlowDocument { PagePadding = new Thickness(0), TextAlignment = TextAlignment.Left };
        doc.SetBinding(FlowDocument.FontSizeProperty, new Binding(nameof(FontSize)) { Source = this });
        doc.SetBinding(FlowDocument.FontFamilyProperty, new Binding(nameof(FontFamily)) { Source = this });
        doc.SetBinding(FlowDocument.ForegroundProperty, new Binding(nameof(Foreground)) { Source = this });
        return doc;
    }

    private static void AddPlainText(BlockCollection target, string text)
    {
        var p = new Paragraph { Margin = new Thickness(0) };
        AddLines(p.Inlines, text);
        target.Add(p);
    }

    private static void AddLines(InlineCollection target, string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0) target.Add(new LineBreak());
            if (lines[i].Length > 0) target.Add(new Run(lines[i]));
        }
    }

    // ---------------- Bloklar ----------------

    private void AddBlocks(BlockCollection target, ContainerBlock container)
    {
        foreach (var block in container)
            if (ConvertBlock(block) is { } converted) target.Add(converted);

        // Son bloğun alt boşluğu gereksiz yere kaydırma çubuğu çıkarmasın.
        if (target.LastBlock is { } last) last.Margin = new Thickness(last.Margin.Left, last.Margin.Top, last.Margin.Right, 0);
    }

    private WpfBlock? ConvertBlock(MdBlock block) => block switch
    {
        HeadingBlock h => Heading(h),
        ParagraphBlock p => Paragraph(p.Inline),
        ListBlock l => ListOf(l),
        QuoteBlock q => Quote(q),
        CodeBlock c => Code(c), // FencedCodeBlock da bir CodeBlock'tur
        ThematicBreakBlock => Rule(),
        MdTable t => TableOf(t),
        LinkReferenceDefinitionGroup => null,
        LeafBlock leaf => leaf.Inline is not null ? Paragraph(leaf.Inline) : PlainLines(leaf),
        ContainerBlock c => SectionOf(c),
        _ => null,
    };

    private Paragraph Paragraph(ContainerInline? inlines)
    {
        var p = new Paragraph { Margin = new Thickness(0, 0, 0, FontSize * 0.6) };
        if (inlines is not null) AddInlines(p.Inlines, inlines);
        return p;
    }

    private Paragraph Heading(HeadingBlock h)
    {
        var scale = h.Level switch { 1 => 1.45, 2 => 1.3, 3 => 1.15, _ => 1.0 };
        var p = Paragraph(h.Inline);
        p.FontSize = FontSize * scale;
        p.FontWeight = FontWeights.SemiBold;
        p.Margin = new Thickness(0, FontSize * 0.5, 0, FontSize * 0.4);
        return p;
    }

    private WpfList ListOf(ListBlock l)
    {
        var list = new WpfList
        {
            MarkerStyle = l.IsOrdered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc,
            Margin = new Thickness(0, 0, 0, FontSize * 0.6),
            Padding = new Thickness(FontSize * 1.4, 0, 0, 0),
        };
        if (l.IsOrdered && int.TryParse(l.OrderedStart, out var start) && start > 0) list.StartIndex = start;
        // Görev listesi ("- [x] ...") ise madde işareti gösterme; kutucuk zaten işaret görevi görür.
        if (!l.IsOrdered && l.OfType<ListItemBlock>().All(IsTaskItem))
        {
            list.MarkerStyle = TextMarkerStyle.None;
            list.Padding = new Thickness(FontSize * 0.2, 0, 0, 0);
        }
        foreach (var item in l.OfType<ListItemBlock>())
        {
            var li = new ListItem();
            AddBlocks(li.Blocks, item);
            foreach (var b in li.Blocks.OfType<Paragraph>()) b.Margin = new Thickness(0, 0, 0, FontSize * 0.2);
            list.ListItems.Add(li);
        }
        return list;
    }

    private static bool IsTaskItem(ListItemBlock item) =>
        item.FirstOrDefault() is ParagraphBlock { Inline.FirstChild: TaskList };

    private Section Quote(QuoteBlock q)
    {
        var s = new Section
        {
            Margin = new Thickness(0, 0, 0, FontSize * 0.6),
            Padding = new Thickness(FontSize * 0.8, 0, 0, 0),
            BorderThickness = new Thickness(3, 0, 0, 0),
        };
        s.SetResourceReference(WpfBlock.BorderBrushProperty, "AccentBrush");
        s.SetResourceReference(TextElement.ForegroundProperty, "TextMutedBrush");
        AddBlocks(s.Blocks, q);
        return s;
    }

    private Paragraph Code(CodeBlock c)
    {
        var p = new Paragraph
        {
            FontFamily = CodeFont,
            FontSize = FontSize * 0.92,
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, FontSize * 0.6),
        };
        p.SetResourceReference(TextElement.BackgroundProperty, "SubtleBrush");
        var lines = c.Lines.Lines.Take(c.Lines.Count).Select(l => l.Slice.ToString());
        AddLines(p.Inlines, string.Join("\n", lines));
        return p;
    }

    private Paragraph PlainLines(LeafBlock leaf)
    {
        var p = Paragraph(null);
        AddLines(p.Inlines, string.Join("\n", leaf.Lines.Lines.Take(leaf.Lines.Count).Select(l => l.Slice.ToString())));
        return p;
    }

    private Paragraph Rule()
    {
        var p = new Paragraph { Margin = new Thickness(0, FontSize * 0.2, 0, FontSize * 0.8), BorderThickness = new Thickness(0, 0, 0, 1), FontSize = 1 };
        p.SetResourceReference(WpfBlock.BorderBrushProperty, "CardBorderBrush");
        return p;
    }

    private Section SectionOf(ContainerBlock c)
    {
        var s = new Section();
        AddBlocks(s.Blocks, c);
        return s;
    }

    private WpfTable TableOf(MdTable t)
    {
        var table = new WpfTable { CellSpacing = 0, Margin = new Thickness(0, 0, 0, FontSize * 0.6), BorderThickness = new Thickness(1, 1, 0, 0) };
        table.SetResourceReference(WpfBlock.BorderBrushProperty, "CardBorderBrush");
        var columns = Math.Max(1, t.ColumnDefinitions.Count);
        for (var i = 0; i < columns; i++) table.Columns.Add(new TableColumn());

        var group = new TableRowGroup();
        foreach (var row in t.OfType<MdTableRow>())
        {
            var tr = new WpfTableRow();
            if (row.IsHeader)
            {
                tr.FontWeight = FontWeights.SemiBold;
                tr.SetResourceReference(TextElement.BackgroundProperty, "SubtleBrush");
            }
            foreach (var cell in row.OfType<MdTableCell>())
            {
                var tc = new WpfTableCell { Padding = new Thickness(8, 4, 8, 4), BorderThickness = new Thickness(0, 0, 1, 1), ColumnSpan = Math.Max(1, cell.ColumnSpan) };
                tc.SetResourceReference(WpfTableCell.BorderBrushProperty, "CardBorderBrush");
                AddBlocks(tc.Blocks, cell);
                var align = cell.ColumnIndex >= 0 && cell.ColumnIndex < t.ColumnDefinitions.Count ? t.ColumnDefinitions[cell.ColumnIndex].Alignment : null;
                var textAlign = align switch
                {
                    TableColumnAlign.Center => TextAlignment.Center,
                    TableColumnAlign.Right => TextAlignment.Right,
                    _ => TextAlignment.Left,
                };
                foreach (var b in tc.Blocks) { b.Margin = new Thickness(0); b.TextAlignment = textAlign; }
                tr.Cells.Add(tc);
            }
            group.Rows.Add(tr);
        }
        table.RowGroups.Add(group);
        return table;
    }

    // ---------------- Satır içi öğeler ----------------

    private void AddInlines(InlineCollection target, ContainerInline container)
    {
        foreach (var inline in container)
            if (ConvertInline(inline) is { } converted) target.Add(converted);
    }

    private WpfInline? ConvertInline(MdInline inline)
    {
        switch (inline)
        {
            case LiteralInline lit:
                return new Run(lit.Content.ToString());
            case LineBreakInline:
                return new LineBreak();
            case CodeInline code:
            {
                var run = new Run(code.Content) { FontFamily = CodeFont };
                run.SetResourceReference(TextElement.BackgroundProperty, "SubtleBrush");
                return run;
            }
            case EmphasisInline em:
            {
                Span span = (em.DelimiterChar, em.DelimiterCount) switch
                {
                    ('~', _) => new Span { TextDecorations = TextDecorations.Strikethrough },
                    (_, >= 3) => new Bold(new Italic()),
                    (_, 2) => new Bold(),
                    _ => new Italic(),
                };
                var inner = span is Bold { Inlines.FirstInline: Italic it } ? it.Inlines : span.Inlines;
                AddInlines(inner, em);
                return span;
            }
            case LinkInline link:
                return Link(link.Url, link.Title, link);
            case AutolinkInline auto:
            {
                var url = auto.IsEmail && !auto.Url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ? "mailto:" + auto.Url : auto.Url;
                var span = Link(url, null, null);
                span.Inlines.Add(new Run(auto.Url));
                return span;
            }
            case TaskList task:
                return new Run(task.Checked ? "☑ " : "☐ ");
            case HtmlEntityInline entity:
                return new Run(entity.Transcoded.ToString());
            case HtmlInline html:
                return new Run(html.Tag);
            case ContainerInline c:
            {
                var span = new Span();
                AddInlines(span.Inlines, c);
                return span;
            }
            default:
                return new Run(inline.ToString());
        }
    }

    private Span Link(string? url, string? title, ContainerInline? content)
    {
        if (!MarkdownSupport.IsSafeUrl(url))
        {
            // Güvensiz veya boş bağlantı: yalnızca metni göster.
            var plain = new Span();
            if (content is not null) AddInlines(plain.Inlines, content);
            return plain;
        }
        var link = new Hyperlink { NavigateUri = new Uri(url!), ToolTip = string.IsNullOrEmpty(title) ? url : $"{title}\n{url}", Cursor = System.Windows.Input.Cursors.Hand };
        link.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
        link.RequestNavigate += (_, e) =>
        {
            Dialogs.OpenUrl(e.Uri.AbsoluteUri);
            e.Handled = true;
        };
        if (content is not null) AddInlines(link.Inlines, content);
        return link;
    }
}

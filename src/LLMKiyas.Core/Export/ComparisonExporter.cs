using System.Globalization;
using System.Net;
using System.Text;
using LLMKiyas.Core.Comparison;
using LLMKiyas.Core.Formatting;
using LLMKiyas.Core.Localization;

namespace LLMKiyas.Core.Export;

public enum ExportFormat
{
    Markdown,
    Html,
    Csv,
}

/// <summary>Karşılaştırmaları etkin arayüz dilinde Markdown, HTML ve CSV biçimlerine dönüştürür.</summary>
public static class ComparisonExporter
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string FileExtension(ExportFormat format) => format switch
    {
        ExportFormat.Markdown => ".md",
        ExportFormat.Html => ".html",
        _ => ".csv",
    };

    public static string FileFilter(ExportFormat format) => format switch
    {
        ExportFormat.Markdown => Loc.T("Export.FilterMarkdown"),
        ExportFormat.Html => Loc.T("Export.FilterHtml"),
        _ => Loc.T("Export.FilterCsv"),
    };

    public static string Export(IReadOnlyList<ComparisonRecord> records, ExportFormat format) => format switch
    {
        ExportFormat.Markdown => ToMarkdown(records),
        ExportFormat.Html => ToHtml(records),
        _ => ToCsv(records),
    };

    /// <summary>Dosyaya yazar. CSV için Excel'in Türkçe karakterleri doğru göstermesi adına UTF-8 BOM eklenir.</summary>
    public static void ExportToFile(IReadOnlyList<ComparisonRecord> records, ExportFormat format, string path)
    {
        var encoding = format == ExportFormat.Csv ? new UTF8Encoding(true) : new UTF8Encoding(false);
        File.WriteAllText(path, Export(records, format), encoding);
    }

    // ---------- Biçimlendirme yardımcıları ----------

    private static CultureInfo C => Loc.Culture;

    private static string DateText(DateTime date) => date.ToString(Loc.T("Format.DateTime"), C);

    public static string FormatMs(long? ms) => ms switch
    {
        null => "—",
        < 1000 => $"{ms} ms",
        _ => FormatSeconds(ms.Value / 1000.0, "0.00"),
    };

    /// <summary>Saniye değerini etkin dilin birimiyle yazar ("1,50 sn" / "1.50 s").</summary>
    public static string FormatSeconds(double seconds, string format = "0.0") =>
        Loc.T("Unit.Seconds", seconds.ToString(format, C));

    public static string FormatTokens(int? tokens, bool estimated) =>
        tokens is null ? "—" : (estimated ? "≈" : "") + tokens.Value.ToString("N0", C);

    public static string FormatTps(double? tps) => tps switch
    {
        null => "—",
        >= 100 => Loc.T("Unit.TokensPerSecond", tps.Value.ToString("0", C)),
        _ => Loc.T("Unit.TokensPerSecond", tps.Value.ToString("0.0", C)),
    };

    public static string FormatCost(decimal? cost) => cost switch
    {
        null => "—",
        0m => Loc.T("Cost.Free"),
        < 0.0001m => "< $" + 0.0001m.ToString("0.0000", C),
        _ => "$" + cost.Value.ToString("0.0000", C),
    };

    // ---------- Markdown ----------

    public static string ToMarkdown(IReadOnlyList<ComparisonRecord> records)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {Loc.T("Report.Title")}").AppendLine();
        sb.AppendLine($"_{Loc.T("Report.Generated", DateText(DateTime.Now), records.Count)}_").AppendLine();

        foreach (var rec in records)
        {
            sb.AppendLine($"## {Loc.T("Report.Comparison", DateText(rec.CreatedAt))}").AppendLine();
            sb.AppendLine($"**{Loc.T("Report.Temperature")}:** {rec.Temperature.ToString("0.0#", C)} · **{Loc.T("Report.MaxTokens")}:** {rec.MaxTokens}").AppendLine();
            if (!string.IsNullOrWhiteSpace(rec.SystemPrompt))
            {
                sb.AppendLine($"**{Loc.T("Report.SystemPrompt")}:**").AppendLine();
                AppendFenced(sb, rec.SystemPrompt);
            }
            sb.AppendLine("**Prompt:**").AppendLine();
            AppendFenced(sb, rec.Prompt);

            sb.AppendLine($"| # | {Loc.T("Report.ColProvider")} | Model | {Loc.T("Report.ColStatus")} | {Loc.T("Report.ColTtft")} | " +
                          $"{Loc.T("Report.ColTotal")} | {Loc.T("Report.ColInput")} | {Loc.T("Report.ColOutput")} | " +
                          $"{Loc.T("Report.ColSpeed")} | {Loc.T("Report.ColCost")} |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (var r in rec.Results)
            {
                sb.AppendLine($"| {r.Slot} | {EscapeCell(r.ProviderName)} | `{EscapeCell(r.Model)}` | {r.StatusText} | " +
                              $"{FormatMs(r.TtftMs)} | {FormatMs(r.TotalMs)} | {FormatTokens(r.InputTokens, r.TokensEstimated)} | " +
                              $"{FormatTokens(r.OutputTokens, r.TokensEstimated)} | {FormatTps(r.TokensPerSecond)} | {FormatCost(r.CostUsd)} |");
            }
            sb.AppendLine();

            foreach (var r in rec.Results)
            {
                sb.AppendLine($"### {r.Slot}. {r.ProviderName} — `{r.Model}`").AppendLine();
                if (!string.IsNullOrWhiteSpace(r.Error)) sb.AppendLine($"> ⚠️ {r.Error}").AppendLine();
                if (!string.IsNullOrWhiteSpace(r.Response)) sb.AppendLine(r.Response.Trim()).AppendLine();
            }
            sb.AppendLine("---").AppendLine();
        }
        return sb.ToString();
    }

    private static void AppendFenced(StringBuilder sb, string text)
    {
        // İçerikte ``` varsa daha uzun bir çit kullan.
        var fence = "```";
        while (text.Contains(fence, StringComparison.Ordinal)) fence += "`";
        sb.AppendLine(fence).AppendLine(text.Trim()).AppendLine(fence).AppendLine();
    }

    private static string EscapeCell(string s) => s.Replace("|", "\\|").ReplaceLineEndings(" ");

    // ---------- HTML ----------

    public static string ToHtml(IReadOnlyList<ComparisonRecord> records)
    {
        static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

        var sb = new StringBuilder();
        sb.AppendLine($$"""
            <!DOCTYPE html>
            <html lang="{{Loc.Code}}">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{E(Loc.T("Report.Title"))}}</title>
            <style>
              :root { color-scheme: light dark; --bg:#f6f7f9; --card:#fff; --text:#1d2129; --muted:#5f6673; --line:#dfe3ea; --accent:#3b6fe0; }
              @media (prefers-color-scheme: dark) { :root { --bg:#16181d; --card:#1f232a; --text:#e7e9ee; --muted:#9aa2b1; --line:#323843; --accent:#7aa2ff; } }
              * { box-sizing: border-box; }
              body { margin:0; padding:32px; background:var(--bg); color:var(--text); font:15px/1.55 "Segoe UI", system-ui, sans-serif; }
              h1 { margin:0 0 4px; font-size:26px; } .meta { color:var(--muted); margin-bottom:28px; }
              section.cmp { background:var(--card); border:1px solid var(--line); border-radius:12px; padding:22px; margin-bottom:28px; }
              h2 { margin:0 0 12px; font-size:19px; }
              .prompt { background:var(--bg); border:1px solid var(--line); border-radius:8px; padding:12px 14px; white-space:pre-wrap; margin:6px 0 14px; }
              .label { font-weight:600; color:var(--muted); font-size:13px; text-transform:uppercase; letter-spacing:.04em; }
              table { border-collapse:collapse; width:100%; margin:14px 0 18px; font-size:14px; }
              th, td { border-bottom:1px solid var(--line); padding:7px 9px; text-align:left; }
              th { color:var(--muted); font-weight:600; }
              .grid { display:grid; grid-template-columns:repeat(auto-fit, minmax(280px, 1fr)); gap:16px; }
              .resp { border:1px solid var(--line); border-top:4px solid var(--accent); border-radius:10px; padding:14px; min-width:0; }
              .resp:nth-child(2) { border-top-color:#9b59d0; } .resp:nth-child(3) { border-top-color:#1fa58c; }
              .resp h3 { margin:0 0 2px; font-size:16px; } .resp code.model { color:var(--muted); font-size:13px; }
              .md { margin-top:10px; overflow-wrap:anywhere; }
              .md > :first-child { margin-top:0; } .md > :last-child { margin-bottom:0; }
              .md p, .md ul, .md ol, .md blockquote, .md pre, .md table { margin:0 0 10px; }
              .md h1, .md h2, .md h3, .md h4, .md h5, .md h6 { margin:14px 0 6px; line-height:1.3; }
              .md h1 { font-size:20px; } .md h2 { font-size:18px; } .md h3 { font-size:16px; } .md h4, .md h5, .md h6 { font-size:15px; }
              .md ul, .md ol { padding-left:22px; } .md li { margin:2px 0; }
              .md code { font:13px/1.45 "Cascadia Mono", Consolas, monospace; background:var(--bg); border-radius:4px; padding:1px 4px; }
              .md pre { background:var(--bg); border:1px solid var(--line); border-radius:8px; padding:10px 12px; white-space:pre-wrap; }
              .md pre code { background:none; padding:0; }
              .md blockquote { border-left:3px solid var(--accent); padding-left:10px; color:var(--muted); }
              .md table { width:auto; } .md th, .md td { border:1px solid var(--line); }
              .md hr { border:0; border-top:1px solid var(--line); margin:12px 0; }
              .md a { color:var(--accent); }
              .err { color:#d64545; margin-top:8px; }
            </style>
            </head>
            <body>
            <h1>{{E(Loc.T("Report.Title"))}}</h1>
            """);
        sb.AppendLine($"<div class=\"meta\">{E(Loc.T("Report.Generated", DateText(DateTime.Now), records.Count))}</div>");

        foreach (var rec in records)
        {
            sb.AppendLine("<section class=\"cmp\">");
            sb.AppendLine($"<h2>{E(Loc.T("Report.Comparison", DateText(rec.CreatedAt)))}</h2>");
            sb.AppendLine($"<div class=\"meta\" style=\"margin-bottom:10px\">{E(Loc.T("Report.Temperature"))}: {rec.Temperature.ToString("0.0#", C)} · " +
                          $"{E(Loc.T("Report.MaxTokens"))}: {rec.MaxTokens}</div>");
            if (!string.IsNullOrWhiteSpace(rec.SystemPrompt))
                sb.AppendLine($"<div class=\"label\">{E(Loc.T("Report.SystemPrompt"))}</div><div class=\"prompt\">{E(rec.SystemPrompt)}</div>");
            sb.AppendLine($"<div class=\"label\">Prompt</div><div class=\"prompt\">{E(rec.Prompt)}</div>");

            sb.AppendLine("<table><tr><th>#</th>" + string.Concat(new[]
                {
                    Loc.T("Report.ColProvider"), "Model", Loc.T("Report.ColStatus"), Loc.T("Report.ColTtft"), Loc.T("Report.ColTotal"),
                    Loc.T("Report.ColInput"), Loc.T("Report.ColOutput"), Loc.T("Report.ColSpeed"), Loc.T("Report.ColCost"),
                }.Select(h => $"<th>{E(h)}</th>")) + "</tr>");
            foreach (var r in rec.Results)
            {
                sb.AppendLine($"<tr><td>{r.Slot}</td><td>{E(r.ProviderName)}</td><td><code>{E(r.Model)}</code></td><td>{E(r.StatusText)}</td>" +
                              $"<td>{FormatMs(r.TtftMs)}</td><td>{FormatMs(r.TotalMs)}</td><td>{FormatTokens(r.InputTokens, r.TokensEstimated)}</td>" +
                              $"<td>{FormatTokens(r.OutputTokens, r.TokensEstimated)}</td><td>{FormatTps(r.TokensPerSecond)}</td><td>{E(FormatCost(r.CostUsd))}</td></tr>");
            }
            sb.AppendLine("</table>");

            sb.AppendLine("<div class=\"grid\">");
            foreach (var r in rec.Results)
            {
                sb.AppendLine("<div class=\"resp\">");
                sb.AppendLine($"<h3>{r.Slot}. {E(r.ProviderName)}</h3><code class=\"model\">{E(r.Model)}</code>");
                if (!string.IsNullOrWhiteSpace(r.Error)) sb.AppendLine($"<div class=\"err\">⚠ {E(r.Error)}</div>");
                // Yanıt Markdown olarak biçimlendirilir; ham HTML etiketleri ve güvensiz bağlantılar etkisizleştirilir.
                if (!string.IsNullOrWhiteSpace(r.Response)) sb.AppendLine($"<div class=\"md\">{MarkdownSupport.ToHtml(r.Response.Trim())}</div>");
                sb.AppendLine("</div>");
            }
            sb.AppendLine("</div></section>");
        }
        sb.AppendLine("</body></html>");
        return sb.ToString();
    }

    // ---------- CSV ----------

    /// <summary>Etkin dilde CSV hücre ayracı.</summary>
    public static char CsvSeparator => Loc.Language == AppLanguage.English ? ',' : ';';

    /// <summary>
    /// Her satır bir model sonucudur. Ayraç, o dilde Excel'in beklediği karakterdir:
    /// Türkçede (ondalık virgül kullanıldığı için) noktalı virgül, İngilizcede virgül.
    /// </summary>
    public static string ToCsv(IReadOnlyList<ComparisonRecord> records)
    {
        var sep = CsvSeparator;
        var sb = new StringBuilder();
        string[] header =
        [
            "Csv.Date", "Csv.Prompt", "Csv.SystemPrompt", "Csv.Temperature", "Csv.MaxTokens", "Csv.Panel", "Csv.Provider",
            "Csv.Model", "Csv.Status", "Csv.Ttft", "Csv.Total", "Csv.InputTokens", "Csv.OutputTokens", "Csv.Estimated",
            "Csv.Speed", "Csv.Cost", "Csv.Error", "Csv.Response",
        ];
        header = header.Select(Loc.T).ToArray();
        sb.AppendLine(string.Join(sep, header.Select(Csv)));

        foreach (var rec in records)
        {
            foreach (var r in rec.Results)
            {
                string[] row =
                [
                    rec.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss", Inv),
                    rec.Prompt,
                    rec.SystemPrompt ?? "",
                    rec.Temperature.ToString("0.0#", C),
                    rec.MaxTokens.ToString(Inv),
                    r.Slot.ToString(Inv),
                    r.ProviderName,
                    r.Model,
                    r.StatusText,
                    r.TtftMs?.ToString(Inv) ?? "",
                    r.TotalMs.ToString(Inv),
                    r.InputTokens?.ToString(Inv) ?? "",
                    r.OutputTokens?.ToString(Inv) ?? "",
                    r.TokensEstimated ? Loc.T("Csv.Yes") : Loc.T("Csv.No"),
                    r.TokensPerSecond?.ToString("0.0", C) ?? "",
                    r.CostUsd?.ToString("0.######", C) ?? "",
                    r.Error ?? "",
                    r.Response,
                ];
                sb.AppendLine(string.Join(sep, row.Select(Csv)));
            }
        }
        return sb.ToString();

        static string Csv(string value)
        {
            var needsQuotes = value.IndexOfAny([';', '"', '\n', '\r', ',']) >= 0 || value.StartsWith(' ') || value.EndsWith(' ');
            // Excel'de formül enjeksiyonunu önle (=, +, -, @ ile başlayan hücreler).
            if (value.Length > 0 && "=+-@".Contains(value[0]) && !double.TryParse(value, NumberStyles.Any, C, out _))
            {
                value = "'" + value;
            }
            return needsQuotes ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
        }
    }
}

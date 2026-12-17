using LLMKiyas.Core.Localization;
using System.Globalization;
using LLMKiyas.Core.Comparison;
using Microsoft.Data.Sqlite;

namespace LLMKiyas.Core.History;

/// <summary>Geçmiş listesinde gösterilen özet satır.</summary>
public sealed record ComparisonSummary(long Id, DateTime CreatedAt, string Prompt, string Models)
{
    public string PromptPreview
    {
        get
        {
            var oneLine = Prompt.ReplaceLineEndings(" ").Trim();
            return oneLine.Length > 140 ? oneLine[..140] + "…" : oneLine;
        }
    }

    public string DateText => CreatedAt.ToString(Loc.T("Format.DateTime"), Loc.Culture);
}

/// <summary>Karşılaştırma geçmişini SQLite veritabanında saklar.</summary>
public sealed class HistoryRepository
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>
    /// Arama için harf katlama: Türkçe kurallarla küçük harfe çevirir (İ→i, I→ı), sonra ı→i yapar.
    /// Böylece hem "istanbul"→"İstanbul" hem de İngilizce "italy"→"Italy" eşleşir.
    /// </summary>
    internal static string? Fold(string? s) => s?.ToLower(Turkish).Replace('ı', 'i');
    private readonly string _connectionString;

    public HistoryRepository(string databasePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false, // dosya kilitli kalmasın (silme/yedekleme için)
        }.ToString();
        EnsureCreated();
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        // Türkçe karakterlerde (İ/ı, Ş/ş...) doğru çalışan büyük/küçük harf duyarsız arama için.
        connection.CreateFunction("tr_lower", (string? s) => Fold(s));
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    private void EnsureCreated()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Comparisons (
                Id           INTEGER PRIMARY KEY AUTOINCREMENT,
                CreatedAt    TEXT    NOT NULL,
                Prompt       TEXT    NOT NULL,
                SystemPrompt TEXT,
                Temperature  REAL    NOT NULL,
                MaxTokens    INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Results (
                Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                ComparisonId    INTEGER NOT NULL REFERENCES Comparisons(Id) ON DELETE CASCADE,
                Slot            INTEGER NOT NULL,
                ProviderId      TEXT    NOT NULL,
                ProviderName    TEXT    NOT NULL,
                Model           TEXT    NOT NULL,
                Status          INTEGER NOT NULL,
                Response        TEXT    NOT NULL,
                Error           TEXT,
                TtftMs          INTEGER,
                TotalMs         INTEGER NOT NULL,
                InputTokens     INTEGER,
                OutputTokens    INTEGER,
                TokensEstimated INTEGER NOT NULL,
                TokensPerSecond REAL,
                CostUsd         TEXT
            );
            CREATE INDEX IF NOT EXISTS IX_Results_ComparisonId ON Results(ComparisonId);
            CREATE INDEX IF NOT EXISTS IX_Comparisons_CreatedAt ON Comparisons(CreatedAt);
            """;
        cmd.ExecuteNonQuery();
    }

    public long Save(ComparisonRecord record)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();

        using (var cmd = c.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO Comparisons (CreatedAt, Prompt, SystemPrompt, Temperature, MaxTokens)
                VALUES ($createdAt, $prompt, $system, $temp, $max);
                SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("$createdAt", record.CreatedAt.ToString("o", CultureInfo.InvariantCulture));
            cmd.Parameters.AddWithValue("$prompt", record.Prompt);
            cmd.Parameters.AddWithValue("$system", (object?)record.SystemPrompt ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$temp", record.Temperature);
            cmd.Parameters.AddWithValue("$max", record.MaxTokens);
            record.Id = (long)cmd.ExecuteScalar()!;
        }

        foreach (var r in record.Results)
        {
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO Results (ComparisonId, Slot, ProviderId, ProviderName, Model, Status, Response, Error,
                                     TtftMs, TotalMs, InputTokens, OutputTokens, TokensEstimated, TokensPerSecond, CostUsd)
                VALUES ($cid, $slot, $pid, $pname, $model, $status, $response, $error,
                        $ttft, $total, $in, $out, $est, $tps, $cost);
                """;
            cmd.Parameters.AddWithValue("$cid", record.Id);
            cmd.Parameters.AddWithValue("$slot", r.Slot);
            cmd.Parameters.AddWithValue("$pid", r.ProviderId);
            cmd.Parameters.AddWithValue("$pname", r.ProviderName);
            cmd.Parameters.AddWithValue("$model", r.Model);
            cmd.Parameters.AddWithValue("$status", (int)r.Status);
            cmd.Parameters.AddWithValue("$response", r.Response);
            cmd.Parameters.AddWithValue("$error", (object?)r.Error ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$ttft", (object?)r.TtftMs ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$total", r.TotalMs);
            cmd.Parameters.AddWithValue("$in", (object?)r.InputTokens ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$out", (object?)r.OutputTokens ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$est", r.TokensEstimated ? 1 : 0);
            cmd.Parameters.AddWithValue("$tps", (object?)r.TokensPerSecond ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$cost", r.CostUsd is { } cost ? cost.ToString(CultureInfo.InvariantCulture) : DBNull.Value);
            cmd.ExecuteNonQuery();
        }

        tx.Commit();
        return record.Id;
    }

    /// <summary>Prompt, sistem promptu, model adı veya yanıt metninde arar (Türkçe büyük/küçük harf duyarsız).</summary>
    public IReadOnlyList<ComparisonSummary> Search(string? query, int limit = 500)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        var hasQuery = !string.IsNullOrWhiteSpace(query);
        const string where = """
            WHERE instr(tr_lower(c.Prompt), $q) > 0
               OR instr(tr_lower(coalesce(c.SystemPrompt, '')), $q) > 0
               OR EXISTS (SELECT 1 FROM Results r WHERE r.ComparisonId = c.Id
                          AND (instr(tr_lower(r.Model), $q) > 0
                            OR instr(tr_lower(r.ProviderName), $q) > 0
                            OR instr(tr_lower(r.Response), $q) > 0))
            """;
        cmd.CommandText =
            "SELECT c.Id, c.CreatedAt, c.Prompt, " +
            "(SELECT group_concat(Model, ' · ') FROM (SELECT Model FROM Results WHERE ComparisonId = c.Id ORDER BY Slot)) " +
            "FROM Comparisons c " + (hasQuery ? where : "") +
            " ORDER BY c.CreatedAt DESC, c.Id DESC LIMIT $limit;";
        if (hasQuery) cmd.Parameters.AddWithValue("$q", Fold(query!.Trim()));
        cmd.Parameters.AddWithValue("$limit", limit);

        var list = new List<ComparisonSummary>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new ComparisonSummary(
                reader.GetInt64(0),
                ParseDate(reader.GetString(1)),
                reader.GetString(2),
                reader.IsDBNull(3) ? "" : reader.GetString(3)));
        }
        return list;
    }

    public ComparisonRecord? Get(long id)
    {
        using var c = Open();
        ComparisonRecord? record = null;
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT Id, CreatedAt, Prompt, SystemPrompt, Temperature, MaxTokens FROM Comparisons WHERE Id = $id;";
            cmd.Parameters.AddWithValue("$id", id);
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                record = new ComparisonRecord
                {
                    Id = reader.GetInt64(0),
                    CreatedAt = ParseDate(reader.GetString(1)),
                    Prompt = reader.GetString(2),
                    SystemPrompt = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Temperature = reader.GetDouble(4),
                    MaxTokens = reader.GetInt32(5),
                };
            }
        }
        if (record is null) return null;

        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = """
                SELECT Slot, ProviderId, ProviderName, Model, Status, Response, Error, TtftMs, TotalMs,
                       InputTokens, OutputTokens, TokensEstimated, TokensPerSecond, CostUsd
                FROM Results WHERE ComparisonId = $id ORDER BY Slot;
                """;
            cmd.Parameters.AddWithValue("$id", id);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                record.Results.Add(new ResultRecord
                {
                    Slot = reader.GetInt32(0),
                    ProviderId = reader.GetString(1),
                    ProviderName = reader.GetString(2),
                    Model = reader.GetString(3),
                    Status = (RunStatus)reader.GetInt32(4),
                    Response = reader.GetString(5),
                    Error = reader.IsDBNull(6) ? null : reader.GetString(6),
                    TtftMs = reader.IsDBNull(7) ? null : reader.GetInt64(7),
                    TotalMs = reader.GetInt64(8),
                    InputTokens = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                    OutputTokens = reader.IsDBNull(10) ? null : reader.GetInt32(10),
                    TokensEstimated = reader.GetInt32(11) != 0,
                    TokensPerSecond = reader.IsDBNull(12) ? null : reader.GetDouble(12),
                    CostUsd = reader.IsDBNull(13) ? null : decimal.Parse(reader.GetString(13), CultureInfo.InvariantCulture),
                });
            }
        }
        return record;
    }

    public IReadOnlyList<ComparisonRecord> GetMany(IEnumerable<long> ids) =>
        ids.Select(Get).Where(r => r is not null).Select(r => r!).ToList();

    public void Delete(long id)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM Comparisons WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public void Clear()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM Results; DELETE FROM Comparisons; VACUUM;";
        cmd.ExecuteNonQuery();
    }

    public int Count()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Comparisons;";
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static DateTime ParseDate(string s) =>
        DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d : DateTime.MinValue;
}

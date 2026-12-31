using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace WoWTranslateControl.Core.Glossary;

/// <summary>一条术语映射：源语言术语 → 目标语言术语。</summary>
public sealed record GlossaryEntry(int Id, string From, string To);

/// <summary>
/// 术语表权威存储（控制台侧单一事实源，ADR-003）。
/// JSON 持久化到 glossary.json；任何增删改都会使 Version 自增，
/// 该版本号参与缓存 key，术语变更后旧译文自动失效。
/// 线程安全：代理请求线程与 UI 线程并发访问。
/// </summary>
public sealed class GlossaryStore
{
    private readonly object _sync = new();
    private readonly List<GlossaryEntry> _entries = new();
    private int _nextId = 1;
    private long _version = 1;
    private long _seedVersion;
    private readonly string _path;

    public GlossaryStore(string path) => _path = path;

    /// <summary>当前版本号，任何修改 +1。</summary>
    public long Version { get { lock (_sync) return _version; } }

    public int Count { get { lock (_sync) return _entries.Count; } }

    public List<GlossaryEntry> Snapshot()
    {
        lock (_sync) return new List<GlossaryEntry>(_entries);
    }

    public GlossaryEntry Add(string from, string to)
    {
        from = from.Trim();
        to = to.Trim();
        if (from.Length == 0 || to.Length == 0)
            throw new ArgumentException("Original e tradução do termo não podem ficar vazios");

        lock (_sync)
        {
            var dup = _entries.FirstOrDefault(e =>
                string.Equals(e.From, from, StringComparison.OrdinalIgnoreCase));
            if (dup != null) throw new InvalidOperationException($"Termo já existe: {dup.Id} {dup.From}");

            var entry = new GlossaryEntry(_nextId++, from, to);
            _entries.Add(entry);
            _version++;
            SaveNoLock();
            return entry;
        }
    }

    public void Update(int id, string from, string to)
    {
        from = from.Trim();
        to = to.Trim();
        if (from.Length == 0 || to.Length == 0)
            throw new ArgumentException("Original e tradução do termo não podem ficar vazios");

        lock (_sync)
        {
            var idx = _entries.FindIndex(e => e.Id == id);
            if (idx < 0) throw new InvalidOperationException($"Termo não existe: id={id}");
            _entries[idx] = _entries[idx] with { From = from, To = to };
            _version++;
            SaveNoLock();
        }
    }

    public bool Remove(int id)
    {
        lock (_sync)
        {
            var idx = _entries.FindIndex(e => e.Id == id);
            if (idx < 0) return false;
            _entries.RemoveAt(idx);
            _version++;
            SaveNoLock();
            return true;
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _entries.Clear();
            _version++;
            SaveNoLock();
        }
    }

    // ---------- 持久化 ----------

    private sealed class Dto
    {
        public long Version { get; set; } = 1;
        public int NextId { get; set; } = 1;
        public long SeedVersion { get; set; }
        public List<GlossaryEntry> Entries { get; set; } = new();
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static GlossaryStore Load(string path)
    {
        var store = new GlossaryStore(path);
        try
        {
            // pt-BR seed: on first run (no glossary.json yet) load
            // assets/glossary-ptbr.json next to it and persist it as the
            // user's glossary.json. An existing glossary.json is never
            // overwritten, so user edits/clears survive updates.
            var seedPath = Path.Combine(
                Path.GetDirectoryName(Path.GetFullPath(path)) ?? "",
                "assets", "glossary-ptbr.json");
            var loadPath = File.Exists(path) ? path
                : File.Exists(seedPath) ? seedPath : null;
            if (loadPath != null)
            {
                var dto = JsonSerializer.Deserialize<Dto>(File.ReadAllText(loadPath));
                if (dto != null)
                {
                    store._entries.AddRange(dto.Entries ?? new List<GlossaryEntry>());
                    store._version = Math.Max(1, dto.Version);
                    store._nextId = Math.Max(1, dto.NextId);
                    store._seedVersion = dto.SeedVersion;
                    if (loadPath == seedPath) store.SaveNoLock();
                }
            }
            // Mescla de seed novo: quem já tem glossary.json (o caso de quem
            // atualiza o programa) recebe só os termos que ainda não tem,
            // sem tocar edições nem ressuscitar termo apagado até o próximo
            // bump de SeedVersion. Version sobe para invalidar o cache.
            if (loadPath == path && File.Exists(seedPath))
            {
                var seed = JsonSerializer.Deserialize<Dto>(File.ReadAllText(seedPath));
                if (seed != null && seed.SeedVersion > store._seedVersion)
                {
                    var have = new HashSet<string>(
                        store._entries.Select(e => e.From),
                        StringComparer.OrdinalIgnoreCase);
                    var added = 0;
                    foreach (var e in seed.Entries ?? new List<GlossaryEntry>())
                    {
                        if (have.Contains(e.From)) continue;
                        store._entries.Add(new GlossaryEntry(store._nextId++, e.From, e.To));
                        have.Add(e.From);
                        added++;
                    }
                    store._seedVersion = seed.SeedVersion;
                    if (added > 0) store._version++;
                    store.SaveNoLock();
                }
            }
        }
        catch
        {
            // 术语表损坏时按空表启动，不让代理起不来
        }
        return store;
    }

    private void SaveNoLock()
    {
        try
        {
            var dto = new Dto
            {
                Version = _version,
                NextId = _nextId,
                SeedVersion = _seedVersion,
                Entries = new List<GlossaryEntry>(_entries),
            };
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(dto, JsonOpts), new UTF8Encoding(false));
            File.Move(tmp, _path, overwrite: true);
        }
        catch
        {
            // 保存失败不中断翻译服务
        }
    }

    public void Save()
    {
        lock (_sync) SaveNoLock();
    }

    // ---------- CSV 导入导出 ----------

    /// <summary>导入 CSV（每行：原文,译文；支持 UTF-8 BOM；跳过表头与空行）。</summary>
    public (int added, int skipped) ImportCsv(string path)
    {
        var added = 0;
        var skipped = 0;
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim().TrimStart('\uFEFF');
            if (line.Length == 0) continue;
            if ((line.StartsWith("Original", StringComparison.OrdinalIgnoreCase) && line.Contains("Tradução")) ||
                (line.StartsWith("\u539f\u6587", StringComparison.OrdinalIgnoreCase) && line.Contains("\u8bd1\u6587"))) continue; // pt-BR header, legacy ZH header also accepted
            var parts = line.Split(',');
            if (parts.Length < 2) { skipped++; continue; }
            var from = parts[0].Trim();
            var to = parts[1].Trim();
            if (from.Length == 0 || to.Length == 0) { skipped++; continue; }
            lock (_sync)
            {
                if (_entries.Any(e => string.Equals(e.From, from, StringComparison.OrdinalIgnoreCase)))
                {
                    skipped++;
                    continue;
                }
                _entries.Add(new GlossaryEntry(_nextId++, from, to));
                added++;
            }
        }
        if (added > 0)
        {
            lock (_sync)
            {
                _version++;
                SaveNoLock();
            }
        }
        return (added, skipped);
    }

    public void ExportCsv(string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Original,Tradução");
        foreach (var e in Snapshot())
            sb.Append(EscapeCsv(e.From)).Append(',').AppendLine(EscapeCsv(e.To));
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true)); // BOM 方便 Excel 打开
    }

    private static string EscapeCsv(string s) =>
        s.Contains(',') || s.Contains('"') || s.Contains('\n')
            ? "\"" + s.Replace("\"", "\"\"") + "\""
            : s;
}

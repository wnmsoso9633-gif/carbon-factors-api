using System.Reflection;
using System.Text.Json;

namespace CarbonFactors.Core;

/// <summary>
/// 내장 JSON(Data/factors.json)에서 읽은 읽기 전용 계수 카탈로그.
/// 불변 데이터라 싱글턴으로 공유해도 안전하다.
/// </summary>
public sealed class FactorCatalog
{
    private readonly Dictionary<string, Fuel> _fuels;
    private readonly Dictionary<string, GwpSet> _gwp;

    public string Version { get; }
    public IReadOnlyList<Source> Sources { get; }
    public IReadOnlyCollection<Fuel> Fuels => _fuels.Values;
    public IReadOnlyCollection<GwpSet> GwpSets => _gwp.Values;

    private FactorCatalog(string version, IReadOnlyList<Source> sources, IEnumerable<Fuel> fuels, IEnumerable<GwpSet> gwp)
    {
        Version = version;
        Sources = sources;
        _fuels = fuels.ToDictionary(f => f.Code, StringComparer.OrdinalIgnoreCase);
        _gwp = gwp.ToDictionary(g => g.Id, StringComparer.OrdinalIgnoreCase);
    }

    public static FactorCatalog LoadEmbedded()
    {
        var asm = typeof(FactorCatalog).Assembly;
        var name = asm.GetManifestResourceNames().Single(n => n.EndsWith("factors.json", StringComparison.Ordinal));
        using var stream = asm.GetManifestResourceStream(name)!;
        return Load(stream);
    }

    public static FactorCatalog Load(Stream json)
    {
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var doc = JsonSerializer.Deserialize<Document>(json, opts) ?? throw new InvalidDataException("Empty factor dataset.");
        var fuels = doc.Fuels ?? [];
        var dup = fuels.GroupBy(f => f.Code, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (dup is not null) throw new InvalidDataException($"Duplicate fuel code '{dup.Key}'.");
        foreach (var f in fuels)
            if (f.Ncv <= 0 || f.Co2 < 0 || f.Ch4 < 0 || f.N2o < 0)
                throw new InvalidDataException($"Invalid factor values for '{f.Code}'.");
        var gwp = (doc.Gwp ?? []).Select(kv => new GwpSet(kv.Key, kv.Value));
        return new FactorCatalog(doc.Version ?? "unknown", doc.Sources ?? [], fuels, gwp);
    }

    public Fuel GetFuel(string code) =>
        _fuels.TryGetValue(code?.Trim() ?? "", out var f) ? f : throw new FactorException($"Unknown fuel '{code}'.");

    public GwpSet GetGwp(string id) =>
        _gwp.TryGetValue(id?.Trim() ?? "", out var g) ? g : throw new FactorException($"Unknown GWP set '{id}'. Use one of: {string.Join(", ", _gwp.Keys)}.");

    /// <summary>코드·영문명·한글명 부분 일치 검색 (대소문자 무시), 카테고리 필터.</summary>
    public IEnumerable<Fuel> Search(string? q, string? category)
    {
        IEnumerable<Fuel> r = _fuels.Values;
        if (!string.IsNullOrWhiteSpace(category))
            r = r.Where(f => f.Category.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim();
            r = r.Where(f => f.Code.Contains(t, StringComparison.OrdinalIgnoreCase)
                          || f.Name.Contains(t, StringComparison.OrdinalIgnoreCase)
                          || f.NameKo.Contains(t, StringComparison.OrdinalIgnoreCase));
        }
        return r.OrderBy(f => f.Category).ThenBy(f => f.Code);
    }

    private sealed record Document(string? Version, List<Source>? Sources, List<Fuel>? Fuels, Dictionary<string, Dictionary<string, decimal>>? Gwp);
}

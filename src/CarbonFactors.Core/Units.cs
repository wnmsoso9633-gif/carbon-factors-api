namespace CarbonFactors.Core;

/// <summary>질량·에너지 단위 변환. 질량 기준 = kg, 에너지 기준 = GJ.</summary>
public static class Units
{
    private static readonly Dictionary<string, (UnitKind Kind, decimal ToBase)> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        // 질량 → kg
        ["g"] = (UnitKind.Mass, 0.001m),
        ["kg"] = (UnitKind.Mass, 1m),
        ["t"] = (UnitKind.Mass, 1000m),
        ["Gg"] = (UnitKind.Mass, 1_000_000m),
        ["lb"] = (UnitKind.Mass, 0.45359237m),
        // 에너지 → GJ
        ["MJ"] = (UnitKind.Energy, 0.001m),
        ["GJ"] = (UnitKind.Energy, 1m),
        ["TJ"] = (UnitKind.Energy, 1000m),
        ["kWh"] = (UnitKind.Energy, 0.0036m),
        ["MWh"] = (UnitKind.Energy, 3.6m),
        ["GWh"] = (UnitKind.Energy, 3600m),
        ["Gcal"] = (UnitKind.Energy, 4.1868m),
        ["toe"] = (UnitKind.Energy, 41.868m),
        ["MMBtu"] = (UnitKind.Energy, 1.055056m),
    };

    public static IReadOnlyCollection<string> All => Table.Keys;

    public static UnitKind KindOf(string unit) => Lookup(unit).Kind;

    public static decimal Convert(decimal value, string from, string to)
    {
        var f = Lookup(from);
        var t = Lookup(to);
        if (f.Kind != t.Kind)
            throw new FactorException($"Cannot convert {f.Kind} unit '{from}' to {t.Kind} unit '{to}'.");
        return value * f.ToBase / t.ToBase;
    }

    private static (UnitKind Kind, decimal ToBase) Lookup(string unit) =>
        Table.TryGetValue(unit?.Trim() ?? "", out var u)
            ? u
            : throw new FactorException($"Unknown unit '{unit}'. Supported: {string.Join(", ", Table.Keys)}.");
}

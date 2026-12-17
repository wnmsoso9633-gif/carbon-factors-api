namespace CarbonFactors.Core;

/// <summary>연료 1종의 IPCC 2006 기본값. NCV = TJ/Gg(= GJ/t), 배출계수 = kg/TJ.</summary>
public sealed record Fuel(
    string Code,
    string Name,
    string NameKo,
    string Category,
    decimal Ncv,
    decimal Co2,
    decimal Ch4,
    decimal N2o,
    bool Biogenic);

public sealed record Source(string Id, string Title, string? Tables, string Url);

/// <summary>100년 지구온난화지수 세트(AR4·AR5·AR6). 키는 기체 이름.</summary>
public sealed record GwpSet(string Id, IReadOnlyDictionary<string, decimal> Values)
{
    public decimal Of(string gas) =>
        Values.TryGetValue(gas, out var v) ? v : throw new FactorException($"GWP set {Id} has no value for '{gas}'.");
}

public enum UnitKind { Mass, Energy }

/// <summary>입력 오류(잘못된 코드·단위 등). API 에서 400 ProblemDetails 로 변환된다.</summary>
public sealed class FactorException(string message) : Exception(message);

public sealed record CombustionInput(string Fuel, decimal Amount, string Unit, string Gwp = "AR6");

public sealed record GasAmount(string Gas, decimal EmissionFactorKgPerTj, decimal Kg, decimal Gwp, decimal Co2eKg);

/// <summary>산정 결과. 모든 중간값과 사람이 읽을 수 있는 계산 과정(Trace)을 함께 돌려준다.</summary>
public sealed record CombustionResult(
    string Fuel,
    string GwpSet,
    decimal EnergyTj,
    IReadOnlyList<GasAmount> Gases,
    decimal TotalCo2eKg,
    decimal TotalCo2eTonnes,
    decimal BiogenicCo2Kg,
    IReadOnlyList<string> Trace);

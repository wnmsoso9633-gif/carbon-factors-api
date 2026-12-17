using System.Globalization;

namespace CarbonFactors.Core;

/// <summary>
/// 고정연소 배출량 (IPCC 2006 Tier 1):
///   에너지(TJ) = 연료량(Gg) × NCV(TJ/Gg)  — 에너지 단위로 입력하면 바로 TJ 로 변환
///   기체별 배출(kg) = 에너지(TJ) × 배출계수(kg/TJ)
///   CO2e(kg) = Σ 기체별 배출 × GWP   (바이오매스 CO2 는 별도 보고, CO2e 합계에서 제외)
/// 순수 함수: 같은 입력이면 언제나 같은 결과.
/// </summary>
public sealed class CombustionCalculator(FactorCatalog catalog)
{
    public const decimal MaxAmount = 1_000_000_000_000m;

    public CombustionResult Calculate(CombustionInput input)
    {
        if (input.Amount < 0) throw new FactorException("Amount must be zero or positive.");
        if (input.Amount > MaxAmount) throw new FactorException($"Amount must not exceed {MaxAmount:N0}.");

        var fuel = catalog.GetFuel(input.Fuel);
        var gwp = catalog.GetGwp(input.Gwp);
        var trace = new List<string>();
        var ci = CultureInfo.InvariantCulture;

        decimal energyTj;
        if (Units.KindOf(input.Unit) == UnitKind.Mass)
        {
            var gg = Units.Convert(input.Amount, input.Unit, "Gg");
            energyTj = gg * fuel.Ncv;
            trace.Add(string.Create(ci, $"energy = {input.Amount} {input.Unit} = {gg} Gg × NCV {fuel.Ncv} TJ/Gg = {energyTj} TJ"));
        }
        else
        {
            energyTj = Units.Convert(input.Amount, input.Unit, "TJ");
            trace.Add(string.Create(ci, $"energy = {input.Amount} {input.Unit} = {energyTj} TJ"));
        }

        var gases = new List<GasAmount>();
        decimal biogenic = 0;
        foreach (var (gas, ef) in new[] { ("CO2", fuel.Co2), ("CH4", fuel.Ch4), ("N2O", fuel.N2o) })
        {
            var kg = energyTj * ef;
            var g = gwp.Of(gas);
            var excluded = gas == "CO2" && fuel.Biogenic;
            var co2e = excluded ? 0 : kg * g;
            if (excluded) biogenic = kg;
            gases.Add(new GasAmount(gas, ef, Round(kg), g, Round(co2e)));
            var tail = excluded
                ? " (biogenic — reported separately, not in CO2e)"
                : string.Create(ci, $" → × GWP {g} = {Round(co2e)} kg CO2e");
            trace.Add(string.Create(ci, $"{gas} = {energyTj} TJ × {ef} kg/TJ = {Round(kg)} kg{tail}"));
        }

        var total = gases.Sum(x => x.Co2eKg);
        trace.Add(string.Create(ci, $"total = {Round(total)} kg CO2e = {Round(total / 1000m)} t CO2e ({gwp.Id})"));
        return new CombustionResult(fuel.Code, gwp.Id, Round(energyTj), gases, Round(total), Round(total / 1000m), Round(biogenic), trace);
    }

    private static decimal Round(decimal v) => Math.Round(v, 6, MidpointRounding.ToEven);
}

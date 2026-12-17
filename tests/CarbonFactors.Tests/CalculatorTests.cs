using CarbonFactors.Core;

namespace CarbonFactors.Tests;

/// <summary>손으로 계산한 기댓값(골든 값)과 비교한다. 식은 각 테스트 주석 참고.</summary>
public class CalculatorTests
{
    private static readonly FactorCatalog Catalog = FactorCatalog.LoadEmbedded();
    private readonly CombustionCalculator _calc = new(Catalog);

    [Fact]
    public void Diesel_1000t_AR6()
    {
        // 1000 t = 1 Gg → 1 × 43.0 = 43 TJ
        // CO2 43 × 74100 = 3,186,300 kg / CH4 43 × 3 = 129 kg / N2O 43 × 0.6 = 25.8 kg
        // CO2e = 3,186,300 + 129 × 29.8 + 25.8 × 273 = 3,197,187.6 kg
        var r = _calc.Calculate(new("gas-diesel-oil", 1000m, "t", "AR6"));
        Assert.Equal(43m, r.EnergyTj);
        Assert.Equal(3_186_300m, Gas(r, "CO2").Kg);
        Assert.Equal(129m, Gas(r, "CH4").Kg);
        Assert.Equal(25.8m, Gas(r, "N2O").Kg);
        Assert.Equal(3_197_187.6m, r.TotalCo2eKg);
        Assert.Equal(3_197.1876m, r.TotalCo2eTonnes);
    }

    [Fact]
    public void NaturalGas_100GJ_AR5_EnergyInput()
    {
        // 100 GJ = 0.1 TJ → CO2 5610 kg, CH4 0.1 kg, N2O 0.01 kg
        // CO2e = 5610 + 0.1 × 28 + 0.01 × 265 = 5615.45 kg
        var r = _calc.Calculate(new("natural-gas", 100m, "GJ", "AR5"));
        Assert.Equal(0.1m, r.EnergyTj);
        Assert.Equal(5615.45m, r.TotalCo2eKg);
    }

    [Fact]
    public void Wood_Biogenic_Co2_Is_Reported_Separately()
    {
        // 10 t = 0.01 Gg × 15.6 = 0.156 TJ
        // CO2 0.156 × 112000 = 17,472 kg (바이오매스 → CO2e 제외)
        // CH4 0.156 × 30 = 4.68 kg × 25 = 117 / N2O 0.156 × 4 = 0.624 kg × 298 = 185.952 → 302.952 kg CO2e
        var r = _calc.Calculate(new("wood", 10m, "t", "AR4"));
        Assert.Equal(17_472m, r.BiogenicCo2Kg);
        Assert.Equal(0m, Gas(r, "CO2").Co2eKg);
        Assert.Equal(302.952m, r.TotalCo2eKg);
    }

    [Theory]
    [InlineData("MWh", 1, 3.6)]
    [InlineData("toe", 1, 41.868)]
    [InlineData("kWh", 1000, 3.6)]
    public void Energy_Units_Give_Same_Result_As_Gj(string unit, double amount, double gj)
    {
        var a = _calc.Calculate(new("lpg", (decimal)amount, unit));
        var b = _calc.Calculate(new("lpg", (decimal)gj, "GJ"));
        Assert.Equal(b.TotalCo2eKg, a.TotalCo2eKg);
    }

    [Fact]
    public void Zero_Amount_Gives_Zero()
    {
        var r = _calc.Calculate(new("anthracite", 0m, "t"));
        Assert.Equal(0m, r.TotalCo2eKg);
    }

    [Fact]
    public void Same_Input_Same_Output()
    {
        var a = _calc.Calculate(new("bituminous-coal", 1234.5678m, "t", "AR6"));
        var b = _calc.Calculate(new("BITUMINOUS-COAL", 1234.5678m, "t", "ar6"));
        Assert.Equal(a.TotalCo2eKg, b.TotalCo2eKg);
        Assert.Equal(a.Trace, b.Trace);
    }

    [Fact]
    public void Trace_Explains_Every_Step()
    {
        var r = _calc.Calculate(new("gas-diesel-oil", 1000m, "t", "AR6"));
        Assert.Equal(5, r.Trace.Count); // energy, CO2, CH4, N2O, total
        Assert.Contains("NCV 43.0 TJ/Gg", r.Trace[0]);
        Assert.Contains("GWP 29.8", r.Trace[2]);
    }

    [Theory]
    [InlineData("no-such-fuel", 1, "t", "AR6", "Unknown fuel")]
    [InlineData("lpg", 1, "litre", "AR6", "Unknown unit")]
    [InlineData("lpg", 1, "t", "AR9", "Unknown GWP set")]
    [InlineData("lpg", -1, "t", "AR6", "zero or positive")]
    public void Invalid_Input_Throws_FactorException(string fuel, double amount, string unit, string gwp, string message)
    {
        var ex = Assert.Throws<FactorException>(() => _calc.Calculate(new(fuel, (decimal)amount, unit, gwp)));
        Assert.Contains(message, ex.Message);
    }

    private static GasAmount Gas(CombustionResult r, string gas) => r.Gases.Single(g => g.Gas == gas);
}

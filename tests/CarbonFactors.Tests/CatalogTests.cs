using System.Text;
using CarbonFactors.Core;

namespace CarbonFactors.Tests;

public class CatalogTests
{
    private static readonly FactorCatalog Catalog = FactorCatalog.LoadEmbedded();

    [Fact]
    public void Dataset_Loads_With_Sources_And_Three_Gwp_Sets()
    {
        Assert.Equal(20, Catalog.Fuels.Count);
        Assert.NotEmpty(Catalog.Sources);
        Assert.Equal(["AR4", "AR5", "AR6"], Catalog.GwpSets.Select(g => g.Id).Order());
    }

    [Theory]
    [InlineData("AR4", 25, 298)]
    [InlineData("AR5", 28, 265)]
    [InlineData("AR6", 29.8, 273)]
    public void Gwp_Values_Match_Ipcc(string set, double ch4, double n2o)
    {
        var g = Catalog.GetGwp(set);
        Assert.Equal(1m, g.Of("CO2"));
        Assert.Equal((decimal)ch4, g.Of("CH4"));
        Assert.Equal((decimal)n2o, g.Of("N2O"));
    }

    [Theory]
    [InlineData("AR4")]
    [InlineData("AR5")]
    [InlineData("AR6")]
    public void R410A_Is_The_50_50_Blend_Of_Hfc32_And_Hfc125(string set)
    {
        var g = Catalog.GetGwp(set);
        var blend = Math.Round((g.Of("HFC-32") + g.Of("HFC-125")) / 2m, 0, MidpointRounding.AwayFromZero);
        Assert.Equal(blend, g.Of("R-410A"));
    }

    [Fact]
    public void Every_Fuel_Has_Positive_Ncv_And_Known_Category()
    {
        string[] categories = ["liquid", "solid", "gas", "biomass", "waste"];
        Assert.All(Catalog.Fuels, f =>
        {
            Assert.True(f.Ncv > 0);
            Assert.True(f.Co2 > 0);
            Assert.Contains(f.Category, categories);
        });
    }

    [Theory]
    [InlineData("경유", null, "gas-diesel-oil")]
    [InlineData("DIESEL", null, "gas-diesel-oil")]
    [InlineData(null, "gas", "ethane")]
    public void Search_By_Name_Korean_Name_Or_Category(string? q, string? category, string expected)
    {
        Assert.Contains(Catalog.Search(q, category), f => f.Code == expected);
    }

    [Fact]
    public void Duplicate_Codes_Are_Rejected()
    {
        const string json = """{"version":"x","fuels":[{"code":"a","name":"A","nameKo":"A","category":"gas","ncv":1,"co2":1,"ch4":0,"n2o":0},{"code":"A","name":"A2","nameKo":"A2","category":"gas","ncv":1,"co2":1,"ch4":0,"n2o":0}],"gwp":{}}""";
        Assert.Throws<InvalidDataException>(() => FactorCatalog.Load(new MemoryStream(Encoding.UTF8.GetBytes(json))));
    }

    [Theory]
    [InlineData(1, "t", "kg", 1000)]
    [InlineData(1, "lb", "kg", 0.45359237)]
    [InlineData(1, "MWh", "GJ", 3.6)]
    [InlineData(1, "Gcal", "MJ", 4186.8)]
    [InlineData(3.6, "GJ", "MWh", 1)]
    public void Unit_Conversion(double value, string from, string to, double expected)
    {
        Assert.Equal((decimal)expected, Units.Convert((decimal)value, from, to));
    }

    [Fact]
    public void Mass_To_Energy_Conversion_Is_Rejected()
    {
        Assert.Throws<FactorException>(() => Units.Convert(1, "t", "GJ"));
    }
}

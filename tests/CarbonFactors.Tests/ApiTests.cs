using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CarbonFactors.Tests;

/// <summary>실제 ASP.NET Core 파이프라인(라우팅·검증·ProblemDetails·캐시·CORS)을 메모리에서 띄워 시험한다.</summary>
public class ApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _http = factory.CreateClient();

    [Fact]
    public async Task Health_Is_Ok()
    {
        var res = await _http.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task OpenApi_Document_Lists_All_Operations()
    {
        var doc = await _http.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var paths = doc.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Contains("/api/v1/fuels", paths);
        Assert.Contains("/api/v1/fuels/{code}", paths);
        Assert.Contains("/api/v1/calculate/combustion", paths);
        Assert.Contains("/api/v1/calculate/combustion/batch", paths);
    }

    [Fact]
    public async Task Search_Fuels_In_Korean()
    {
        var fuels = await _http.GetFromJsonAsync<JsonElement[]>("/api/v1/fuels?q=" + Uri.EscapeDataString("경유"));
        Assert.Single(fuels!);
        Assert.Equal("gas-diesel-oil", fuels![0].GetProperty("code").GetString());
    }

    [Fact]
    public async Task Unknown_Fuel_Is_404_ProblemDetails()
    {
        var res = await _http.GetAsync("/api/v1/fuels/plutonium");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Calculate_Returns_Result_With_Trace()
    {
        var res = await _http.PostAsJsonAsync("/api/v1/calculate/combustion", new { fuel = "gas-diesel-oil", amount = 1000, unit = "t", gwp = "AR6" });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3197.1876m, body.GetProperty("totalCo2eTonnes").GetDecimal());
        Assert.Equal(5, body.GetProperty("trace").GetArrayLength());
    }

    [Fact]
    public async Task Invalid_Unit_Is_400_ProblemDetails()
    {
        var res = await _http.PostAsJsonAsync("/api/v1/calculate/combustion", new { fuel = "lpg", amount = 1, unit = "litre" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("Unknown unit", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Malformed_Json_Is_400()
    {
        var res = await _http.PostAsync("/api/v1/calculate/combustion", new StringContent("{not json", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Batch_Sums_Items()
    {
        var res = await _http.PostAsJsonAsync("/api/v1/calculate/combustion/batch", new object[]
        {
            new { fuel = "gas-diesel-oil", amount = 1000, unit = "t", gwp = "AR6" },
            new { fuel = "natural-gas", amount = 100, unit = "GJ", gwp = "AR6" },
        });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        var items = body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("totalCo2eTonnes").GetDecimal()).ToArray();
        Assert.Equal(items.Sum(), body.GetProperty("totalCo2eTonnes").GetDecimal());
    }

    [Fact]
    public async Task Empty_Batch_Is_400()
    {
        var res = await _http.PostAsJsonAsync("/api/v1/calculate/combustion/batch", Array.Empty<object>());
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Unit_Convert_Endpoint()
    {
        var body = await _http.GetFromJsonAsync<JsonElement>("/api/v1/units/convert?value=1&from=toe&to=GJ");
        Assert.Equal(41.868m, body.GetProperty("result").GetDecimal());
    }

    [Fact]
    public async Task Cors_Allows_Portfolio_Origin_Only()
    {
        var ok = new HttpRequestMessage(HttpMethod.Get, "/api/v1/meta");
        ok.Headers.Add("Origin", "https://wnmsoso9633-gif.github.io");
        var res = await _http.SendAsync(ok);
        Assert.Equal("https://wnmsoso9633-gif.github.io", res.Headers.GetValues("Access-Control-Allow-Origin").Single());

        var bad = new HttpRequestMessage(HttpMethod.Get, "/api/v1/meta");
        bad.Headers.Add("Origin", "https://evil.example");
        var res2 = await _http.SendAsync(bad);
        Assert.False(res2.Headers.Contains("Access-Control-Allow-Origin"));
    }
}

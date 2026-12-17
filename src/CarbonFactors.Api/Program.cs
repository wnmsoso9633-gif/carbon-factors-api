using System.Threading.RateLimiting;
using CarbonFactors.Api;
using CarbonFactors.Core;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(FactorCatalog.LoadEmbedded());
builder.Services.AddSingleton<CombustionCalculator>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<FactorExceptionHandler>();
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((doc, _, _) =>
{
    doc.Info.Title = "Carbon Factors API";
    doc.Info.Version = "v1";
    doc.Info.Description = "IPCC 2006 기본 배출계수·GWP 조회와 고정연소 배출량 산정 API. 모든 산정 결과에 계산 과정(trace)을 함께 돌려줍니다.";
    return Task.CompletedTask;
}));
builder.Services.AddOutputCache(o => o.AddBasePolicy(p => p.Expire(TimeSpan.FromMinutes(10))));
builder.Services.AddHealthChecks();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
    .WithMethods("GET", "POST").AllowAnyHeader()));
// IP 당 분당 120회 (산정 POST 는 별도로 분당 60회)
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
    o.AddFixedWindowLimiter("calc", l => { l.PermitLimit = 60; l.Window = TimeSpan.FromMinutes(1); });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseRateLimiter();
app.UseOutputCache();

app.MapOpenApi();
app.MapScalarApiReference("/docs", o => o.WithTitle("Carbon Factors API"));
app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Redirect("/docs")).ExcludeFromDescription();

var api = app.MapGroup("/api/v1");

api.MapGet("/meta", (FactorCatalog c) => new MetaResponse(c.Version, c.Sources, c.Fuels.Count, c.GwpSets.Select(g => g.Id).Order().ToArray(), Units.All.ToArray()))
   .WithName("GetMeta").WithSummary("데이터셋 버전·출처·지원 단위").CacheOutput();

api.MapGet("/fuels", (FactorCatalog c, string? q, string? category) => c.Search(q, category).ToArray())
   .WithName("SearchFuels").WithSummary("연료 검색 (코드·영문·한글명 부분 일치, 카테고리: liquid·solid·gas·biomass·waste)")
   .CacheOutput(p => p.SetVaryByQuery("q", "category"));

api.MapGet("/fuels/{code}", Results<Ok<Fuel>, ProblemHttpResult> (FactorCatalog c, string code) =>
       c.Fuels.FirstOrDefault(f => f.Code.Equals(code, StringComparison.OrdinalIgnoreCase)) is { } f
           ? TypedResults.Ok(f)
           : TypedResults.Problem(statusCode: 404, title: "Fuel not found", detail: $"Unknown fuel '{code}'."))
   .WithName("GetFuel").WithSummary("연료 1종의 NCV(TJ/Gg)와 CO2·CH4·N2O 배출계수(kg/TJ)").CacheOutput();

api.MapGet("/gwp/{set}", (FactorCatalog c, string set) => c.GetGwp(set))
   .WithName("GetGwp").WithSummary("GWP 세트 (AR4·AR5·AR6, 100년 기준)").CacheOutput();

api.MapGet("/units/convert", (decimal value, string from, string to) =>
       new ConversionResponse(value, from, Units.Convert(value, from, to), to))
   .WithName("ConvertUnit").WithSummary("질량(g·kg·t·Gg·lb) / 에너지(MJ·GJ·TJ·kWh·MWh·GWh·Gcal·toe·MMBtu) 단위 변환");

api.MapPost("/calculate/combustion", (CombustionCalculator calc, CombustionInput input) => calc.Calculate(input))
   .WithName("CalculateCombustion")
   .WithSummary("고정연소 배출량 산정 (IPCC 2006 Tier 1)")
   .WithDescription("연료량(질량 또는 에너지 단위)으로 CO2·CH4·N2O와 CO2e를 계산합니다. 바이오매스 CO2는 CO2e 합계에서 제외하고 별도로 보고합니다.")
   .RequireRateLimiting("calc");

api.MapPost("/calculate/combustion/batch", (CombustionCalculator calc, CombustionInput[] inputs) =>
       inputs.Length is 0 or > 100
           ? throw new FactorException("Batch must contain 1–100 items.")
           : new BatchResponse(inputs.Select(calc.Calculate).ToArray()))
   .WithName("CalculateCombustionBatch").WithSummary("여러 연료를 한 번에 산정 (최대 100건) — 합계 포함")
   .RequireRateLimiting("calc");

app.Run();

public partial class Program;

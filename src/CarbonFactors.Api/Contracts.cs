using CarbonFactors.Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CarbonFactors.Api;

public sealed record MetaResponse(string Version, IReadOnlyList<Source> Sources, int FuelCount, string[] GwpSets, string[] Units);

public sealed record ConversionResponse(decimal Value, string From, decimal Result, string To);

public sealed record BatchResponse(IReadOnlyList<CombustionResult> Items)
{
    public decimal TotalCo2eTonnes => Items.Sum(i => i.TotalCo2eTonnes);
}

/// <summary>잘못된 연료 코드·단위·GWP 세트 등 입력 오류를 400 ProblemDetails 로 바꾼다.</summary>
internal sealed class FactorExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        if (ex is not FactorException && ex is not BadHttpRequestException) return false;
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = ctx,
            ProblemDetails = new ProblemDetails
            {
                Status = 400,
                Title = "Invalid request",
                Detail = ex is FactorException ? ex.Message : "Request body or parameters are malformed.",
            },
        });
    }
}

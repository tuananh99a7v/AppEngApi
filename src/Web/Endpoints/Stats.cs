using AppEng.Application.Stats;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace AppEng.Web.Endpoints;

public class Stats : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();

        groupBuilder.MapGet(GetStatsSummary, "summary");
        groupBuilder.MapGet(GetDailyStats, "daily");
    }

    [EndpointSummary("Progress summary")]
    [EndpointDescription("Word counts by learning status, today's workload and streaks.")]
    public static async Task<Ok<StatsSummaryDto>> GetStatsSummary(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetStatsSummaryQuery()));

    [EndpointSummary("Daily stats")]
    [EndpointDescription("Per study day: reviews, correct answers, new cards studied, words added. Defaults to the last 30 days.")]
    public static async Task<Ok<IReadOnlyList<DailyStatDto>>> GetDailyStats(ISender sender, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to)
        => TypedResults.Ok(await sender.Send(new GetDailyStatsQuery(from, to)));
}

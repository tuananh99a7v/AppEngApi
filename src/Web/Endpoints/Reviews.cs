using AppEng.Application.Reviews;
using AppEng.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace AppEng.Web.Endpoints;

public class Reviews : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();

        groupBuilder.MapGet(GetReviewQueue, "queue");
        groupBuilder.MapPost(SubmitReview);
    }

    [EndpointSummary("Today's review queue")]
    [EndpointDescription("Due cards first (oldest due first), then new cards within the daily limit. mode=choice adds 4 options per card. nextIntervals are minutes.")]
    public static async Task<Ok<ReviewQueueDto>> GetReviewQueue(ISender sender, [FromQuery] int? limit, [FromQuery] string? mode)
        => TypedResults.Ok(await sender.Send(new GetReviewQueueQuery(limit ?? 20, QueryEnum.Parse<ReviewMode>(mode, nameof(mode)) ?? ReviewMode.Flashcard)));

    [EndpointSummary("Submit a review")]
    [EndpointDescription("Schedules the card with SM-2 and logs the review. Idempotent by clientReviewId.")]
    public static async Task<Ok<ReviewResultDto>> SubmitReview(ISender sender, SubmitReviewCommand command)
        => TypedResults.Ok(await sender.Send(command));
}

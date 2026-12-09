using AppEng.Application.Settings;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AppEng.Web.Endpoints;

public class Settings : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();

        groupBuilder.MapGet(GetSettings);
        groupBuilder.MapPut(UpdateSettings, "");
    }

    [EndpointSummary("Learning settings")]
    public static async Task<Ok<SettingsDto>> GetSettings(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetSettingsQuery()));

    [EndpointSummary("Update learning settings")]
    [EndpointDescription("Time zone (IANA), study day start hour, new cards per day, max reviews per day, reminder time.")]
    public static async Task<Ok<SettingsDto>> UpdateSettings(ISender sender, UpdateSettingsCommand command)
        => TypedResults.Ok(await sender.Send(command));
}

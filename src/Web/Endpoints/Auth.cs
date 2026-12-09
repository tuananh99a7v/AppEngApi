using AppEng.Application.Auth.Commands.Login;
using AppEng.Application.Auth.Commands.Logout;
using AppEng.Application.Auth.Commands.LogoutAll;
using AppEng.Application.Auth.Commands.RefreshToken;
using AppEng.Application.Auth.Commands.Register;
using AppEng.Application.Auth.Queries.GetCurrentUser;
using AppEng.Application.Common.Models;
using AppEng.Application.UserManagement;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AppEng.Web.Endpoints;

public class Auth : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapPost(Register, "register").AllowAnonymous();
        groupBuilder.MapPost(Login, "login").AllowAnonymous();
        groupBuilder.MapPost(Refresh, "refresh").AllowAnonymous();
        groupBuilder.MapPost(Logout, "logout").RequireAuthorization();
        groupBuilder.MapPost(LogoutAll, "logout-all").RequireAuthorization();
        groupBuilder.MapGet(Me, "me").RequireAuthorization();
    }

    [EndpointSummary("Register")]
    [EndpointDescription("Creates an account with the default Learner role and returns tokens.")]
    public static async Task<Ok<AuthTokens>> Register(ISender sender, RegisterCommand command)
        => TypedResults.Ok(await sender.Send(command));

    [EndpointSummary("Log in")]
    [EndpointDescription("Returns a JWT access token and a refresh token. Send the access token as 'Authorization: Bearer <token>'.")]
    public static async Task<Ok<AuthTokens>> Login(ISender sender, LoginCommand command)
        => TypedResults.Ok(await sender.Send(command));

    [EndpointSummary("Refresh tokens")]
    [EndpointDescription("Exchanges a refresh token for a new token pair. The old refresh token is revoked; reusing it revokes the whole session.")]
    public static async Task<Ok<AuthTokens>> Refresh(ISender sender, RefreshTokenCommand command)
        => TypedResults.Ok(await sender.Send(command));

    [EndpointSummary("Log out")]
    [EndpointDescription("Revokes the session of the given refresh token (this device).")]
    public static async Task<NoContent> Logout(ISender sender, LogoutCommand command)
    {
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Log out everywhere")]
    [EndpointDescription("Revokes all refresh tokens of the current user.")]
    public static async Task<NoContent> LogoutAll(ISender sender)
    {
        await sender.Send(new LogoutAllCommand());
        return TypedResults.NoContent();
    }

    [EndpointSummary("Current user")]
    [EndpointDescription("Returns the current user with roles and effective permissions.")]
    public static async Task<Ok<CurrentUserDto>> Me(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetCurrentUserQuery()));
}

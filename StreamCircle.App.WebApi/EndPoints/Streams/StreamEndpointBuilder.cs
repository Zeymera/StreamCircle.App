using Microsoft.AspNetCore.Mvc;

namespace StreamCircle.App.WebApi.EndPoints.Auths;

internal static class StreamEndpointBuilder
{
    //public static void MapStreamEndPoints(this IEndpointRouteBuilder endpoints)
    //{
    //    //var routeGroup = endpoints.MapGroup("");

    //    // endpoints.MapGet("/streams/{eventName}", ([FromServices] IStreamService streamService) =>
    //    // {
    //    // })
    //    // .WithName("GetImagesByEventName")
    //    // .WithTags("Streams")
    //    // .RequireAuthorization();

    //    // endpoints.MapGet(pattern: "/streams/{emailAddress}", ([FromRoute] string emailAddress) =>
    //    // {
    //    // })
    //    // .WithName("GetUserByEmail")
    //    // .WithTags("Streams")
    //    // .RequireAuthorization();

    //    // endpoints.MapPost(pattern: "/streams", ([FromServices] IStreamService streamService) =>
    //    // {
    //    // })
    //    // .WithName("CreateStream")
    //    // .WithTags("Streams")
    //    // .RequireAuthorization();

    //    // _=endpoints.MapDelete(pattern: "/streams/{id:guid}", ([FromRoute] Guid id,
    //    //     [FromServices] IStreamService userService) =>
    //    // {
    //    // })
    //    // .WithName("DeleteStream")
    //    // .WithTags("Streams")
    //    // .RequireAuthorization();

    //    // endpoints.MapPut(pattern: "/users/{id:guid}", ([FromRoute] Guid id,
    //    //    [FromServices] IStreamService streamService) =>
    //    // {
    //    // }).WithName("UpdateStreamMeta")
    //    //.WithTags("Streams")
    //    //.RequireAuthorization();
    //}
}
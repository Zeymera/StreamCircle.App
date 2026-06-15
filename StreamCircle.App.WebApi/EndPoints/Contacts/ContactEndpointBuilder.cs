using Microsoft.AspNetCore.Http.HttpResults;
using StreamCircle.App.Contracts.Common;
using StreamCircle.App.Contracts.Contacts;
using StreamCircle.App.WebApi.Extensions;
using StreamCircle.App.WebApi.Services.Abstractions;
using static StreamCircle.App.WebApi.Extensions.ApiResultExtensions;

namespace StreamCircle.App.WebApi.EndPoints.Contacts;

internal static class ContactEndpointBuilder
{
    public static void MapContactEndPoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/contact", Submit)
            .WithName("SubmitContact")
            .AllowAnonymous()
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest);
    }

    private static async Task<Results<NoContent, BadRequest<ApiResponse<object?>>>> Submit(
        ContactFormRequest request,
        IEmailService emailService,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Contact");

        // Lightweight validation — the form already validated client-side; here we
        // just defend the support inbox against empty / oversized submissions.
        if (string.IsNullOrWhiteSpace(request.FirstName)
            || string.IsNullOrWhiteSpace(request.LastName)
            || string.IsNullOrWhiteSpace(request.Email)
            || string.IsNullOrWhiteSpace(request.Topic)
            || string.IsNullOrWhiteSpace(request.Message))
        {
            logger.LogWarning("Contact: rejected — missing required field.");
            return ApiBadRequest("missing_required_field", "Missing required field.");
        }

        if (request.Message.Length > 5000 || request.Topic.Length > 200)
        {
            logger.LogWarning("Contact: rejected — payload too large.");
            return ApiBadRequest("message_too_long", "Message or topic too long.");
        }

        await emailService.SendContactFormAsync(
            request.FirstName, request.LastName, request.Email,
            request.Topic, request.Message, ct);

        logger.LogInformation("Contact: queued for {Email} (topic={Topic}).", request.Email.MaskEmail(), request.Topic);
        return TypedResults.NoContent();
    }
}

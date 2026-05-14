using Microsoft.AspNetCore.Mvc;
using StreamCircle.App.Contracts.QrGenerators;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.EndPoints.QrCodeGenerators;


internal static class QrCodeGeneratorEndpointBuilder
{
    public static void MapQrCodeGeneratorEndPoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost(pattern: "/qr", async ([FromBody] QrCodeRequest qrCodeRequest,
            [FromServices] IUrlShorterService urlShorterService,
            [FromServices] IQrCodeGeneratorService qrCodeGeneratorService) =>
        {
            var shortUrl = await urlShorterService.ShortenUrlAsync(qrCodeRequest.Id);
            var qrResult = qrCodeGeneratorService.GenerateQrCode(shortUrl.OriginalString);
            return TypedResults.Created(shortUrl, qrResult);
        })
       .WithName("qr")
       .WithTags("QrCodegenerator")
       .RequireAuthorization();
}
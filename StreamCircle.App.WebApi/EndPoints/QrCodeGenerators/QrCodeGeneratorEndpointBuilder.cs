using Microsoft.AspNetCore.Mvc;
using StreamCircle.App.Application.Abstractions;
using StreamCircle.App.Contracts.Common;
using StreamCircle.App.Contracts.QrGenerators;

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
            return new ApiResponse<string>().SuccessResult(qrResult);
        })
       .WithName("qr")
       .WithTags("QrCodegenerator")
       .RequireAuthorization();
}
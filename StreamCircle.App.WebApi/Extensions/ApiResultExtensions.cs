using Microsoft.AspNetCore.Http.HttpResults;
using StreamCircle.App.Contracts.Common;

namespace StreamCircle.App.WebApi.Extensions;

internal static class ApiResultExtensions
{
    public static BadRequest<ApiResponse<object?>> ApiBadRequest(
        string code, string description, Dictionary<string, string>? @params = null) =>
        TypedResults.BadRequest(ApiResponse.Error<object?>(StatusCodes.Status400BadRequest, code, description, @params));

    public static Conflict<ApiResponse<object?>> ApiConflict(
        string code, string description, Dictionary<string, string>? @params = null) =>
        TypedResults.Conflict(ApiResponse.Error<object?>(StatusCodes.Status409Conflict, code, description, @params));

    public static JsonHttpResult<ApiResponse<object?>> ApiProblem(int statusCode, string code, string description) =>
        TypedResults.Json(ApiResponse.Error<object?>(statusCode, code, description), statusCode: statusCode);

    public static Ok<ApiResponse<T>> ApiOk<T>(T? data, int statusCode = StatusCodes.Status200OK) =>
        TypedResults.Ok(ApiResponse.Ok(statusCode, data));

    public static Created<ApiResponse<T>> ApiCreated<T>(string? uri, T data) =>
        TypedResults.Created(uri, ApiResponse.Ok(StatusCodes.Status201Created, data));

    public static NotFound<ApiResponse<object?>> ApiNotFound(string code, string description) =>
        TypedResults.NotFound(ApiResponse.Error<object?>(StatusCodes.Status404NotFound, code, description));

    public static JsonHttpResult<ApiResponse<object?>> ApiUnauthorized(string code, string description) =>
        TypedResults.Json(ApiResponse.Error<object?>(StatusCodes.Status401Unauthorized, code, description), statusCode: StatusCodes.Status401Unauthorized);

    public static JsonHttpResult<ApiResponse<object?>> ApiForbidden(string code, string description) =>
        TypedResults.Json(ApiResponse.Error<object?>(StatusCodes.Status403Forbidden, code, description), statusCode: StatusCodes.Status403Forbidden);

    public static JsonHttpResult<ApiResponse<object?>> ApiValidationProblem(IDictionary<string, string[]> errors) =>
        TypedResults.Json(
            ApiResponse.Error<object?>(StatusCodes.Status400BadRequest, "validation_failed", "One or more validation errors occurred.")
                with { ValidationErrors = new Dictionary<string, string[]>(errors) },
            statusCode: StatusCodes.Status400BadRequest);
}

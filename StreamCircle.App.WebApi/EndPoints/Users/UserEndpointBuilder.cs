using Microsoft.AspNetCore.Mvc;
using StreamCircle.App.Application.Abstractions;
using StreamCircle.App.Contracts.Common;
using StreamCircle.App.Contracts.Users;
using StreamCircle.App.Contracts.Users.Requests;
using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.WebApi.EndPoints.Auths;

internal static class UserEndpointBuilder
{
    public static void MapUserEndPoints(this IEndpointRouteBuilder endpoints)
    {
        var routeGroup = endpoints.MapGroup("");

        endpoints.MapGet("/users/", async ([FromServices] IUserService userService) =>
        {
            var users = await userService.GetPagedUsersAsync();
            if (users is null || !users.Items.Any())
            {
                return new ApiResponse<List<UserResponse>>().Failure("No users found");
            }
            var userResponses = users.Items.Select(u => ConvertToUserResponse(u)).ToList();
            return new ApiResponse<List<UserResponse>>().SuccessResult(userResponses);
        })
        .WithName("GetUsers")
        .WithTags("Users")
        .RequireAuthorization();

        endpoints.MapGet(pattern: "/users/{id:guid}", async ([FromRoute] Guid id, [FromServices] IUserService userService) =>
        {
            var user = await userService.GetByKeyAsync(id);
            if (user is null)
            {
                return new ApiResponse<UserResponse>().Failure("The Requested user not found", 404, "NotFound");
            }
            return new ApiResponse<UserResponse>().SuccessResult(ConvertToUserResponse(user));
        })
         .WithName("GetUserById")
        .WithTags("Users")
        .RequireAuthorization();

        endpoints.MapGet(pattern: "/users/{emailAddress}", async ([FromRoute] string emailAddress, [FromServices] IUserService userService) =>
        {
            var user = await userService.GetUserByEmailAsync(emailAddress);
            if (user is null)
            {
                return new ApiResponse<UserResponse>().Failure("The Requested user not found", 404, "NotFound");
            }
            return new ApiResponse<UserResponse>().SuccessResult(ConvertToUserResponse(user));
        })
        .WithName("GetUserByEmail")
        .WithTags("Users")
        .RequireAuthorization();

        endpoints.MapPost(pattern: "/users", async ([FromBody] RegisterRequest registerRequest,
            [FromServices] IUserService userService) =>
        {
            var user = await userService.GetUserByEmailAsync(registerRequest.EmailAddress);
            if (user is not null)
            {
                return new ApiResponse<UserResponse>().Failure("A user with the provided email address or username already exists.", 409, "UserAlreadyRegistered",
                    [
                        "This email address is already registered.",
                    ]);
            }
            var newUser = ConvertToUser(registerRequest);

            if (!await userService.SaveAsync(newUser))
            {
                return new ApiResponse<UserResponse>().Failure("Failed to create user", 500, "InternalServerError");
            }
            return new ApiResponse<UserResponse>().SuccessResult(ConvertToUserResponse(newUser));
        }).WithName("CreateUser")
        .WithTags("Users")
        .RequireAuthorization();

        _=endpoints.MapDelete(pattern: "/users/{id:guid}", async ([FromRoute] Guid id,
            [FromServices] IUserService userService) =>
        {
            var user = await userService.GetByKeyAsync(id);
            if (user is null)
            {
                return new ApiResponse<UserResponse>().Failure("The Requested user not found", 404, "NotFound");
            }

            if (!await userService.DeleteAsync(user))
            {
                return new ApiResponse<UserResponse>().Failure("Failed to delete user", 500, "InternalServerError");
            }
            return new ApiResponse<UserResponse>().SuccessResult(null, statusCode: 204);
        }).WithName("DeleteUser")
        .WithTags("Users")
        .RequireAuthorization();

        endpoints.MapPut(pattern: "/users/{id:guid}", async ([FromRoute] Guid id,
           [FromBody] UserUpdateRequest userRequest,
           [FromServices] IUserService userService) =>
        {
            var user = await userService.GetByKeyAsync(id);
            if (user is null)
            {
                return new ApiResponse<UserResponse>().Failure("The Requested user not found", 404, "NotFound");
            }
            user.UpdateUser(userRequest.FirstName, userRequest.LastName, userRequest.LangCode, userRequest.PhoneNumber);
            if (!await userService.UpdateAsync(user))
            {
                return new ApiResponse<UserResponse>().Failure("Failed to update user", 500, "InternalServerError");
            }
            user = await userService.GetByKeyAsync(id);
            return new ApiResponse<UserResponse>().SuccessResult(ConvertToUserResponse(user!), statusCode: 204);
        }).WithName("UpdateUser")
       .WithTags("Users")
       .RequireAuthorization();
    }

    private static UserResponse ConvertToUserResponse(User user)
     => new(
         user.Key,
         user.EmailAddress,
         user.FirstName,
         user.LastName,
         user.PhoneNumber,
         user.LangCode,
         user.EmailConfirmed,
         user.LockoutEnd,
         user.LockoutEnabled,
         user.AccessFailedCount);

    private static User ConvertToUser(RegisterRequest registerRequest)
    {
        User user = new(
                registerRequest.EmailAddress,
                registerRequest.FirstName,
                registerRequest.LastName,
                registerRequest.LangCode,
                registerRequest.PhoneNumber
            );
        user.SetPassword(registerRequest.Password);
        return user;
    }
}
namespace StreamCircle.App.Web.EndPoints;

internal static class ContactEndpoints
{
    public static IEndpointRouteBuilder MapContactEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/contact/submit", async (HttpContext ctx) =>
        {
            var form      = ctx.Request.Form;
            var firstName = form["firstName"].ToString().Trim();
            var lastName  = form["lastName"].ToString().Trim();
            var email     = form["email"].ToString().Trim();
            var topic     = form["topic"].ToString().Trim();
            var message   = form["message"].ToString().Trim();

            if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName)
                || string.IsNullOrWhiteSpace(email)  || string.IsNullOrWhiteSpace(topic)
                || string.IsNullOrWhiteSpace(message))
                return Results.Redirect("/contact?error=missing");

            // TODO: wire up email / ticketing service here
            await Task.CompletedTask;

            return Results.Redirect("/contact?success=true");
        }).AllowAnonymous().DisableAntiforgery();

        return app;
    }
}

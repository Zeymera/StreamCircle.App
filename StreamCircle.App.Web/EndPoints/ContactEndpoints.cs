using StreamCircle.App.Contracts.Contacts;

namespace StreamCircle.App.Web.EndPoints;

internal static class ContactEndpoints
{
    public static IEndpointRouteBuilder MapContactEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/contact/submit", async (
            HttpContext ctx,
            IHttpClientFactory factory,
            ILoggerFactory loggerFactory) =>
        {
            var logger    = loggerFactory.CreateLogger("Contact");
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

            // Use the "refresh" bare client — anonymous endpoint, no auth needed.
            var client = factory.CreateClient("refresh");
            HttpResponseMessage response;
            try
            {
                response = await client.PostAsJsonAsync(
                    new Uri("/api/contact", UriKind.Relative),
                    new ContactFormRequest(firstName, lastName, email, topic, message));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Contact: API call failed.");
                return Results.Redirect("/contact?error=server");
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Contact: API returned {Status}.", response.StatusCode);
                return Results.Redirect("/contact?error=server");
            }

            // The API logs the submission with a masked address; the form values are not logged here.
            logger.LogInformation("Contact: submission accepted.");
            return Results.Redirect("/contact?success=true");
        }).AllowAnonymous();

        return app;
    }
}

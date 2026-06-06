using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;
using StreamCircle.App.Contracts.Payments;
using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Filters;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.EndPoints.Payments;

internal static class PaymentEndpointBuilder
{
    public static IEndpointRouteBuilder MapPaymentEndPoints(this IEndpointRouteBuilder app)
    {
        // ── Authenticated: create a Stripe Checkout session ───────────────
        app.MapPost("/api/payments/checkout", CreateCheckout)
           .WithName("CreateCheckout")
           .RequireAuthorization()
           .AddEndpointFilter<ResolvedUserFilter>()
           .Produces<CreateCheckoutResponse>()
           .ProducesProblem(StatusCodes.Status400BadRequest);

        // ── Authenticated: get purchase status (called on success return) ─
        app.MapGet("/api/payments/purchase/{purchaseId:guid}", GetPurchase)
           .WithName("GetPurchase")
           .RequireAuthorization()
           .AddEndpointFilter<ResolvedUserFilter>()
           .Produces<PurchaseResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound);

        // ── Anonymous: Stripe webhook ─────────────────────────────────────
        app.MapPost("/api/stripe/webhook", HandleWebhook)
           .WithName("StripeWebhook")
           .AllowAnonymous()
           .DisableAntiforgery();

        return app;
    }

    // ── POST /api/payments/checkout ───────────────────────────────────────
    private static async Task<IResult> CreateCheckout(
        CreateCheckoutRequest request,
        AppDbContext db,
        ICurrentUserService currentUser,
        IOptions<StripeOptions> stripeOpts,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Payments");
        var ctx    = await currentUser.ResolveAsync(ct);
        var opts   = stripeOpts.Value;
        if (string.IsNullOrEmpty(opts.SecretKey))
            return TypedResults.Problem("Payment service is not configured.", statusCode: 503);

        if (!Enum.TryParse<EventPlan>(request.Plan, ignoreCase: true, out var plan))
            return TypedResults.BadRequest($"Unknown plan '{request.Plan}'. Use Starter, Pro, or Unlimited.");

        var priceId = plan switch
        {
            EventPlan.Starter   => opts.StarterPriceId,
            EventPlan.Pro       => opts.ProPriceId,
            EventPlan.Unlimited => opts.UnlimitedPriceId,
            _                   => null,
        };

        if (string.IsNullOrEmpty(priceId))
            return TypedResults.Problem($"Price ID for plan '{plan}' is not configured.", statusCode: 503);

        var purchase = EventPurchase.Create(ctx.Id!.Value, plan, "pending", time);
        db.EventPurchaseSet.Add(purchase);
        await db.SaveChangesAsync(ct);

        StripeConfiguration.ApiKey = opts.SecretKey;

        var baseUrl = opts.WebBaseUrl?.ToString().TrimEnd('/') ?? string.Empty;
        var sessionOptions = new SessionCreateOptions
        {
            Mode         = "payment",
            LineItems    =
            [
                new SessionLineItemOptions
                {
                    Price    = priceId,
                    Quantity = 1,
                }
            ],
            SuccessUrl   = $"{baseUrl}/events/new?purchaseId={purchase.Id}",
            CancelUrl    = $"{baseUrl}/events",
            ClientReferenceId = ctx.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Metadata     = new Dictionary<string, string>
            {
                ["purchaseId"] = purchase.Id.ToString(),
                ["plan"]       = plan.ToString(),
                ["userId"]     = ctx.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            },
        };

        var service = new SessionService();
        Session session;
        try
        {
            session = await service.CreateAsync(sessionOptions, cancellationToken: ct);
        }
        catch (StripeException ex)
        {
            logger.LogError(ex, "Stripe session creation failed for user {UserId}, plan {Plan}.", ctx.Id.Value, plan);
            db.EventPurchaseSet.Remove(purchase);
            await db.SaveChangesAsync(CancellationToken.None);
            return TypedResults.Problem("Could not create payment session. Please try again.", statusCode: 502);
        }

        // Update purchase with the real Stripe session ID
        await db.EventPurchaseSet
            .Where(p => p.Id == purchase.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.StripeSessionId, session.Id), ct);

        logger.LogInformation("Stripe checkout session created: purchaseId={PurchaseId} plan={Plan} userId={UserId}.",
            purchase.Id, plan, ctx.Id.Value);

        return TypedResults.Ok(new CreateCheckoutResponse(purchase.Id, new Uri(session.Url)));
    }

    // ── GET /api/payments/purchase/{purchaseId} ───────────────────────────
    private static async Task<IResult> GetPurchase(
        Guid purchaseId,
        AppDbContext db,
        ICurrentUserService currentUser,
        IOptions<StripeOptions> stripeOpts,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger   = loggerFactory.CreateLogger("Payments");
        var ctx      = await currentUser.ResolveAsync(ct);
        var purchase = await db.EventPurchaseSet
            .FirstOrDefaultAsync(p => p.Id == purchaseId && p.UserId == ctx.Id!.Value, ct);

        if (purchase is null)
        {
            logger.LogWarning("Purchase {PurchaseId} not found for user {UserId}.", purchaseId, ctx.Id!.Value);
            return TypedResults.NotFound();
        }

        // If still pending, verify directly against Stripe (handles race vs webhook)
        if (purchase.Status == PurchaseStatus.Pending
            && !string.IsNullOrEmpty(stripeOpts.Value.SecretKey)
            && purchase.StripeSessionId != "pending")
        {
            try
            {
                StripeConfiguration.ApiKey = stripeOpts.Value.SecretKey;
                var session = await new SessionService().GetAsync(purchase.StripeSessionId, cancellationToken: ct);
                if (session.PaymentStatus == "paid")
                {
                    purchase.Complete(session.PaymentIntentId, time.GetUtcNow());
                    await db.SaveChangesAsync(CancellationToken.None);
                    logger.LogInformation("Purchase {PurchaseId} completed via direct Stripe check.", purchaseId);
                }
            }
            catch (StripeException ex)
            {
                logger.LogWarning(ex, "Could not verify session for purchase {PurchaseId}.", purchaseId);
            }
        }

        return TypedResults.Ok(new PurchaseResponse(
            PurchaseId: purchase.Id,
            Plan:       purchase.Plan.ToString(),
            Status:     purchase.Status.ToString(),
            FileLimit:  purchase.Plan.GetFileLimit(),
            EventId:    purchase.EventId));
    }

    // ── POST /api/stripe/webhook ──────────────────────────────────────────
    private static async Task<IResult> HandleWebhook(
        HttpContext httpCtx,
        AppDbContext db,
        IOptions<StripeOptions> stripeOpts,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("StripeWebhook");

        using var reader = new StreamReader(httpCtx.Request.Body, leaveOpen: true);
        var json    = await reader.ReadToEndAsync(ct);
        var sigHeader = httpCtx.Request.Headers["Stripe-Signature"].ToString();

        Stripe.Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(json, sigHeader, stripeOpts.Value.WebhookSecret);
        }
        catch (StripeException ex)
        {
            logger.LogWarning(ex, "Webhook signature validation failed.");
            return TypedResults.BadRequest("Invalid webhook signature.");
        }

        logger.LogInformation("Stripe webhook received: type={Type} id={Id}.", stripeEvent.Type, stripeEvent.Id);

        switch (stripeEvent.Type)
        {
            case EventTypes.CheckoutSessionCompleted:
            {
                var session = stripeEvent.Data.Object as Session;
                if (session?.Metadata?.TryGetValue("purchaseId", out var pid) == true
                    && Guid.TryParse(pid, out var purchaseId))
                {
                    var purchase = await db.EventPurchaseSet
                        .FirstOrDefaultAsync(p => p.Id == purchaseId, ct);

                    if (purchase is not null && purchase.Status == PurchaseStatus.Pending)
                    {
                        purchase.Complete(session.PaymentIntentId, time.GetUtcNow());
                        await db.SaveChangesAsync(CancellationToken.None);
                        logger.LogInformation("Purchase {PurchaseId} marked Completed via webhook.", purchaseId);
                    }
                }
                break;
            }

            case EventTypes.ChargeRefunded:
            {
                var charge = stripeEvent.Data.Object as Stripe.Charge;
                if (charge?.PaymentIntentId is not null)
                {
                    var purchase = await db.EventPurchaseSet
                        .FirstOrDefaultAsync(p => p.StripePaymentIntentId == charge.PaymentIntentId, ct);

                    if (purchase is not null)
                    {
                        purchase.Refund();
                        await db.SaveChangesAsync(CancellationToken.None);
                        logger.LogInformation("Purchase {PurchaseId} refunded.", purchase.Id);
                    }
                }
                break;
            }
        }

        return TypedResults.Ok();
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;
using StreamCircle.App.Contracts.Common;
using StreamCircle.App.Contracts.Payments;
using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Domain.Events;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Filters;
using StreamCircle.App.WebApi.Services.Abstractions;
using static StreamCircle.App.WebApi.Extensions.ApiResultExtensions;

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
           .Produces<ApiResponse<CreateCheckoutResponse>>()
           .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest);

        // ── Authenticated: get purchase status (called on success return) ─
        app.MapGet("/api/payments/purchase/{purchaseId:guid}", GetPurchase)
           .WithName("GetPurchase")
           .RequireAuthorization()
           .AddEndpointFilter<ResolvedUserFilter>()
           .Produces<ApiResponse<PurchaseResponse>>()
           .Produces<ApiResponse<object?>>(StatusCodes.Status404NotFound);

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
            return ApiProblem(StatusCodes.Status503ServiceUnavailable, "payment_service_unavailable", "Payment service is not configured.");

        var ev = await db.EventSet
            .FirstOrDefaultAsync(e => e.Id == request.EventId && e.UserId == ctx.Id!.Value, ct);
        if (ev is null)
            return ApiNotFound("event_not_found", "Event not found.");

        var alreadyPaid = await db.ShortUrlSet.AnyAsync(s => s.EventId == request.EventId, ct);
        if (alreadyPaid)
            return ApiBadRequest("event_already_paid", "This event has already been paid for.");

        var currency = request.Currency.Trim().ToUpperInvariant();
        var priceId = currency switch
        {
            "USD" => opts.EventPassPriceIdUsd,
            "EUR" => opts.EventPassPriceIdEur,
            "TRY" => opts.EventPassPriceIdTry,
            _     => null,
        };

        if (string.IsNullOrEmpty(priceId))
            return ApiBadRequest("unsupported_currency", "Unsupported currency. Use USD, EUR, or TRY.",
                new() { ["currency"] = request.Currency });

        var purchase = EventPurchase.Create(ctx.Id!.Value, EventPlan.EventPass, "pending", request.EventId, currency, time);
        db.EventPurchaseSet.Add(purchase);
        await db.SaveChangesAsync(ct);

        StripeConfiguration.ApiKey = opts.SecretKey;

        var user = await db.UserSet
            .Where(u => u.Id == ctx.Id!.Value)
            .Select(u => new { u.EmailAddress, u.LangCode })
            .FirstOrDefaultAsync(ct);

        // Prefer the language currently selected in the UI over the user's saved
        // preference, since the user may have switched language for this session
        // without updating their profile.
        var pageLangCode = request.LangCode?.Trim().ToLowerInvariant();
        var checkoutLocale = pageLangCode is "en" or "tr" or "nl" ? pageLangCode : user?.LangCode;

        var baseUrl = opts.WebBaseUrl?.ToString().TrimEnd('/') ?? string.Empty;
        var sessionOptions = new SessionCreateOptions
        {
            Mode         = "payment",
            CustomerEmail = user?.EmailAddress,
            Locale        = checkoutLocale,
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Price    = priceId,
                    Quantity = 1,
                }
            ],
            SuccessUrl        = $"{baseUrl}/events?purchaseId={purchase.Id}",
            CancelUrl         = $"{baseUrl}/events",
            ClientReferenceId = ctx.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Metadata          = new Dictionary<string, string>
            {
                ["purchaseId"] = purchase.Id.ToString(),
                ["eventId"]    = request.EventId.ToString(),
                ["planId"]     = EventPlan.EventPass.ToString(),
                ["currency"]   = currency,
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
            logger.LogError(ex, "Stripe session creation failed for user {UserId}, event {EventId}.", ctx.Id.Value, request.EventId);
            db.EventPurchaseSet.Remove(purchase);
            await db.SaveChangesAsync(CancellationToken.None);
            return ApiProblem(StatusCodes.Status502BadGateway, "payment_session_failed", "Could not create payment session. Please try again.");
        }

        // Update purchase with the real Stripe session ID and charged amount
        await db.EventPurchaseSet
            .Where(p => p.Id == purchase.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.StripeSessionId, session.Id)
                .SetProperty(p => p.Amount, (session.AmountTotal ?? 0) / 100m), ct);

        logger.LogInformation("Stripe checkout session created: purchaseId={PurchaseId} eventId={EventId} currency={Currency} userId={UserId}.",
            purchase.Id, request.EventId, currency, ctx.Id.Value);

        return ApiOk(new CreateCheckoutResponse(purchase.Id, new Uri(session.Url)));
    }

    // ── GET /api/payments/purchase/{purchaseId} ───────────────────────────
    private static async Task<IResult> GetPurchase(
        Guid purchaseId,
        AppDbContext db,
        ICurrentUserService currentUser,
        IUrlShorterService urlShorter,
        IEmailService emailService,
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
            return ApiNotFound("purchase_not_found", "Purchase not found.");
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

        if (purchase.Status == PurchaseStatus.Completed)
            await ActivateEventPurchaseAsync(db, purchase, urlShorter, emailService, stripeOpts.Value, logger, ct);

        return ApiOk(new PurchaseResponse(
            PurchaseId: purchase.Id,
            PlanId:     purchase.PlanId.ToString(),
            Status:     purchase.Status.ToString(),
            FileLimit:  purchase.PlanId.GetFileLimit(),
            EventId:    purchase.EventId));
    }

    // ── POST /api/stripe/webhook ──────────────────────────────────────────
    private static async Task<IResult> HandleWebhook(
        HttpContext httpCtx,
        AppDbContext db,
        IUrlShorterService urlShorter,
        IEmailService emailService,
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
            return ApiBadRequest("invalid_webhook_signature", "Invalid webhook signature.");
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

                    if (purchase is not null && purchase.Status == PurchaseStatus.Completed)
                        await ActivateEventPurchaseAsync(db, purchase, urlShorter, emailService, stripeOpts.Value, logger, CancellationToken.None);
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
                        var refundId = charge.Refunds?.Data?.FirstOrDefault()?.Id;
                        purchase.Refund(refundId);
                        await db.SaveChangesAsync(CancellationToken.None);
                        logger.LogInformation("Purchase {PurchaseId} refunded.", purchase.Id);

                        var user = await db.UserSet
                            .Where(u => u.Id == purchase.UserId)
                            .Select(u => new { u.EmailAddress, u.FirstName, u.LangCode })
                            .FirstOrDefaultAsync(CancellationToken.None);

                        var eventName = purchase.EventId is { } eventId
                            ? await db.EventSet.Where(e => e.Id == eventId).Select(e => e.Name).FirstOrDefaultAsync(CancellationToken.None)
                            : null;

                        if (user is not null)
                        {
                            var amount = charge.AmountRefunded / 100m;
                            await emailService.SendRefundProcessedAsync(
                                user.EmailAddress, user.FirstName, eventName ?? purchase.PlanId.ToString(),
                                amount, charge.Currency, user.LangCode, CancellationToken.None);
                        }
                    }
                }
                break;
            }
        }

        return TypedResults.Ok();
    }

    // ── Shared: activate an event after a completed EventPass purchase ─────
    // Sets the file limit and creates the ShortUrl (which makes the QR code
    // and short URL visible). Idempotent — safe to call from both the
    // success-return polling endpoint and the Stripe webhook.
    private static async Task ActivateEventPurchaseAsync(
        AppDbContext db,
        EventPurchase purchase,
        IUrlShorterService urlShorter,
        IEmailService emailService,
        StripeOptions opts,
        ILogger logger,
        CancellationToken ct)
    {
        if (purchase.Status != PurchaseStatus.Completed) return;
        if (purchase.EventId is not { } eventId) return;

        var hasShortUrl = await db.ShortUrlSet.AnyAsync(s => s.EventId == eventId, ct);
        if (!hasShortUrl)
        {
            var ev = await db.EventSet.FirstOrDefaultAsync(e => e.Id == eventId, ct);
            if (ev is not null)
            {
                ev.SetFileLimit(purchase.PlanId.GetFileLimit());

                var baseUrl      = opts.WebBaseUrl?.ToString().TrimEnd('/') ?? string.Empty;
                var originalUrl  = new Uri($"{baseUrl}/upload/{eventId}");
                var generatedUrl = await urlShorter.ShortenUrlAsync(purchase.UserId, eventId);
                db.ShortUrlSet.Add(ShortUrl.Create(eventId, originalUrl, generatedUrl));

                logger.LogInformation("Event {EventId} activated after purchase {PurchaseId}: FileLimit={FileLimit} ShortUrl={ShortUrl}.",
                    eventId, purchase.Id, ev.FileLimit, generatedUrl);

                var user = await db.UserSet
                    .Where(u => u.Id == purchase.UserId)
                    .Select(u => new { u.EmailAddress, u.FirstName, u.LangCode })
                    .FirstOrDefaultAsync(ct);

                if (user is not null)
                {
                    var dashboardUrl = $"{baseUrl}/events";
                    await emailService.SendEventPassActivatedAsync(
                        user.EmailAddress, user.FirstName, ev.Name, dashboardUrl, user.LangCode, ct);
                }
            }
        }

        purchase.LinkEvent();
        await db.SaveChangesAsync(ct);
    }
}

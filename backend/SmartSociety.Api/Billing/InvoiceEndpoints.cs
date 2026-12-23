using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SmartSociety.Api.Auth;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Finance;
using SmartSociety.Application.Notifications;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Auditing;
using SmartSociety.Infrastructure.Billing;
using SmartSociety.Infrastructure.Finance;
using SmartSociety.Infrastructure.Persistence;
using SmartSociety.Infrastructure.Security;

namespace SmartSociety.Api.Billing;

public static class InvoiceEndpoints
{
    private const string InvoiceOperation = "InvoiceGenerate";
    private static readonly JsonSerializerOptions JsonOptions = Serialization.JsonOptions.Create();

    public static void MapInvoiceEndpoints(this WebApplication app)
    {
        var root = app.MapGroup("/api/v1/societies/{societyId:guid}").RequireAuthorization();
        root.MapGet("/charge-rules", ListChargeRules);
        root.MapPost("/charge-rules", CreateChargeRule);
        root.MapGet("/billing-cycles", ListBillingCycles);
        root.MapPost("/billing-cycles", CreateBillingCycle);
        root.MapGet("/penalty-policy", GetPenaltyPolicy);
        root.MapPut("/penalty-policy", PutPenaltyPolicy);
        root.MapPost("/invoices/generate", GenerateInvoices);
        root.MapGet("/invoices", ListInvoices);
        root.MapGet("/invoices/{invoiceId:guid}", GetInvoice);
        root.MapPut("/invoices/{invoiceId:guid}/upi-payment-request", GetUpiPaymentRequest);
        root.MapGet("/invoices/{invoiceId:guid}/pdf", GetInvoicePdf);
    }

    private static Task<IResult> ListChargeRules(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, IInvoiceService invoices,
        CancellationToken cancellationToken) =>
        Read(context, societyId, BillingResourcePolicy.ChargeRule, societyId,
            async () => Results.Ok(await invoices.ListChargeRulesAsync(
                societyId, page ?? 1, pageSize ?? 20, cancellationToken)),
            authorization, cancellationToken);

    private static async Task<IResult> CreateChargeRule(
        Guid societyId, CreateChargeRuleRequest request, HttpContext context,
        SocietyAuthorization authorization, IInvoiceService invoices,
        CancellationToken cancellationToken)
    {
        if (!await Authorized(
                context, societyId, BillingResourcePolicy.ChargeRule, "Create", societyId,
                authorization, cancellationToken))
            return await Denied(context, "Create", BillingResourcePolicy.ChargeRule, societyId, societyId);
        try
        {
            var created = await invoices.CreateChargeRuleAsync(
                Actor(context), context.TraceIdentifier, societyId,
                new CreateChargeRule(
                    request.Name, request.Category, request.Basis, ParseMoney(request.Rate, "rate"),
                    ParseMoney(request.TaxRate, "taxRate"), request.EffectiveFrom,
                    request.EffectiveUntil, request.FlatId,
                    request.InvoiceGroup ?? "Maintenance",
                    request.Applicability ?? "All",
                    request.QuantitySource ?? (request.Basis.Equals("Area", StringComparison.OrdinalIgnoreCase)
                        ? "FlatArea" : "Fixed")), cancellationToken);
            AccessAudit.MarkRecorded(context);
            return Results.Created(
                $"/api/v1/societies/{societyId}/charge-rules", created);
        }
        catch (Exception exception) when (exception is BillingValidationException or JsonException)
        {
            return await Invalid(
                context, "Create", BillingResourcePolicy.ChargeRule, societyId, societyId,
                exception.Message);
        }
    }

    private static Task<IResult> ListBillingCycles(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, IInvoiceService invoices,
        CancellationToken cancellationToken) =>
        Read(context, societyId, BillingResourcePolicy.BillingCycle, societyId,
            async () => Results.Ok(await invoices.ListBillingCyclesAsync(
                societyId, page ?? 1, pageSize ?? 20, cancellationToken)),
            authorization, cancellationToken);

    private static async Task<IResult> CreateBillingCycle(
        Guid societyId, CreateBillingCycleRequest request, HttpContext context,
        SocietyAuthorization authorization, IInvoiceService invoices,
        CancellationToken cancellationToken)
    {
        if (!await Authorized(
                context, societyId, BillingResourcePolicy.BillingCycle, "Create", societyId,
                authorization, cancellationToken))
            return await Denied(context, "Create", BillingResourcePolicy.BillingCycle, societyId, societyId);
        try
        {
            var created = await invoices.CreateBillingCycleAsync(
                Actor(context), context.TraceIdentifier, societyId,
                new CreateBillingCycle(
                    request.Name, request.StartDate, request.EndDate, request.DueDate),
                cancellationToken);
            AccessAudit.MarkRecorded(context);
            return Results.Created(
                $"/api/v1/societies/{societyId}/billing-cycles", created);
        }
        catch (BillingValidationException exception)
        {
            return await Invalid(
                context, "Create", BillingResourcePolicy.BillingCycle, societyId, societyId,
                exception.Message);
        }
    }

    private static async Task<IResult> GenerateInvoices(
        Guid societyId, GenerateInvoicesRequest request, HttpContext context,
        SocietyAuthorization authorization, IInvoiceService invoices,
        IInvoiceNotifications notifications, NotificationWorkflows notificationWorkflows,
        SocietyDbContext db,
        FinancialTransaction transaction, ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (request.CycleId == Guid.Empty || string.IsNullOrWhiteSpace(request.SubmissionIdentifier) ||
            request.SubmissionIdentifier.Trim().Length > 200 || request.FlatIds is null ||
            request.FlatIds.Count is 0 or > 100 || request.FlatIds.Contains(Guid.Empty))
            return await Invalid(
                context, "Generate", BillingResourcePolicy.Invoice, societyId, societyId,
                "Provide a cycle, invoice group, submission identifier, and between 1 and 100 valid flat identifiers.");
        var invoiceGroup = string.IsNullOrWhiteSpace(request.InvoiceGroup)
            ? "Maintenance"
            : request.InvoiceGroup.Trim();
        var authRequest = new SocietyAuthorizationRequest(
            Actor(context), societyId, BillingResourcePolicy.Invoice, "Create", societyId);
        var fingerprint = Fingerprint(new
        {
            request.CycleId,
            InvoiceGroup = invoiceGroup,
            FlatIds = request.FlatIds.OrderBy(id => id).ToArray()
        });
        FinancialSubmissionResult result;
        try
        {
            result = await transaction.ExecuteAsync(
                new FinancialSubmissionScope(
                    societyId, Actor(context), InvoiceOperation, request.SubmissionIdentifier.Trim(),
                    fingerprint, context.TraceIdentifier),
                token => authorization.IsAllowedAsync(authRequest, token),
                async token =>
                {
                    var outcome = await invoices.GenerateAsync(
                        Actor(context), context.TraceIdentifier, societyId, request.CycleId,
                        invoiceGroup, request.FlatIds, token);
                    return new FinancialOutcome(
                        StatusCodes.Status200OK, InvoiceJson.Serialize(outcome));
                }, cancellationToken);
        }
        catch (BillingValidationException exception)
        {
            return await Invalid(
                context, "Generate", BillingResourcePolicy.Invoice, societyId, societyId,
                exception.Message);
        }
        AccessAudit.MarkRecorded(context);
        var logger = loggerFactory.CreateLogger(nameof(InvoiceEndpoints));
        if (notificationWorkflows.ShouldDispatch(result) &&
            result.Outcome?.JsonBody is { } outcomeJson)
        {
            await DispatchInvoiceNotificationsAsync(
                societyId, outcomeJson, invoices, notifications, db, logger,
                context.TraceIdentifier);
        }
        return result.Disposition switch
        {
            FinancialSubmissionDisposition.Committed or FinancialSubmissionDisposition.Replayed =>
                Results.Text(result.Outcome!.JsonBody, "application/json",
                    statusCode: result.Outcome.StatusCode),
            FinancialSubmissionDisposition.Conflict =>
                Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "The submission identifier was reused with different content."),
            _ => Results.NotFound()
        };
    }

    private static async Task DispatchInvoiceNotificationsAsync(
        Guid societyId, string outcomeJson, IInvoiceService invoices,
        IInvoiceNotifications notifications, SocietyDbContext db,
        ILogger logger, string traceId)
    {
        InvoiceGenerationResult generation;
        try
        {
            generation = JsonSerializer.Deserialize<InvoiceGenerationResult>(
                outcomeJson, JsonOptions)
                ?? throw new InvalidOperationException(
                    "The committed invoice result could not be read for notification dispatch.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Invoice notification results could not be read after financial commit; trace {TraceId}.",
                traceId);
            return;
        }

        foreach (var item in generation.Items.Where(item =>
                     item.Status == "Created" && item.InvoiceId.HasValue))
        {
            try
            {
                var invoiceId = item.InvoiceId!.Value;
                var detail = await invoices.GetInvoiceAsync(
                    societyId, invoiceId, CancellationToken.None)
                    ?? throw new InvalidOperationException(
                        "The committed invoice could not be loaded for notification dispatch.");
                var pdf = await invoices.GetInvoicePdfAsync(
                    societyId, invoiceId, CancellationToken.None)
                    ?? throw new InvalidOperationException(
                        "The committed invoice PDF could not be generated for notification dispatch.");
                await notifications.SendIssuedAsync(
                    societyId, detail, pdf, CancellationToken.None);
                await db.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Invoice notification dispatch failed after financial commit; trace {TraceId}.",
                    traceId);
            }
        }
    }

    private static async Task<IResult> ListInvoices(
        Guid societyId, Guid? cycleId, Guid? flatId, string? invoiceGroup,
        int? issueMonth, int? issueYear, CivilDate? fromDate, string? status,
        int? page, int? pageSize,
        HttpContext context, SocietyAuthorization authorization, ISocietyPermissionReader permissions,
        IInvoiceService invoices, CancellationToken cancellationToken)
    {
        var request = AuthRequest(context, societyId, BillingResourcePolicy.Invoice, "Read", societyId);
        if (!await authorization.IsAllowedAsync(request, cancellationToken))
            return await Denied(context, "Read", BillingResourcePolicy.Invoice, societyId, societyId);
        try
        {
            var roles = await permissions.GetGrantedRolesAsync(request, cancellationToken);
            var result = await invoices.ListInvoicesAsync(
                Actor(context), roles, societyId,
                new InvoiceListFilter(
                    cycleId, flatId, invoiceGroup, issueMonth, issueYear,
                    fromDate ?? (
                        cycleId is not null || flatId is not null ||
                        !string.IsNullOrWhiteSpace(invoiceGroup) ||
                        issueMonth is not null || issueYear is not null
                            ? CivilDate.MinValue
                            : DefaultInvoiceFromDate()),
                    status, page ?? 1, pageSize ?? 20),
                cancellationToken);
            await AccessAudit.RecordAsync(
                context, Actor(context), "Read", BillingResourcePolicy.Invoice,
                AuditOutcome.Allowed, societyId, societyId);
            return Results.Ok(result);
        }
        catch (BillingValidationException exception)
        {
            return await Invalid(
                context, "Read", BillingResourcePolicy.Invoice, societyId, societyId, exception.Message);
        }
    }

    private static async Task<IResult> GetPenaltyPolicy(
        Guid societyId, HttpContext context, SocietyAuthorization authorization,
        IPenaltyCalculator penalties, CancellationToken cancellationToken)
    {
        if (!await authorization.IsAllowedAsync(
                AuthRequest(context, societyId, BillingResourcePolicy.ChargeRule, "Read", societyId),
                cancellationToken))
            return await Denied(context, "Read", "PenaltyPolicy", societyId, societyId);
        var policy = await penalties.GetPolicyAsync(societyId, cancellationToken);
        await AccessAudit.RecordAsync(
            context, Actor(context), "Read", "PenaltyPolicy", AuditOutcome.Allowed, societyId, societyId);
        return policy is null ? Results.NoContent() : Results.Ok(policy);
    }

    private static async Task<IResult> PutPenaltyPolicy(
        Guid societyId, UpsertPenaltyPolicyRequest request, HttpContext context,
        SocietyAuthorization authorization, IPenaltyCalculator penalties,
        FinancialTransaction transaction, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SubmissionIdentifier) ||
            request.SubmissionIdentifier.Trim().Length > 200)
            return await Invalid(context, "Update", "PenaltyPolicy", societyId, societyId,
                "Submission identifier is required.");
        var authRequest = AuthRequest(
            context, societyId, BillingResourcePolicy.ChargeRule, "Create", societyId);
        var fingerprint = Fingerprint(new
        {
            request.MonthlyAmount, request.TaxRate, request.EffectiveFrom
        });
        FinancialSubmissionResult result;
        try
        {
            result = await transaction.ExecuteAsync(
                new FinancialSubmissionScope(
                    societyId, Actor(context), "PenaltyPolicyUpdate",
                    request.SubmissionIdentifier.Trim(), fingerprint, context.TraceIdentifier),
                token => authorization.IsAllowedAsync(authRequest, token),
                async token =>
                {
                    var policy = await penalties.SetPolicyAsync(
                        Actor(context), context.TraceIdentifier, societyId,
                        new UpsertPenaltyPolicy(
                            request.MonthlyAmount, request.TaxRate, request.EffectiveFrom), token);
                    return new FinancialOutcome(
                        StatusCodes.Status200OK, JsonSerializer.Serialize(policy, JsonOptions));
                }, cancellationToken);
        }
        catch (BillingValidationException exception)
        {
            return await Invalid(
                context, "Update", "PenaltyPolicy", societyId, societyId, exception.Message);
        }
        AccessAudit.MarkRecorded(context);
        return ToFinancialResult(result);
    }

    private static async Task<IResult> GetInvoice(
        Guid societyId, Guid invoiceId, HttpContext context, SocietyAuthorization authorization,
        IInvoiceService invoices, CancellationToken cancellationToken)
    {
        if (!await Authorized(
                context, societyId, BillingResourcePolicy.Invoice, "Read", invoiceId,
                authorization, cancellationToken))
            return await Denied(context, "Read", BillingResourcePolicy.Invoice, societyId, invoiceId);
        var invoice = await invoices.GetInvoiceAsync(societyId, invoiceId, cancellationToken);
        if (invoice is null)
            return await Denied(context, "Read", BillingResourcePolicy.Invoice, societyId, invoiceId);
        await AccessAudit.RecordAsync(
            context, Actor(context), "Read", BillingResourcePolicy.Invoice,
            AuditOutcome.Allowed, societyId, invoiceId);
        context.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(invoice);
    }

    private static async Task<IResult> GetUpiPaymentRequest(
        Guid societyId, Guid invoiceId, HttpContext context,
        SocietyAuthorization authorization, IInvoiceService invoices,
        IInvoicePaymentRequestService paymentRequests, CancellationToken cancellationToken)
    {
        if (!await Authorized(
                context, societyId, BillingResourcePolicy.Invoice, "Read", invoiceId,
                authorization, cancellationToken))
            return await Denied(
                context, "ReadUpiPaymentRequest", "InvoicePaymentRequest", societyId, invoiceId);
        var invoice = await invoices.GetInvoiceAsync(societyId, invoiceId, cancellationToken);
        if (invoice is null)
            return await Denied(
                context, "ReadUpiPaymentRequest", "InvoicePaymentRequest", societyId, invoiceId);
        try
        {
            var result = await paymentRequests.EnsureCurrentAsync(
                societyId, invoice, cancellationToken);
            await AccessAudit.RecordAsync(
                context, Actor(context), "ReadUpiPaymentRequest", "InvoicePaymentRequest",
                AuditOutcome.Allowed, societyId, invoiceId);
            context.Response.Headers.CacheControl = "private, no-store";
            if (result.Reason == "invoice-not-payable")
                return Results.Conflict(new { title = "The invoice is not payable." });
            return Results.Ok(result);
        }
        catch (BillingValidationException exception)
        {
            return await Invalid(
                context, "ReadUpiPaymentRequest", "InvoicePaymentRequest",
                societyId, invoiceId, exception.Message);
        }
    }

    private static async Task<IResult> GetInvoicePdf(
        Guid societyId, Guid invoiceId, HttpContext context, SocietyAuthorization authorization,
        IInvoiceService invoices, CancellationToken cancellationToken)
    {
        if (!await Authorized(
                context, societyId, BillingResourcePolicy.Invoice, "Read", invoiceId,
                authorization, cancellationToken))
            return await Denied(context, "DownloadPdf", "InvoicePdf", societyId, invoiceId);
        var pdf = await invoices.GetInvoicePdfAsync(societyId, invoiceId, cancellationToken);
        if (pdf is null)
            return await Denied(context, "DownloadPdf", "InvoicePdf", societyId, invoiceId);
        await AccessAudit.RecordAsync(
            context, Actor(context), "DownloadPdf", "InvoicePdf",
            AuditOutcome.Allowed, societyId, invoiceId);
        context.Response.Headers.CacheControl = "private, no-store";
        return Results.File(pdf, "application/pdf", $"invoice-{invoiceId:D}.pdf");
    }

    private static async Task<IResult> Read(
        HttpContext context, Guid societyId, string resource, Guid resourceId,
        Func<Task<IResult>> operation, SocietyAuthorization authorization,
        CancellationToken cancellationToken)
    {
        if (!await Authorized(
                context, societyId, resource, "Read", resourceId, authorization, cancellationToken))
            return await Denied(context, "Read", resource, societyId, resourceId);
        try
        {
            var result = await operation();
            await AccessAudit.RecordAsync(
                context, Actor(context), "Read", resource, AuditOutcome.Allowed, societyId, resourceId);
            return result;
        }
        catch (BillingValidationException exception)
        {
            return await Invalid(context, "Read", resource, societyId, resourceId, exception.Message);
        }
    }

    private static Task<bool> Authorized(
        HttpContext context, Guid societyId, string resource, string action, Guid resourceId,
        SocietyAuthorization authorization, CancellationToken cancellationToken) =>
        authorization.IsAllowedAsync(
            AuthRequest(context, societyId, resource, action, resourceId), cancellationToken);

    private static SocietyAuthorizationRequest AuthRequest(
        HttpContext context, Guid societyId, string resource, string action, Guid resourceId) =>
        new(Actor(context), societyId, resource, action, resourceId);

    private static async Task<IResult> Denied(
        HttpContext context, string action, string resource, Guid societyId, Guid resourceId)
    {
        await AccessAudit.RecordAsync(
            context, Actor(context), action, resource, AuditOutcome.Denied, societyId, resourceId);
        return Results.NotFound();
    }

    private static async Task<IResult> Invalid(
        HttpContext context, string action, string resource, Guid societyId, Guid resourceId,
        string detail)
    {
        await AccessAudit.RecordAsync(
            context, Actor(context), action, resource, AuditOutcome.Denied, societyId, resourceId);
        return Results.Problem(statusCode: 400, title: "Invalid request.", detail: detail);
    }

    private static string Fingerprint(object value) =>
        Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value, JsonOptions))));

    private static IResult ToFinancialResult(FinancialSubmissionResult result) =>
        result.Disposition switch
        {
            FinancialSubmissionDisposition.Committed or FinancialSubmissionDisposition.Replayed =>
                Results.Text(result.Outcome!.JsonBody, "application/json",
                    statusCode: result.Outcome.StatusCode),
            FinancialSubmissionDisposition.Conflict =>
                Results.Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "The submission identifier was reused with different content."),
            _ => Results.NotFound()
        };

    private static decimal ParseMoney(JsonElement value, string field)
    {
        var text = value.ValueKind switch
        {
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.String => value.GetString(),
            _ => null
        };
        if (string.IsNullOrWhiteSpace(text) ||
            !decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ||
            parsed < 0)
            throw new BillingValidationException($"The {field} value is invalid.");
        return parsed;
    }

    private static string Actor(HttpContext context) =>
        context.User.FindFirstValue("sub") ??
        throw new InvalidOperationException("An authenticated actor is required.");

    private static CivilDate DefaultInvoiceFromDate()
    {
        var today = CivilDate.FromDateTime(
            TimeProvider.System.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime);
        return new CivilDate(today.Year, today.Month, 1).AddMonths(-2);
    }
}

public sealed record CreateChargeRuleRequest(
    string Name, string Category, string Basis, JsonElement Rate, JsonElement TaxRate,
    CivilDate EffectiveFrom, CivilDate? EffectiveUntil, Guid? FlatId,
    string? InvoiceGroup = null, string? Applicability = null, string? QuantitySource = null);

public sealed record CreateBillingCycleRequest(
    string Name, CivilDate StartDate, CivilDate EndDate, CivilDate DueDate);

public sealed record GenerateInvoicesRequest(
    Guid CycleId, IReadOnlyList<Guid> FlatIds, string SubmissionIdentifier,
    string? InvoiceGroup = null);
    public sealed record UpsertPenaltyPolicyRequest(
        decimal MonthlyAmount, decimal TaxRate, CivilDate EffectiveFrom, string SubmissionIdentifier);

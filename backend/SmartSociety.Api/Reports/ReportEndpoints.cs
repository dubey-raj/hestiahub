using System.Security.Claims;
using SmartSociety.Api.Auth;
using SmartSociety.Application.Notifications;
using SmartSociety.Application.Reports;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Auditing;
using SmartSociety.Infrastructure.Security;

namespace SmartSociety.Api.Reports;

public static class ReportEndpoints
{
    public static void MapReportEndpoints(this WebApplication app)
    {
        var root = app.MapGroup("/api/v1/societies/{societyId:guid}").RequireAuthorization();
        root.MapGet("/dashboard", GetDashboard);
        root.MapGet("/reports/{reportType}", GetReport);
        root.MapGet("/reports/{reportType}/export", ExportReport);
        root.MapGet("/notifications/email-failures", ListEmailFailures);
        app.MapGet("/api/v1/me/notifications", ListMyNotifications)
            .RequireAuthorization()
            .WithMetadata(new AccessAuditMetadata("List", "Notification"));
        app.MapPatch("/api/v1/me/notifications/read", MarkAllMyNotificationsAsRead)
            .RequireAuthorization()
            .WithMetadata(new AccessAuditMetadata("Update", "Notification"));
        app.MapPatch("/api/v1/me/notifications/{notificationId:guid}/read", MarkMyNotificationAsRead)
            .RequireAuthorization()
            .WithMetadata(new AccessAuditMetadata("Update", "Notification"));
        app.MapDelete("/api/v1/me/notifications/{notificationId:guid}", DeleteMyNotification)
            .RequireAuthorization()
            .WithMetadata(new AccessAuditMetadata("Delete", "Notification"));
    }

    private static async Task<IResult> GetDashboard(
        Guid societyId, HttpContext context, SocietyAuthorization authorization,
        ISocietyPermissionReader permissions, IDashboardService dashboard,
        CancellationToken cancellationToken)
    {
        var request = AuthRequest(context, societyId, BillingResourcePolicy.Dashboard);
        if (!await authorization.IsAllowedAsync(request, cancellationToken))
            return await Denied(
                context, "Read", BillingResourcePolicy.Dashboard, societyId);
        var roles = await permissions.GetGrantedRolesAsync(request, cancellationToken);
        try
        {
            var result = await dashboard.GetAsync(
                Actor(context), roles, societyId, cancellationToken);
            await Allowed(context, "Read", BillingResourcePolicy.Dashboard, societyId);
            return Results.Ok(result);
        }
        catch (InvalidOperationException exception)
        {
            return await Invalid(
                context, "Read", BillingResourcePolicy.Dashboard, societyId, exception.Message);
        }
    }

    private static async Task<IResult> GetReport(
        Guid societyId, string reportType, CivilDate? from, CivilDate? to, int? page, int? pageSize,
        int? financialYear, string? sort, string? direction, HttpContext context, SocietyAuthorization authorization,
        ISocietyPermissionReader permissions, IReportService reports,
        CancellationToken cancellationToken)
    {
        var request = AuthRequest(context, societyId, BillingResourcePolicy.Report);
        if (!await authorization.IsAllowedAsync(request, cancellationToken))
            return await Denied(context, "Read", BillingResourcePolicy.Report, societyId);
        try
        {
            var filter = Filter(reportType, from, to, page, pageSize, sort, direction, financialYear);
            var roles = await permissions.GetGrantedRolesAsync(request, cancellationToken);
            var result = await reports.GetAsync(
                Actor(context), roles, societyId, filter, cancellationToken);
            await Allowed(context, "Read", BillingResourcePolicy.Report, societyId);
            return Results.Ok(result);
        }
        catch (ReportAuthorizationException)
        {
            return await Denied(context, "Read", BillingResourcePolicy.Report, societyId);
        }
        catch (ReportValidationException exception)
        {
            return await Invalid(
                context, "Read", BillingResourcePolicy.Report, societyId, exception.Message);
        }
    }

    private static async Task<IResult> ExportReport(
        Guid societyId, string reportType, string? format, CivilDate? from, CivilDate? to,
        int? page, int? pageSize, int? financialYear, string? sort, string? direction, HttpContext context,
        SocietyAuthorization authorization, ISocietyPermissionReader permissions,
        IReportService reports, CancellationToken cancellationToken)
    {
        var request = AuthRequest(context, societyId, BillingResourcePolicy.Report);
        if (!await authorization.IsAllowedAsync(request, cancellationToken))
            return await Denied(context, "Export", BillingResourcePolicy.Report, societyId);
        try
        {
            var filter = Filter(reportType, from, to, page, pageSize, sort, direction, financialYear);
            var roles = await permissions.GetGrantedRolesAsync(request, cancellationToken);
            var result = await reports.ExportAsync(
                Actor(context), roles, societyId, filter, format ?? "", cancellationToken);
            await Allowed(context, "Export", BillingResourcePolicy.Report, societyId);
            return Results.File(result.Content, result.ContentType, result.FileName);
        }
        catch (ReportAuthorizationException)
        {
            return await Denied(context, "Export", BillingResourcePolicy.Report, societyId);
        }
        catch (ReportValidationException exception)
        {
            return await Invalid(
                context, "Export", BillingResourcePolicy.Report, societyId, exception.Message);
        }
    }

    private static async Task<IResult> ListMyNotifications(
        int? page, int? pageSize, HttpContext context,
        INotificationService notifications,
        CancellationToken cancellationToken)
    {
        var userId = context.User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            await AccessAudit.RecordAsync(
                context, null, "List", BillingResourcePolicy.Notification, AuditOutcome.Denied);
            return Results.Unauthorized();
        }
        if (page is < 1 || pageSize is < 1 or > 100 ||
            ((long)(page ?? 1) - 1) * (pageSize ?? 20) > int.MaxValue)
        {
            await AccessAudit.RecordAsync(
                context, userId, "List", BillingResourcePolicy.Notification, AuditOutcome.Denied);
            return Results.Problem(statusCode: 400, title: "Invalid pagination.");
        }
        var result = await notifications.ListForUserAsync(
            userId, page ?? 1, pageSize ?? 20, cancellationToken);
        await AccessAudit.RecordAsync(
            context, userId, "List", BillingResourcePolicy.Notification, AuditOutcome.Allowed);
        context.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(result);
    }

    private static async Task<IResult> MarkMyNotificationAsRead(
        Guid notificationId, HttpContext context, INotificationService notifications,
        CancellationToken cancellationToken)
    {
        var userId = context.User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            await AccessAudit.RecordAsync(
                context, null, "Update", BillingResourcePolicy.Notification, AuditOutcome.Denied);
            return Results.Unauthorized();
        }
        if (notificationId == Guid.Empty)
        {
            await AccessAudit.RecordAsync(
                context, userId, "Update", BillingResourcePolicy.Notification, AuditOutcome.Denied);
            return Results.NotFound();
        }

        var updated = await notifications.MarkAsReadForUserAsync(
            userId, notificationId, cancellationToken);
        await AccessAudit.RecordAsync(
            context, userId, "Update", BillingResourcePolicy.Notification,
            updated ? AuditOutcome.Allowed : AuditOutcome.Denied);
        if (!updated)
            return Results.NotFound();
        context.Response.Headers.CacheControl = "private, no-store";
        return Results.NoContent();
    }

    private static async Task<IResult> MarkAllMyNotificationsAsRead(
        HttpContext context, INotificationService notifications,
        CancellationToken cancellationToken)
    {
        var userId = context.User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            await AccessAudit.RecordAsync(
                context, null, "Update", BillingResourcePolicy.Notification, AuditOutcome.Denied);
            return Results.Unauthorized();
        }

        await notifications.MarkAllAsReadForUserAsync(userId, cancellationToken);
        await AccessAudit.RecordAsync(
            context, userId, "Update", BillingResourcePolicy.Notification, AuditOutcome.Allowed);
        context.Response.Headers.CacheControl = "private, no-store";
        return Results.NoContent();
    }

    private static async Task<IResult> DeleteMyNotification(
        Guid notificationId, HttpContext context, INotificationService notifications,
        CancellationToken cancellationToken)
    {
        var userId = context.User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            await AccessAudit.RecordAsync(
                context, null, "Delete", BillingResourcePolicy.Notification, AuditOutcome.Denied);
            return Results.Unauthorized();
        }
        if (notificationId == Guid.Empty)
        {
            await AccessAudit.RecordAsync(
                context, userId, "Delete", BillingResourcePolicy.Notification, AuditOutcome.Denied);
            return Results.NotFound();
        }

        var deleted = await notifications.DeleteReadForUserAsync(
            userId, notificationId, cancellationToken);
        await AccessAudit.RecordAsync(
            context, userId, "Delete", BillingResourcePolicy.Notification,
            deleted ? AuditOutcome.Allowed : AuditOutcome.Denied);
        if (!deleted)
            return Results.NotFound();
        context.Response.Headers.CacheControl = "private, no-store";
        return Results.NoContent();
    }

    private static async Task<IResult> ListEmailFailures(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, INotificationService notifications,
        CancellationToken cancellationToken)
    {
        var request = AuthRequest(
            context, societyId, BillingResourcePolicy.NotificationDeliveryFailure);
        if (!await authorization.IsAllowedAsync(request, cancellationToken))
            return await Denied(
                context, "Read", BillingResourcePolicy.NotificationDeliveryFailure, societyId);
        if (page < 1 || pageSize is < 1 or > 100)
            return await Invalid(
                context, "Read", BillingResourcePolicy.NotificationDeliveryFailure, societyId,
                "Invalid pagination.");
        var result = await notifications.ListEmailFailuresAsync(
            societyId, page ?? 1, pageSize ?? 20, cancellationToken);
        await Allowed(
            context, "Read", BillingResourcePolicy.NotificationDeliveryFailure, societyId);
        return Results.Ok(result);
    }

    private static ReportFilter Filter(
        string reportType, CivilDate? from, CivilDate? to, int? page, int? pageSize,
        string? sort, string? direction, int? financialYear)
    {
        var normalized = reportType.Trim().ToLowerInvariant();
        var defaultSort = normalized switch
        {
            "collection" => "paymentDate",
            "dues" => "dueDate",
            "payment-history" => "paymentDate",
            "defaulters" => "outstanding",
            "annual-maintenance-collection" => "flatIdentifier",
            "occupancy" => "flatIdentifier",
            _ => ""
        };
        return new ReportFilter(
            normalized, from, to, page ?? 1, pageSize ?? 20,
            (sort ?? defaultSort).Trim().ToLowerInvariant(),
            (direction ?? "desc").Trim().ToLowerInvariant(),
            financialYear);
    }

    private static SocietyAuthorizationRequest AuthRequest(
        HttpContext context, Guid societyId, string resource) =>
        new(Actor(context), societyId, resource, "Read", societyId);

    private static string Actor(HttpContext context) =>
        context.User.FindFirstValue("sub") ??
        throw new InvalidOperationException("An authenticated actor is required.");

    private static async Task<IResult> Denied(
        HttpContext context, string action, string resource, Guid societyId)
    {
        await AccessAudit.RecordAsync(
            context, Actor(context), action, resource, AuditOutcome.Denied, societyId, societyId);
        return Results.NotFound();
    }

    private static async Task<IResult> Invalid(
        HttpContext context, string action, string resource, Guid societyId, string detail)
    {
        await AccessAudit.RecordAsync(
            context, Actor(context), action, resource, AuditOutcome.Denied, societyId, societyId);
        return Results.Problem(statusCode: 400, title: "Invalid request.", detail: detail);
    }

    private static async Task Allowed(
        HttpContext context, string action, string resource, Guid societyId)
    {
        await AccessAudit.RecordAsync(
            context, Actor(context), action, resource, AuditOutcome.Allowed, societyId, societyId);
        context.Response.Headers.CacheControl = "private, no-store";
    }
}

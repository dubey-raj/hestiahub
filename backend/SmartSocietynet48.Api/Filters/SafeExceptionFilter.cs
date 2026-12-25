using System;
using System.Net;
using System.Net.Http;
using System.Web.Http.Filters;
using Microsoft.Data.SqlClient;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Payments;
using SmartSociety.Application.Reports;
using SmartSociety.Application.Residents;
using SmartSociety.Application.Societies;
using SmartSocietynet48.Api.Auditing;
using SmartSocietynet48.Api.Logging;

namespace SmartSocietynet48.Api.Filters
{
    public sealed class SafeExceptionFilter : ExceptionFilterAttribute
    {
        public override void OnException(HttpActionExecutedContext context)
        {
            if (context == null || context.Exception == null)
                return;
            var exception = context.Exception;
            ServerExceptionLog.Write(
                exception, context.Request, "ApiUnhandledException");
            if (exception is SocietyValidationException ||
                exception is ResidentValidationException ||
                exception is BillingValidationException ||
                exception is PaymentValidationException ||
                exception is ReportValidationException)
            {
                context.Response = HttpsHandler.Problem(
                    HttpStatusCode.BadRequest, "Invalid request.",
                    context.Request);
                RequestAudit.StageFailure(
                    context.Request, exception, "ValidationFailed");
                return;
            }
            if (exception is SqlException || exception is TimeoutException)
            {
                context.Response = HttpsHandler.Problem(
                    HttpStatusCode.ServiceUnavailable,
                    "The service is temporarily unavailable.",
                    context.Request);
                RequestAudit.StageFailure(
                    context.Request, exception, "InfrastructureUnavailable");
                return;
            }
            context.Response = HttpsHandler.Problem(
                HttpStatusCode.InternalServerError,
                "An unexpected error occurred.",
                context.Request);
            RequestAudit.StageFailure(
                context.Request, exception, "RequestFailed");
        }
    }
}

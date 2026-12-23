using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SmartSocietynet48.Api.Auditing;

namespace SmartSocietynet48.Api.Filters
{
    public sealed class PrivacySafeTraceHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            Trace.TraceInformation(
                "HTTP request completed; status={0}; trace={1}.",
                (int)response.StatusCode,
                RequestAudit.TraceId(request));
            return response;
        }
    }
}

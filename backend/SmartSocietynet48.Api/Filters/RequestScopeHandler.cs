using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SmartSocietynet48.Api.Configuration;
using SmartSocietynet48.Api.Infrastructure;

namespace SmartSocietynet48.Api.Filters
{
    public sealed class RequestScopeHandler : DelegatingHandler
    {
        private readonly CompatibilitySettings _settings;

        public RequestScopeHandler(CompatibilitySettings settings)
        {
            _settings = settings;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var services = new RequestServices(_settings);
            request.Properties[RequestServices.PropertyName] = services;
            try
            {
                return await base.SendAsync(request, cancellationToken);
            }
            finally
            {
                services.Dispose();
            }
        }
    }
}

# Research: Cross-Platform Deployment

## One public application origin

- **Decision**: The API serves the built frontend assets as well as existing `/api/` endpoints, using the same public HTTPS origin on both platforms. Limit SPA fallback to browser navigation and never convert missing APIs or assets into successful HTML responses.
- **Rationale**: The frontend already defaults to `window.location.origin`, sends credentials, and uses `/api/v1`; the backend requires HTTPS and secure, strict same-site cookies. One application avoids a new proxy or separate frontend server.
- **Alternatives considered**: Separate frontend and API origins, or an additional reverse proxy and frontend web server. They add origin, routing, proxy trust, and operations complexity without being required by the clarified specification.
- **Evidence**: `front-end/src/auth/SessionProvider.tsx`, `backend/SmartSociety.Api/Program.cs`, and [ASP.NET Core static files](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/static-files?view=aspnetcore-10.0). Static-file middleware can serve assets copied into the published web root at runtime; build-time asset discovery must not be assumed for files copied after publish.

## Windows hosting

- **Decision**: Host the combined published application in-process under IIS with the .NET 10 Hosting Bundle and an HTTPS binding.
- **Rationale**: This directly satisfies native IIS deployment without a container or a separately configured frontend host.
- **Alternatives considered**: IIS hosting a separate static site and proxying the API, or out-of-process hosting. Both add routing or proxy considerations and provide no required benefit here.
- **Evidence**: [Host ASP.NET Core on IIS](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/iis/?view=aspnetcore-10.0). The generated `web.config` and the IIS application pool identity are deployment inputs that require review.

## Linux image and TLS

- **Decision**: Use a root-level multi-stage Dockerfile and a standard Debian/Ubuntu-based .NET 10 ASP.NET runtime image with ICU and time-zone data. Serve direct Kestrel HTTPS using an externally mounted certificate, with external durable resources and a non-root runtime identity.
- **Rationale**: No frontend or build tools need to remain in the final image. Globalization and time-zone support preserve existing application behavior. Direct TLS avoids introducing a proxy in the supported baseline.
- **Alternatives considered**: Alpine or chiseled images without required globalization data, embedding certificates in the image, and a second reverse-proxy container. These either require additional compatibility work, expose credentials, or add unneeded infrastructure.
- **Evidence**: [.NET container images](https://learn.microsoft.com/en-us/dotnet/core/docker/container-images) and [ASP.NET Core container HTTPS](https://learn.microsoft.com/en-us/aspnet/core/security/docker-https?view=aspnetcore-10.0).

## Request origin and rate limiting

- **Decision**: Keep the existing HTTPS and client-IP rate-limit checks. Use direct HTTPS in the baseline and confirm the real client IP reaches the app on the actual IIS and container networks. Do not accept client-supplied forwarding headers as authoritative.
- **Rationale**: The application rejects non-HTTPS requests and partitions rate limits by `RemoteIpAddress`. A proxy or network translation may obscure either property.
- **Alternatives considered**: Trust all forwarded headers or disable HTTPS/rate limiting. Both weaken existing controls. A separately designed, explicitly trusted proxy is outside the baseline and requires its own approval and validation.
- **Evidence**: `backend/SmartSociety.Api/Program.cs`, `backend/README.md`, and [proxy and forwarded-header guidance](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0).

## Migrations and recovery

- **Decision**: Have an operator review and explicitly apply a release-specific EF migration script or equivalent artifact, separately from application startup. Back up the database, private documents, keys and certificates as a coordinated set before updates; retain the prior release.
- **Rationale**: This honors the user's decision and permits review of potentially destructive schema changes. The application does not currently have a design-time context factory, so its startup configuration must be handled when producing the artifact. `dotnet tool list --local` from `backend` confirms that the existing `dotnet-tools.json` manifest is discovered and lists EF 10.0.15; artifact generation itself remains an implementation review step.
- **Alternatives considered**: Automatic startup migration, unreviewed runtime schema changes, or an image that contains database credentials. These are inconsistent with the clarification or safe operations.
- **Evidence**: [Applying EF Core migrations](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying), `backend/README.md`, and `backend/SmartSociety.Infrastructure/Persistence/Migrations/`.

## Deployment configuration and readiness

- **Decision**: Treat public origin, allowed hosts, database connectivity, documents, data-protection keys, certificate paths and passwords, and signing configuration as externally supplied inputs. Require protected values and existing production checks; document optional society email configuration separately.
- **Rationale**: The application already validates several production settings and document operations require an existing private absolute path outside the content root. Development settings and proxy exceptions cannot serve as production defaults.
- **Alternatives considered**: Bundled credentials, a writable application directory, or enabling development authentication in production. These would expose data or violate existing controls.
- **Evidence**: `backend/SmartSociety.Api/Program.cs`, `backend/SmartSociety.Infrastructure/Documents/DocumentStore.cs`, and `backend/README.md`.

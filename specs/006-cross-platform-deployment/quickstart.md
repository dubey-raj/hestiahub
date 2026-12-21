# Deployment Quickstart and Operational Review

The specification is approved for implementation. Production access still requires the separate production-readiness and security review. Formal test-case planning remains deferred under the constitution.

## Prerequisites

- .NET 10 SDK, Node.js 22.12 or later in the Node 22 LTS line, frontend dependencies installed from the lockfile, restored .NET dependencies, and a prepared PostgreSQL service.
- A protected public HTTPS origin, certificate, production configuration, private document directory, data-protection key directory and certificates, as described in [shared operations](../../docs/deployment-operations.md).
- For Windows: a prepared IIS site, matching .NET 10 Hosting Bundle, HTTPS binding and restricted application-pool identity.
- For Linux: a prepared Linux container host with Docker-compatible tooling and a direct HTTPS listener.

## Build and prepare

From the repository root in PowerShell, publish Windows output to a **new** protected directory:

```powershell
.\scripts\publish-iis.ps1 -OutputPath C:\deploy\smart-society\release-001
```

The script builds the frontend and backend, excludes application settings from the publish output, and refuses an existing release path. Follow [Windows IIS deployment](../../docs/deployment-iis.md) to configure and activate the site.

For Linux, build the root-level image:

```sh
docker build --tag smart-society:release .
```

Follow [Linux deployment](../../docs/deployment-linux.md) for protected configuration, direct HTTPS, persistent mounts and startup. Do not copy secrets into the image or published release.

Before activating either path, prepare the external database and explicitly generate, review and apply the migration artifact as described in [shared operations](../../docs/deployment-operations.md). Take a coordinated recovery point before updating an existing installation. No application startup applies migrations.

## Operational review

For each prepared target, use the public HTTPS origin to open the frontend, sign in with an authorized account and reach an authorized society record. Confirm the application sees HTTPS and the actual client IP. Restart IIS or replace the container, then confirm the original persistent resources remain attached. Use synthetic, authorized data outside production. Follow the documented recovery procedure only with operator authorization and a coordinated backup.

## Recorded implementation results

- Backend Release build and the frontend production build succeeded; the frontend build reported an existing large-chunk warning.
- An isolated IIS publish produced the frontend and in-process `web.config`, with no published application settings or private key files.
- An isolated direct HTTPS review returned the frontend for browser navigation and 404 for an unknown API route and missing asset. Production-mode startup rejected a missing document directory; production application logs omitted message and exception details.
- A migration SQL artifact was generated with synthetic offline configuration; it was not applied to a database.
- The shared IIS service was not reconfigured. IIS-hosted authentication, client-IP and persistence review remains outstanding.
- No container CLI or running Linux container environment was available. Image build, Linux execution, image-layer inspection and container persistence review remain outstanding.
- Backup, restore and production-readiness/security approval were not performed.

# Deploy to Windows IIS

This deployment runs the frontend and backend together without containers. A prepared Windows server, approved specification, existing production-readiness review, and operator-managed SQL Server, storage, certificates and secrets are prerequisites.

## Prepare the host

1. Install IIS and the .NET 10 Hosting Bundle matching the published application. Create a dedicated IIS site and application pool using in-process ASP.NET Core hosting.
2. Bind the site to the public hostname and a valid HTTPS certificate. The frontend and `/api/` must use this same HTTPS origin.
3. Use a restricted application-pool identity. Grant read/execute access to the release directory and only the required access to the separate document directory, data-protection key directory and certificates. Keep private storage outside the release and web roots.
4. Configure the production settings in [shared operations](deployment-operations.md) using a protected configuration mechanism available to the worker process. Do not put secret values in `web.config`. Configure the exact allowed origin and allowed host.
5. Ensure the application receives the real HTTPS scheme and client IP. The existing per-client rate limits must not be bypassed or collapsed behind an untrusted proxy. The supported baseline has no additional proxy; do not enable unrestricted forwarded headers.

## Publish and activate

In a clean build workspace, use Node.js 22.12 or later in the Node 22 LTS line and .NET 10. Install frontend dependencies from `front-end/package-lock.json` with `npm ci` and restore the .NET solution dependencies before running the script. The publish script refuses local Vite environment files, clears inherited `VITE_*` values for the build, and requires a release output path that does not already exist. It does not publish `appsettings*.json`.

From the repository root in PowerShell, choose a new protected release path:

```powershell
.\scripts\publish-iis.ps1 -OutputPath C:\deploy\smart-society\release-001
```

Inspect the generated release and `web.config` for the expected in-process ASP.NET Core handler. Neither settings files nor private documents, keys or credentials belong in the release. Prepare or explicitly update the database as described in [shared operations](deployment-operations.md); startup does not apply migrations.

Back up the existing installation before updates. Coordinate an IIS maintenance window, point the site's physical path to the new release, and start the application. Retain the previous release and its coordinated recovery point. Do not overwrite or delete the existing release or persistent resources as an installation shortcut.

## Review and diagnostics

Use the public HTTPS address to open the frontend, sign in with an authorized account, and reach an authorized society record. Confirm the application sees HTTPS and the actual client IP. After an application restart, confirm existing records and authorized documents are still available. Keep configuration, IIS diagnostics and logs restricted; see [shared operations](deployment-operations.md) for missing-setting and dependency failures.

Production access remains blocked until the existing security and production-readiness review, confirmed SQL Server prerequisites, and separately approved behavioral and concurrency verification are complete. For rollback, use the coordinated recovery procedure rather than silently reverting schema or data.

## Implementation review

On 2026-12-21, an isolated release build produced the frontend, an in-process IIS `web.config`, and no application settings or private key files. A separate local HTTPS review confirmed frontend and API routing. The existing IIS service is shared and was not reconfigured; an isolated IIS site, authenticated database access, client-IP behavior and persistence after an IIS restart remain unverified.

# Deployment Interface Contract

## Browser and application

- Both targets expose one public HTTPS origin. `/api/` remains reserved for existing backend endpoints; request methods, authorization, response codes, cookies and antiforgery behavior remain unchanged.
- `/` and public frontend assets are served from the published frontend build. Supported browser-navigation paths may return the frontend entry document. Unknown API paths and missing assets must not return that document as a successful response.
- Private uploaded documents are available only through existing authorized backend endpoints, never directly from the public web root.
- Direct HTTP is not an accepted production substitute for HTTPS. The application must see the actual client IP for existing rate limits; do not enable unrestricted forwarded-header trust.

## Operator configuration

The operator provides these settings through protected deployment configuration, not committed files or image layers:

| Setting | Contract |
|---|---|
| `ConnectionStrings__Society` | Existing PostgreSQL connection; production authentication and remote TLS rules remain enforced. |
| `Authentication__Issuer`, `Authentication__Audience`, `Authentication__SigningKey` | Existing authentication identity and protected signing material. |
| `Authentication__EnableEndpoints` | Explicit production opt-in only after production-readiness review; never use the development-only unverified setting. |
| `AllowedOrigins__0`, `AllowedHosts` | Exact public HTTPS origin and explicit permitted hosts as required by the existing backend. |
| `Documents__RootDirectory` | Absolute existing private persistent directory outside the content and public roots. |
| `DataProtection__KeyDirectory`, `DataProtection__CertificatePath`, `DataProtection__CertificatePassword` | Persistent protected key directory and certificate material required by the existing production checks. |
| `Notifications__Email__Societies__<society-id>__*` | Existing optional per-society email configuration; credentials remain protected. |
| Linux HTTPS listener and certificate | Configure Kestrel HTTPS, including certificate path and protected password, without embedding credentials or certificates in the image. IIS uses its own HTTPS binding. |

All required paths must exist and be accessible to the actual service/container identity. Runtime configuration may contain secrets; operators must restrict access to configuration files, process inspection, host/container administration, and diagnostic output.

## Build, lifecycle and recovery

- Root `Dockerfile` builds the Linux application image from repository source and the frontend lockfile. The image contains no database, uploaded documents, private keys, or migration-on-start behavior.
- IIS deployment publishes both components into one application directory without requiring Docker. The Windows hosting bundle and IIS binding are host prerequisites.
- Operators explicitly apply a reviewed database migration artifact before activation. Startup, restart, image build, and container replacement do not apply migrations.
- Database, document files, keys, certificates, and signing configuration persist outside the application and are included in coordinated backup and recovery. Stop or coordinate writes while obtaining a consistent recovery point.
- Startup/configuration failures and dependency outages must be visible to operators without disclosing secrets, private data, or sensitive database diagnostics.

See [data-model.md](../data-model.md) for relationships and [quickstart.md](../quickstart.md) for the operator workflow.

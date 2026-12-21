# Data Model: Deployment Resources

This feature does not change application tables, record lifecycles, retention, or authorization. The following are operational resources, not new database entities.

## Deployment configuration

| Field | Rule |
|---|---|
| Public origin and allowed host | One HTTPS scheme, host and port for both frontend and backend; configured browser origin must match. |
| Database connection | External existing PostgreSQL; protected credentials; production remote connections use certificate verification as required by the existing application. |
| Authentication settings | Existing issuer, audience, signing key, and production endpoint opt-in; production checks remain enabled. |
| Documents root | Existing absolute private directory outside the application content root; accessible to the application identity and persisted separately. |
| Data-protection key root | Existing absolute persistent directory, protected and writable only as required by the application identity. |
| Data-protection certificate | Existing protected certificate with private key and password, accessible to the application identity; required by the existing production opt-in. |
| HTTPS certificate | Valid externally supplied certificate and private key for the public hostname; bound in IIS or mounted for the Linux listener. |
| Optional email settings | Existing per-society settings supplied securely only when email delivery is enabled. |

## Persistent resource set

The database contains society records, financial records, authorization state, document metadata, and audit history. Private document files are referenced by that metadata. Data-protection keys and their certificate support protected application state. The signing configuration and relevant certificate passwords must be recoverable through the operator's secret-management process.

Database, documents, and key material must remain accessible after restart or container replacement. Their backup and restore must be coordinated; a database-only backup cannot reconstruct missing documents or protected keys. Backups and recovery material inherit at least the source resources' access restrictions and retention policy.

## Deployment release

| Field | Rule |
|---|---|
| Application artifact | Versioned IIS publish directory or container image; includes only public frontend build output and backend release files. |
| Schema version | The migration state expected by the release, applied explicitly by an authorized operator. |
| Configuration references | Environment-specific settings and secret references, not embedded secret values. |
| Recovery point | Coordinated protected database, document, key and certificate backup, plus a prior compatible release. |

Lifecycle: prepare release and backup → explicitly apply reviewed database update → activate release → operate. If activation fails, the operator assesses schema compatibility and may restore the coordinated recovery point and previous release. Recovery can discard writes after the backup; it must not run automatically or silently.

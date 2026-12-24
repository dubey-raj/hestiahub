# Deploy in a Linux Container

The root `Dockerfile` builds one application image containing the frontend and backend. A prepared Linux container host, approved specification, existing production-readiness review, and operator-managed SQL Server, storage, certificates and secrets are prerequisites.

## Prepare resources

1. Provide a valid HTTPS certificate with private key for the public hostname. Direct Kestrel HTTPS is the supported baseline; do not require a separate proxy.
2. Provide an external SQL Server service reachable from the container using a hostname that matches its server certificate. `localhost` inside the container refers to the container, not the database host. Configure production credentials, certificate verification and any required CA certificate as described in [shared operations](deployment-operations.md).
3. Create persistent private host directories for documents and data-protection keys, and protect the data-protection certificate and HTTPS certificate. Grant the image's non-root application identity the minimum access needed. Keep all of these resources outside the image and application directory.
4. Prepare a restricted runtime environment file or equivalent secret store. It must include the settings from [shared operations](deployment-operations.md), including the exact public HTTPS origin and allowed host, plus these container paths:

   ```text
   ASPNETCORE_ENVIRONMENT=Production
   ASPNETCORE_Kestrel__Certificates__Default__Path=/run/secrets/tls.pfx
   ASPNETCORE_Kestrel__Certificates__Default__Password=<supply securely>
   Documents__RootDirectory=/var/lib/smartsociety/documents
   DataProtection__KeyDirectory=/var/lib/smartsociety/keys
   DataProtection__CertificatePath=/run/secrets/data-protection.pfx
   ```

   Supply the remaining required settings and both certificate passwords securely; do not use literal placeholders. Restrict access to the environment file and container administration. Docker inspection can reveal environment values.
5. Ensure the chosen direct container networking preserves the real client IP for the existing per-client rate limits. If it does not, do not enable production access until a trusted alternative is separately designed and approved. Do not trust arbitrary forwarded headers.

## Build and run

From the repository root on the build host:

```sh
docker build --tag smart-society:release .
```

The build context excludes local application settings and private files. The image contains no database, document store, certificates, or automatic migration step. Review the image contents and layers before deployment.

After explicitly preparing or updating the database using [shared operations](deployment-operations.md), the following Linux shell example starts the application. Set each path variable to a protected absolute host path; the environment file contains secrets and must not be committed or printed. Host paths used in these `--mount` arguments must not contain commas.

```sh
docker run --detach --name smart-society \
  --publish 443:8443 \
  --env-file "$SMART_SOCIETY_CONFIG" \
  --mount "type=bind,src=$DOCUMENTS_DIR,dst=/var/lib/smartsociety/documents" \
  --mount "type=bind,src=$KEYS_DIR,dst=/var/lib/smartsociety/keys" \
  --mount "type=bind,src=$TLS_CERT,dst=/run/secrets/tls.pfx,readonly" \
  --mount "type=bind,src=$DATA_PROTECTION_CERT,dst=/run/secrets/data-protection.pfx,readonly" \
  smart-society:release
```

Ensure the SQL Server certificate chain is trusted by the container's operating system. Verify that every mount is accessible to the non-root identity; directory existence alone is insufficient. Use a valid external certificate and do not disable database or HTTPS certificate verification.

## Review and replacement

Inspect container status and protected diagnostics, then use the public HTTPS address to open the frontend, sign in with an authorized account and reach an authorized society record. Confirm the application sees HTTPS and the actual client IP. When replacing the container, attach the same protected document and key directories and the same required certificates and signing configuration; verify existing records and authorized documents remain available. Database updates remain explicit and separate.

Keep the previous image and a coordinated recovery point. See [shared operations](deployment-operations.md) for missing-setting errors, dependency failures, migration, backup and recovery. Production access remains blocked until the readiness and security review, confirmed SQL Server prerequisites, and separately approved behavioral and concurrency verification are complete.

## Implementation review

On 2026-12-21, no container CLI or running Linux container environment was available in the implementation workspace. The image build, image-layer inspection, Linux startup, client-IP behavior, authenticated access and container recreation remain unverified and must be reviewed on a prepared Linux host.

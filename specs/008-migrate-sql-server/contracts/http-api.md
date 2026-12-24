# HTTP API Compatibility Contract

The migration does not introduce a new API version or change client behavior. The
existing [HTTP route and wire contract](../../007-net48-api-compatibility/contracts/http-api-compatibility.md)
remains the baseline for both hosts, including `/api/v1` routes, JSON shapes, dates,
status codes, authorization, error responses, files, sessions and antiforgery behavior.
Confirm it against current code during implementation; that prior inventory alone is
not evidence of current runtime parity.

- Role and society authorization must be enforced before access and before replaying
  an existing financial outcome.
- New writes through either host must be visible through the other, subject to the
  existing permissions and transaction boundaries.
- Financial submissions, audit writes and financial mutations retain atomic outcomes;
  post-commit notification behavior remains unchanged.
- Database errors must produce safe existing operational-error behavior without
  exposing connection strings, SQL, personal data or infrastructure details.
- Existing external administrator provisioning is a deployment dependency, not a new
  public registration endpoint or a default administrator account.

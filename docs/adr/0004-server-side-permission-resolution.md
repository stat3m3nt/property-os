# ADR-0004: Resolve Organization Permissions Server-Side

- **Status:** Accepted
- **Date:** 2026-11-28
- **Deciders:** Andrew Evboifo
- **Related:** ADR-0001, ADR-0002, ADR-0003, `docs/07-api-design.md` (section 3, JWT claims), `docs/08-agile-sprints.md` (Sprint 2), `supabase/migrations/20261003190840_enable_rls_policies.sql`

## Context

`docs/07-api-design.md` and the Sprint 2 plan in `docs/08-agile-sprints.md` describe a
Supabase custom access token hook that writes `org_id`, `role`, `permissions` and
`session_id` into the JWT, with a Definition of Done line that says each user's JWT
carries correct claims. ADR-0002 (2026-10-17) chose differently: the active organization
comes from the `X-Organization-Id` header, membership is checked against the database, and
permissions are resolved server-side per user and organization. ADR-0002 calls the hook
"optional". The implementation follows ADR-0002 and is verified: the middleware, the
transaction-local `app.current_org_id`, the RLS policies and the database-backed tests all
exist. Sprint 2 adds users in several organizations, an organization switcher on mobile,
and session revocation, so the two designs now need an explicit choice. ADR-0003 also
limits privileged database paths to a small, tested allow-list.

## Options considered

1. **Custom access token hook (as described in the docs).**
   - Pros: the token is self-describing; fewer permission lookups per request.
   - Cons: a token carries one organization, so switching needs a token refresh; claims
     stay stale until the token expires, so role changes, removals and session revocation
     lag; the API still has to verify membership and set the RLS context on every request,
     so the database lookup is not removed; the hook is another privileged function that
     reads across tenants, runs as a Supabase role and needs its own grants and tests;
     a slow or failing hook affects every login.
2. **Resolve permissions on the server for each request (current direction).**
   - Pros: revocation takes effect on the next request; multi-organization users work
     without token refreshes; one source of truth in the database; no coupling to
     Supabase hook configuration; fully testable with the PostgreSQL integration suite.
   - Cons: a permission lookup per request (reducible with a short cache); the client
     cannot read permissions from the token, so the UI needs an endpoint for them.
3. **Hybrid: hook only for non-authoritative extras such as `session_id`.**
   - Pros: cheaper session checks.
   - Cons: still needs the hook function. Deferred until measurements justify it.

## Decision

We will not build `custom_access_token_hook` in Sprint 2. An `IPermissionResolver` will
return the effective permissions for the authenticated user in the organization already
verified by `OrganizationContextMiddleware`, reading roles and permissions from the
database. No authorization decision reads permission, role or organization claims from the
token. Session revocation will be checked on the server using the session identifier that
Supabase access tokens already carry. If the lookup becomes a measurable cost, we will add
a short per-user-and-organization cache that is invalidated when roles or memberships
change.

## Consequences

- **Positive:** immediate revocation; correct multi-organization behavior; one fewer
  privileged cross-tenant function; the Sprint 2 slices do not depend on hook setup.
- **Negative / trade-offs:** a permission query on each request until a cache exists; the
  web and mobile apps need an endpoint that returns the caller's effective permissions for
  UI gating; the design documents need amending.
- **Follow-ups:** amend `docs/08-agile-sprints.md` (the hook task, "wire the middleware to
  real claims", the Definition of Done line, risk R1 and the hook latency row) so it says
  "each user's effective permissions resolve correctly for the organization they act in";
  amend section 3 of `docs/07-api-design.md` (claims schema and sequence diagram); build
  the resolver as slice 1 of Sprint 2; revisit this decision if request latency or a
  client need for token-readable permissions appears.

## Verification

- Unit tests for the resolver: role to permissions, global system roles versus
  organization roles, soft-deleted users, and the same user in two organizations.
- An integration test on PostgreSQL, running as the runtime role, shows that removing a
  membership or changing a role takes effect on the next request.
- A token that carries a forged `permissions` claim does not gain access.
- A request missing a required permission returns 403 `INSUFFICIENT_PERMISSION` in the
  standard error envelope.
- A real Supabase access token is inspected once to confirm it contains the session
  identifier claim that revocation relies on.
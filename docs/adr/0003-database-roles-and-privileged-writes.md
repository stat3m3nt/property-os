
# ADR-0003: Runtime database role, migration identity, and privileged writes through `SECURITY DEFINER` functions

- **Status:** Accepted
- **Date:** 2026-11-13
- **Deciders:** Andrew Evboifo
- **Related:** `docs/07-api-design.md` (section 8, least privilege for the service-role key), `docs/08-agile-sprints.md` (Sprint 2), ADR-0002, `supabase/scripts/bootstrap-api-role.sql`, `supabase/scripts/verify-api-role.sql`, `supabase/migrations/20261003190840_enable_rls_policies.sql`, `supabase/migrations/20261016120000_revoke_default_client_privileges.sql`

## Context

Row-level security (RLS) only protects data if the API connects using a database role that is subject to RLS.

Until 2026-11-13, the staging API connected as `postgres`, which bypasses RLS under the current table ownership and policy configuration. It now connects as `propertyos_api`, a role with `LOGIN`, `NOSUPERUSER`, and `NOBYPASSRLS` attributes. This role owns no tables, has no `CREATE` privilege on the `public` schema, and has only the table privileges explicitly listed in the bootstrap script. Tables are owned by `postgres`. No default privileges grant access to `propertyos_api`, so every new table requires explicit grants.

Sprint 2 requires writes that occur before an organization context exists:

- Creating an organization during signup.
- Creating the corresponding `Users` row for a new Supabase Auth user.
- Creating a pending user for an invitation.

The Sprint 1 policies deliberately do not permit these operations through ordinary API queries: `organizations` and `users` have no INSERT policies, and `propertyos_api` has no direct INSERT privilege on those tables.

Section 8 of `docs/07-api-design.md` also states that the Supabase service-role key, which bypasses RLS, must not be accessible from request-scoped controller code. The existing documentation does not yet define how these pre-tenant writes should be performed.

EF Core migrations are applied manually as `postgres`, either from a developer machine or through a CI deployment step. The API does not execute DDL, and the Docker image does not run migrations at startup.

## Options considered

1. **Run the API, or a second connection, as `postgres` or with the service-role key.**
   - Pros: No new database objects; every write works without additional database functions.
   - Cons: Bypasses RLS for the code path handling some of the most sensitive writes; directly contradicts section 8; a SQL injection or similar vulnerability could expose data across all tenants.

2. **Introduce a second, narrowly privileged database role and connection (for example, `propertyos_provisioner`).**
   - Pros: No business logic needs to live in SQL; privileges can be explicitly assigned.
   - Cons: Requires another credential to store, rotate, and manage connection pooling for; introduces a second `DbContext` or connection path; the role would still need INSERT privileges across several tables.

3. **Add permissive RLS policies for inserts without an organization context.**
   - Pros: Keeps the write logic in C#; does not require database functions.
   - Cons: Introduces exceptions for missing organization context into tenant tables, creating additional opportunities for fail-open behavior and problems involving empty-string settings. Multi-table inserts would also require chained policies that are harder to reason about and test.

4. **Maintain a small allow-list of `SECURITY DEFINER` functions callable only by `propertyos_api`.**
   - Pros: Each privileged operation is a single, atomic, reviewable, and testable database operation; tenant tables retain strict RLS policies without pre-tenant exceptions; no additional credential is required; consistent with section 8 because request-scoped code does not use a bypass credential. Supabase's access-token hook also uses a privileged PostgreSQL function, demonstrating that this pattern is compatible with the platform.
   - Cons: Some business logic lives in SQL; function bodies are security-critical and require careful handling of the search path, privileges, authorization, and input validation.

## Decision

We will use option 4.

- The runtime API connects only as `propertyos_api`. Database migrations run as `postgres` from a developer machine or a CI deployment step, never through the API connection.

- Tenant context remains as defined in ADR-0002: it is established using a transaction-local `set_config`. A helper function, `app_current_org_id()`, will return:

  `NULLIF(current_setting('app.current_org_id', true), '')::uuid`

  This returns `NULL` when the setting is absent or empty, while invalid non-empty UUID values continue to raise an error. The helper was introduced in its own migration (`20261116120000_add_app_current_org_id.sql`) and is used consistently by the RLS policies.

- Writes that must occur before an organization context exists will go through `SECURITY DEFINER` functions owned by `postgres`. The initial allow-list contains `app_create_organization`, which creates the organization, its settings, the creator's `Users` row if one does not already exist, and the creator's Owner membership as one atomic database operation.

- The `app_create_organization` function must validate its inputs and enforce the intended provisioning rules. In particular, it must not allow an existing inactive, suspended, or deleted user to be treated as an eligible creator. The API is responsible for deriving the acting user's Supabase Auth ID from the verified JWT `sub` claim; this ID must never be accepted from the request body. The function must also ensure that the supplied user identity corresponds to an eligible Supabase Auth user according to the application's provisioning rules.

- Adding another privileged function requires a PR that updates this allow-list, the corresponding grants, and the tests. Invitations, session writes, and login-attempt writes will be assessed individually when those stories begin.

- Every privileged function must:
  - Pin `SET search_path = ''` and schema-qualify all referenced database objects.
  - Avoid dynamic SQL.
  - Accept the acting auth user ID as a parameter supplied by the API from the verified JWT `sub` claim, never from a request body.
  - Validate inputs and enforce the operation's authorization and business rules.
  - Have `EXECUTE` revoked from `PUBLIC`, `anon`, and `authenticated`, and granted only to `propertyos_api`.

- Table privileges remain explicitly granted in migrations. Any migration that introduces or changes a grant must also update `supabase/scripts/verify-api-role.sql` in the same PR.

- Request-scoped code must never use the Supabase service-role key. How the Supabase invite-link API, which requires that key, will be called is a separate architectural decision.

## Consequences

- **Positive:** The API database credential cannot independently bypass RLS; privileged writes are limited to a small set of named, testable operations; tenant policies remain free of exceptions for missing organization context; no additional database credential is required.

- **Negative / trade-offs:** Signup logic is split between C# and SQL. Functions owned by `postgres` execute with the owner's privileges and can bypass RLS on tables they own when RLS is not forced. Their bodies must therefore be reviewed and tested as security-critical code. EF Core does not directly map these functions, so Infrastructure will call them using parameterized SQL behind an Application-layer interface.

- **Follow-ups:**
  - [x] Introduce `app_current_org_id()` and update the Sprint 1 RLS policies (`20261116120000_add_app_current_org_id.sql`).
  - Implement `app_create_organization` and its integration tests in Sprint 2.
  - Decide how the Supabase invite-link API will be called without exposing the service-role key to request-scoped controller code.
  - Revisit this approach if the allow-list grows beyond a handful of functions or a function requires logic that is awkward to implement safely in SQL.

## Verification

- `supabase/scripts/verify-api-role.sql` must pass in every environment. It verifies role attributes, table ownership, RLS configuration, absence of `CREATE` privileges on `public`, explicit table grants, and the absence of unintended default privileges.

- PostgreSQL integration tests, executed using the `propertyos_api` role, must demonstrate that:
  - Direct INSERT attempts against `organizations` and `users` are denied.
  - Each allow-listed function succeeds for its intended use case.
  - Calls to privileged functions by `anon` and `authenticated` are denied.
  - A user cannot create an organization on behalf of another user by supplying an arbitrary auth user ID.
  - Invalid inputs and ineligible user states are rejected.
  - Organization creation either completes all intended writes or leaves none of them committed.

- A query or automated test must enumerate every `SECURITY DEFINER` function in the `public` schema and fail if a function is missing from the allow-list, lacks a pinned empty `search_path`, or is executable by `PUBLIC`, `anon`, or `authenticated`.

- The migration review checklist must include explicit privilege grants, an updated verification-script entry, and an isolation/security test for every new privileged operation.

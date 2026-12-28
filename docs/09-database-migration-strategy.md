# Database Migration Strategy

## 1. Overview

PropertyOS uses Entity Framework Core (EF Core) migrations to manage incremental changes to its PostgreSQL database hosted on Supabase.

Migrations provide version-controlled database schema changes and maintain consistency between the application's EF Core data model and the deployed database.

## 2. Migration History

The following migrations have been recorded in the Supabase database's `__EFMigrationsHistory` table.

| Migration | Description |
|---|---|
| `20260821141457_InitialCreate` | Initial EF Core migration. Generated when PostgreSQL connectivity and database health checks were introduced. |
| `20260826225009_VerifyDomainModel` | Establishes the initial mapped domain model baseline. |
| `20260827123107_AddRowLevelSecurityScaffolding` | Introduces database scaffolding for Row-Level Security (RLS). |
| `20261120010520_AddRoleIntegrityConstraints` | Adds database constraints supporting role integrity. |

### 2.1 Initial Migration

The initial migration, `20260821141457_InitialCreate`, was generated in commit:

`cf85a6a08746cc8ce3bbfc7fc0131683ae85421c`

At the time it was generated, no domain entities had been mapped into the EF Core model. Consequently, EF Core generated an empty migration with no operations in its `Up()` or `Down()` methods.

The migration is retained as part of the historical migration sequence and is recorded in Supabase's EF Core migration history.
### 2.2 Pending Local Migration

The following migration has been generated and is present in the repository but has not yet been applied to Supabase:

| Migration | Description | Status |
|---|---|---|
| 20261225124523_AddOrganizationSettings | Creates organization settings persistence, constraints, and RLS policies. | Generated locally; not deployed. |

Do not include pending migrations in the applied migration history until they have been successfully applied and verified in the target database.

## 3. Migration Workflow

Database schema changes must follow a controlled migration workflow.

1. Update the relevant domain entities and EF Core configurations.
2. Generate a new migration using the EF Core CLI.
3. Review the generated migration and verify that its operations accurately represent the intended schema changes.
4. Review the updated EF Core model snapshot.
5. Build the solution and run the relevant automated tests.
6. Apply the migration to the appropriate database environment using migration credentials.
7. Verify that the migration was successfully applied.

### 3.1 Generating Migrations

Example command:

```powershell
dotnet ef migrations add AddOrganizationSettings `
    --project src/PropertyOS.Infrastructure `
    --startup-project src/PropertyOS.Api `
    --output-dir Data/Migrations
```

### 3.2 Applying Migrations

Migrations must be applied using the appropriate database migration credentials.

The application's restricted runtime database role must not be used to perform schema migrations.

Migration execution must preserve existing database security policies and tenant-isolation guarantees.

For migrations that reference Supabase helper functions or other database objects created outside EF Core migrations, those dependencies must exist before the EF Core migration is applied.

For example, `20261225124523_AddOrganizationSettings` creates RLS policies that call `public.app_current_org_id()`. The Supabase migration that creates this helper function (`20261116120000_add_app_current_org_id.sql`) must therefore be applied before the organization settings migration.

## 4. Migration Guidelines

The following guidelines apply to all database schema changes:

- Never modify or delete migrations that have already been applied to a deployed database.
- Generate new migrations for subsequent schema changes.
- Review every generated migration before applying it.
- Keep the EF Core model snapshot synchronized with the current model.
- Preserve existing Row-Level Security (RLS) policies and tenant-isolation guarantees.
- Use dedicated migration credentials rather than the restricted application runtime role.
- Verify migration history after applying changes.
- Ensure database changes remain consistent with the documented database design.

## 5. Database Security Considerations

PropertyOS uses PostgreSQL Row-Level Security to enforce tenant isolation.

Database migrations must not inadvertently weaken or bypass these protections.

In particular:

- RLS policies must remain enabled and correctly configured.
- Tenant-scoped database operations must continue to respect the organization context.
- The application's runtime database role must retain its restricted permissions.
- The propertyos_api role is exclusively for application runtime access and must not perform schema migrations.
- Use the privileged Supabase postgres database role for schema migrations through a controlled development or deployment workflow.
- Schema changes involving organization-owned entities must preserve the appropriate relationships and constraints.

## 6. Source of Truth

The following documents and components define the database implementation:

| Resource | Responsibility |
|---|---|
| `docs/06-database-design-v2.dbml` | Logical database schema, tables, relationships and constraints. |
| `docs/07-api-design.md` | API endpoints, contracts and application behavior. |
| EF Core entity configurations | Physical database mapping and constraints. |
| `Data/Migrations/` | Version-controlled database schema changes. |
| `PropertyOsDbContextModelSnapshot.cs` | Snapshot of the EF Core model used for migration generation. |

Changes to the database model should be reflected in the relevant design documentation and EF Core implementation.
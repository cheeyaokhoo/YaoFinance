# YF-R1 | Single-Owner authentication design

**Proposal only.** Close S1–S3 from the [audit](YF-R1-system-audit.md) before any internet exposure. Preserve financial entities and calculations. No financial UserId, tenant filtering, roles, registration, invitations, admin UI or public recovery.

## Access inventory

Counted 42 PageModels with 48 GET and 34 POST methods including named handlers. Protect each page as a unit, including default Index aliases, route parameters, HEAD requests, direct handler URLs and AJAX. Within each folder below, CRUD means Index GET and Create, Edit and Delete GET/POST. Edit and Delete take an integer id.

| Route family | Required Owner access |
|---|---|
| / and /Index | Dashboard GET |
| /Accounts | CRUD, Details GET by id, Delete POST Archive |
| /Expenses | CRUD and Create POST Recognize including provider usage |
| /Income, /Budget, /Assets, /Investments, /Liabilities, /SavingsPlans | CRUD for each |
| /RecurringTransactions | CRUD and Index POST Toggle and ProcessDue |
| /Transfers/Create | GET and POST |
| /Transactions, /NetWorth | GET reports, all query and search variations |
| /Excel | Index GET, GET Template, ExportTransactions, ExportAccounts, ExportBudgets, ExportAssetsAndLiabilities and ExportNetWorth, POST Upload and Confirm |
| /WeatherForecast | Sample controller GET. Protect by default until removed. No financial API controller found. |
| /openapi/{documentName}.json | Development mapping only. Keep absent in production and protect if enabled locally. |
| Receipt files | Existing /uploads paths bypass endpoint policies. Replace with an Owner-only download by expense id. |

Shared layout and form partials render within pages. Only audited CSS, JavaScript and any future public presentation assets may be served anonymously. No standalone financial static report found in current wwwroot. Excel responses are generated on demand.

## Minimal integration

1. Use matching ASP.NET Core Identity EF stores with a dedicated OwnerIdentityDbContext and separate migration history in the approved database. Use IdentityUser with IdentityUserContext, AddIdentityCore, EF stores, SignInManager, Identity application cookie and default token providers. Omit role stores and scaffolded public Identity UI. Keep FinanceDbContext and its provider snapshots independent. Review generated DDL for accidental finance changes.
2. Require a non-null constant OwnerSlot on the Identity user row with a database check limiting it to 1 and a unique index. A count check alone races. The only creation path is the CLI. Refuse a second account even under concurrent initialization. Fail closed on missing, ambiguous or mismatched Owner state. Require the authenticated subject to match the sole row and validate its security stamp on each request. Reject invalid principals and never create an Owner at web startup.
3. Configure the default and fallback authorization policies to require the Owner. Apply them to Razor Pages and controllers and verify endpoint metadata. Order trusted scheme handling, production error handling, HTTPS/HSTS, public-only assets, routing, authentication, endpoint rate limiting, authorization and endpoint execution. Login GET/POST is the sole anonymous application flow. Use a generic error response without a redirect loop. Return 401/403 for API, recognition and download clients, local login redirects for browser pages.
4. Put originals and drafts outside every web and publish root. Inventory and copy existing receipts with integrity checks and a reversible path map before switching references. Use a canonical private path from the stored reference, validate containment and media type, serve only attached files with no-store and nosniff. Deny stale static URLs at IIS and app level. Keep draft references server-side and expire abandoned drafts. Cleanup must account for simultaneous reuse and existing references. Defer physical deletion until safe. Never delete a reused original on failed recognition.

## Owner lifecycle

- Proposed CLI verbs owner init and owner reset-password run in a short-lived process before web host or worker startup. Require an authorized OS/operator context, explicit environment and database target, verified encrypted connectivity, schema version and non-secret target confirmation. No default account, automatic migration or command-line passwords. Prompt twice with echo disabled. Use a long unique passphrase, proposed minimum 15 characters, allow password managers and long inputs.
- Init verifies zero users, uses UserManager.CreateAsync under the database constraint, and rolls back on conflict. Recovery requires exactly one user. Generate and consume the Identity reset token in memory, check the result, clear lockout and failed attempts, ensure stamp rotation and revoke existing sessions. Record only operation, time and outcome. Do not print tokens, hashes, passwords or database details. Rehearse from a trusted workstation if hosted shell access is unavailable. Require an approved secure database access channel first.
- Login uses PasswordSignInAsync with lockoutOnFailure, generic failures, local return URLs only and a per-source throttle based on trusted client address. Proposed five failures trigger 15 minutes of lockout. Rate-limit before expensive verification and test intentional lockout recovery. Logout is POST with SignOutAsync. Password change requires current password via ChangePasswordAsync, stamp invalidation and fresh sign-in. Disable public reset and external login endpoints.
- Use a host-only __Host- prefixed cookie, Path=/, Secure always, HttpOnly and SameSite=Lax. Proposed nonpersistent session ticket expires in eight hours. Remember Me is unchecked by default and explicitly issues a persistent 14-day ticket. Use absolute limits without sliding renewal. Protect and persist Data Protection keys across recycles with an application-specific discriminator. Isolate environments. Test revocation even for remembered cookies.
- Retain Razor Pages antiforgery validation on every POST including login and logout. Verify the existing receipt-upload.js RequestVerificationToken header and multipart forms. No state changes on GET. Keep private pages and workbooks out of caches. Scope import previews to the current session, expire on logout/recovery and revalidate selections at confirmation.
- The worker has no interactive user. Run only for an initialized, enabled instance with the approved database and no maintenance hold. Disable during CLI, provisioning, restore and cutover. Preserve scheduled operation while the Owner is signed out. Require authorization and antiforgery for manual processing. Test manual/worker overlap and duplicate prevention.

## R2 evidence required

Enumerate endpoints and compare to the inventory in CI. Exercise anonymous, wrong-subject, expired, valid and revoked sessions. Assert denial before database mutation, file access, preview creation or provider invocation. Test missing/invalid antiforgery tokens, return URL handling, throttle, concurrent init, reset, both cookie lifetimes, recycle, stale paths and duplicate image references. Verify zero finance schema or record changes from Identity migration on a synthetic copy. Approve the CLI access path and session policy before implementation.

Reference guidance from Microsoft covers [Identity configuration](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0) and [Data Protection persistence](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0).

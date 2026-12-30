# YF-R2 | Single-Owner implementation

**Complete with explicit limitations.** Ready for Owner review. No R3 implementation, production connection, Git history changes or publication.

## Delivered

- S1 — IdentityCore with a dedicated IdentityUserContext, separate provider migrations and __OwnerHistory. A fixed primary key and database check permit only one Owner. CLI initialization refuses existing users. No registration, roles, invitations or financial ownership columns.
- Global authenticated fallback covers pages, handlers, reports, Excel, controller routes and downloads. Login is anonymous, CSS and JS are public. Razor antiforgery remains enabled. Logout and password change use POST. Five failures lock login for 15 minutes. Secure HttpOnly SameSite=Lax cookie, eight-hour session or persistent 14-day Remember Me, absolute expiry. Each request checks the Owner ID and security stamp. Password changes and CLI resets invalidate prior sessions.
- S2–S3 — Receipts use random names under App_Data/receipts, outside wwwroot. Only authenticated requests matching a stored expense reference can download. Filename, signature, extension, size (10 MiB) and identifier checks apply. Recognition saves after success. Expense edits retain the reference and deletion never unlinks shared files. Unattached files remain on disk until reviewed cleanup. Legacy public paths are unsupported. No historical conversion requested.
- S4 remains open. Historical ZIP contents were not viewed or changed. Keep publication blocked pending private Owner classification.
- F1–F4 — Canonical expense type on edit, archived account rejection at workbook preview and confirmation, both recurring account references checked before deletion, two-decimal validation on bound financial amounts alongside workbook checks. Nested EF relationships excluded from form binding. No finance schema changes.
- S5 — Removed AI payload and receipt-path logging. Filtered EF, HTTP client and request diagnostic categories. Generic exception responses retain a correlation identifier in logs. Verify host-level logs separately.
- Q2 — EF and Identity 10.0.16 on net10.0, OpenAPI library 2.7.5. SQL provider now supplies SqlClient 6.1.8. Resolved native SQLite 2.1.14 and Pkcs 10.0.13. NuGet vulnerability scan including transitive packages reported none for either project.

## Local Owner setup

From the repository root in PowerShell, use the default development database without a connection override. Ensure a trusted HTTPS development certificate. EF design factories use their own connection defaults. For custom databases explicitly target the same database for both contexts and runtime.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
dotnet ef database update --context FinanceDbContext
dotnet ef database update --context OwnerContext
dotnet run --no-launch-profile -- owner init
dotnet run --launch-profile https
```

Open https://localhost:7088/Login. The fixed Owner needs only a password. Enter it twice in an interactive terminal with input hidden. Use at least 12 characters including uppercase, lowercase, digit and symbol. No default password. For recovery stop the local app and run in the same environment and directory.

```powershell
dotnet run --no-launch-profile -- owner reset-password
```

Restrict shell and database access to the Owner. The CLI runs without starting web hosting or the worker. Reset clears lockout. Protect the target configuration and never pass passwords as arguments.

## Verification and limitations

- Solution restore and build succeeded with zero warnings and errors. The focused xUnit suite passed 23/23 with no skips. Fresh temporary SQLite migrations, HTTPS test-host sign-in, anonymous denial, lockout, reset, password change, logout, receipt access and sharing, archives, Excel, precision, balances and recurring idempotence were exercised. CLI service logic ran in tests. Interactive terminal entry remains manual.
- EF reported no pending model changes for FinanceDbContext, OwnerContext, SqlServerFinanceDbContext and SqlOwnerContext. CLI 10.0.12 emitted a version notice against runtime 10.0.16. InitialOwnerContext and InitialSqlOwnerContext are new. Existing finance migrations unchanged.
- First LocalDB run was interrupted and only Identity tables were observed on inspection. Finance migration retry succeeded. An independent fresh LocalDB run then applied SQL finance followed by SQL Identity successfully, 18 tables and one entry in each migration history. Loopback Kestrel with Production configuration pointing only at LocalDB returned 200 for login and 302 for anonymous Excel. No hosted validation. Two synthetic YaoR2_ LocalDB databases were left in place.
- Manual acceptance before release: exercise interactive init, repeated init and reset, browser restart and Remember Me, password revocation in another browser, private receipt upload and retrieval with an approved provider, and workbook export/import. Verify SQL Server authenticated workflows, IIS HTTPS, durable private key and receipt storage, backup restore, restart behavior and log redaction. No live AI request was made.
- R3 must verify fresh packaging, retained file policy, host permissions and access to the CLI. The worker runs at startup and hourly independently of sign-in. Keep it stopped during initialization and maintenance. Session-bound Excel previews, an explicit worker maintenance switch and full host checks remain outside this lightweight pass. R1 F5–F7 remain follow-ups.

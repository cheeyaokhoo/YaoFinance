# YF-R1 | Existing system audit

**Hold V1.0.** Local main at e80d3ff matched the local origin/main tracking ref. Initial git status -sb was clean. This review covers current source, local reachable history and limited runtime checks. No hosted state or Owner ledger was inspected. See the [access design](YF-R1-authentication-design.md), [hosting assessment](YF-R1-production-readiness.md) and [release gates](YF-V1.0-release-roadmap.md).

## Repository and architecture

Iris project.slnx contains one Web SDK project, Iris project.csproj. Target net10.0, nullable and implicit usings enabled, namespace Iris_project. Direct packages are ClosedXML 0.105.1, Microsoft.Data.SqlClient 6.1.1, Microsoft.AspNetCore.OpenApi and EF Core Design, Sqlite and SqlServer 10.0.5. No README, documentation tree, automated test project or pinned EF tool in the tracked baseline. The root tool manifest is empty.

Program.cs wires Razor Pages, a sample controller, Development OpenAPI, memory cache, scoped services, an HTTP client and a hosted worker. PageModels bind entities, validate with annotations and ModelState, and often write directly with EF. Reporting services generally use async, no-tracking queries. There is no common write-validation layer. Review each write path including imports and the worker when changing a rule.

FinanceDbContext has 12 sets. Ten domain types below plus RecurringTransactionOccurrence and ExcelImportBatch. SqlServerFinanceDbContext derives from it. FinanceModelConfiguration supplies restrictive account and occurrence relationships, transfer checks, unique account name, budget period/category, schedule/date and batch fingerprint indexes, and SetNull on the optional savings investment. Separate design factories and snapshots exist.

SQLite migrations in order are InitialCreate, AddFinanceDomain, CompleteFinanceFoundation, AddTransfersAndAccountArchive, Phase3RecurringTransactionsAndSavingsPlans and AddExcelImportBatches. Earlier SQL derives accounts from payment methods, moves income out of Expenses, fills missing account references and renames the old account balance to StartingBalance. Reconcile old opening amounts against ledger history if upgrading legacy data. SQL Server has an independent InitialSqlServerCreate. No automatic migration in Program.cs.

## Financial behavior by source inspection

| Area | Implemented behavior and limits |
|---|---|
| Expenses | List, search, month total, create, edit, delete and receipt recognition with confirmation. Search narrows rows while total covers the whole month. See F1. |
| Income | Separate IncomeEntries, list total and CRUD. New entries require active accounts. Both edit forms can retain their existing archived account. |
| Accounts | CRUD, history, archive and restore. StartingBalance and BalanceAdjustment are editable. CurrentBalance is a computed result on AccountBalance, absent from Account storage. |
| Transfers | Create and query with direction in account history. Positive amount, distinct endpoints and two active accounts for manual creation. No standalone edit or delete page. |
| Budgets | Monthly category CRUD. BudgetCalculationService subtracts matching expense amounts from planned amounts. Category lookup uses dictionary keys after database grouping. |
| Assets, investments and liabilities | Separate CRUD and list totals. NetWorthService and DashboardService add all account balances, asset and investment values, then subtract liability balances. Liability.CurrentBalance is stored. Valuations are manual and overlapping entries could double count. |
| Recurring transactions | Monthly expense or transfer only. MonthlyScheduleCalculator clips to month end. Worker runs at startup and hourly, with manual processing and toggle. Each posting and occurrence share a transaction. History blocks schedule deletion. |
| Savings goals | SavingsPlans CRUD with optional investment, monthly amount, optional day, active flag and upcoming dates. No target-versus-funded ledger or automatic savings posting found. |
| Reports and exchange | Dashboard, Transactions, account details, NetWorth and Excel. ClosedXML preview and selection, cached preview, transaction, duplicate checks and unique workbook fingerprint. Nine import sheet types including savings plans. Exports omit parts of the database and receipt files. |

**Balance invariants.** AccountBalanceService computes starting amount + adjustment + income − typed expenses + transfers in − transfers out. Each transfer contributes the same amount with opposite signs across the two accounts. Dashboard monthly flows, budget actuals and income totals exclude transfers. TransactionQueryService lists transfers separately. Archived accounts stay in balances and net worth, with a separate archived list. These conclusions hold for a stable ledger. Separate aggregate queries lack a shared read snapshot, so a concurrent commit between queries could temporarily skew a report. No live totals were compared.

## Findings and verification targets

P0 means critical security or data-loss risk. P1 blocks release. P2 is important and non-blocking. P3 is optional. Findings describe code paths or risks unless explicitly marked observed.

| ID | Priority | Evidence and next check |
|---|---|---|
| S1 | P0 | Program.cs has no authentication or required-user policy. Financial reads, writes, exports and provider calls lack an Owner gate. Anonymous template response observed. Test every route before exposure. |
| S2 | P0 | ReceiptImageStore writes under wwwroot/uploads. Static serving precedes HTTPS redirection and authorization. Move existing files to private storage with verified mapping and deny old URLs even through IIS. |
| S3 | P0 | SaveAsync reuses same-month content paths. Expenses/Delete removes the file after deleting one row. Expenses/Create recognition failures also call TryDelete on potentially reused files. Preserve shared files and test duplicate upload, failure, concurrent saves and last-reference cleanup. |
| S4 | P0 | Historical ZIP includes five uploaded JPEGs. Treat as sensitive pending private review. See below. |
| S5 | P1 | DeepSeekReceiptAiService logs response bodies and model content, including parse failures. Expense deletion logs paths. Remove payloads and identifiers, review prior log access and require Owner consent for external processing or disable recognition. |
| F1 | P1 | Expenses/Edit copies bound Type with no fixed-value check. Expenses/Index counts all types while balances, dashboard, transaction query and budget filter Expense. Require a canonical type on every write and reconcile unexpected rows before correcting any. |
| F2 | P1 | ExcelImportService loads all accounts and ResolveAccount does not check IsActive. New imported transactions can affect archived balances. Enforce the agreed rule in preview and again on confirmation, including both transfer ends. |
| F3 | P1 | Accounts/Delete.IsReferencedAsync omits both schedule relationships. A schedule-only reference can pass the guard and then fail a restrictive FK. Test both ends and offer archive. |
| F4 | P1 | Range checks on manual amounts do not enforce two decimals. Excel checks scale and SQL Server uses decimal(18,2). Reject or resolve excess precision before copying or accepting writes. Test mixed-case category matching and normalized account collisions across providers. |
| F5 | P2 | Occurrence rows identify a schedule/date without a link to the posted expense. Deleting that expense leaves the occurrence and prevents automatic replacement. Define correction behavior. Reactivation may catch up skipped months. Test pause and resume. |
| F6 | P2 | Expenses/Index constructs dates with unchecked year. December 9999 overflows AddMonths in budget calculation and maximum end dates overflow AddDays in transaction queries. Validate boundaries. |
| F7 | P2 | Test cross-query report consistency during worker commits and clarify monthly totals during search. |
| Q1 | P1 | No automated regression suite or populated-provider verification. Require synthetic ledger, authentication and restore tests. |
| Q2 | P1 | Restore advisories below require disposition before release. Reachability was not established. |
| Q3 | P3 | Remove sample weather endpoint and HTTP example if unused. |

## Repository privacy

The non-shallow local history had 12 reachable commits. Used git rev-list --all, git log --all --name-only, git ls-files, git grep -IlEi across revisions for common key, password, connection, private-key and SQL markers, and parsed historical settings without printing values. Inspected ZIP directories in memory using git cat-file blob and ZipArchive.

- wwwroot.zip was added in 97e84f2 and removed in e80d3ff. Both are reachable from local origin/main. Five JPEG entries were under uploads. Image contents and identities were not examined. Pages.zip listed source and views. Removing an archive from HEAD leaves earlier copies accessible. Restrict sharing, verify visibility, forks, clones and artifacts privately, assess actual exposure and obtain separate approval for any history remediation. Do not publish these notes publicly before review.
- No standalone ledger, database backup, financial spreadsheet, log, confirmed key or password identified in scanned paths and text. Historical connection settings matched local SQLite file references. Current appsettings.json and publish copy contain provider model/base settings without a configured API key or finance connection. Tracked launch settings and two publish profiles include deployment metadata. Web Deploy includes a username and password-save flag, which does not establish a stored password in Git.
- 94 tracked publish files include binaries, symbols, web.config and configuration. P1 release hygiene gate H1 covers clean packaging and profile review. Ignore rules cover common database, workbook, receipt, user and log files but miss ZIPs, publish output and some backup/config variants. Add exclusions and precommit scanning after approval. Pattern matching and archive names cannot rule out embedded records, binary secrets, unreferenced objects or remote copies.

## Baseline evidence

| Executed | Observed |
|---|---|
| dotnet --version, dotnet ef --version, dotnet --list-runtimes | SDK 11.0.101, EF CLI 10.0.12, ASP.NET Core 10.0.5 and 10.0.16 installed among others. |
| dotnet restore 'Iris project.slnx' | Initial sandbox registry denial, successful retry outside sandbox with four warnings. |
| dotnet build 'Iris project.slnx' --no-restore | Debug build succeeded, 0 errors, 4 warnings. MSBuild used in-process fallback. |
| dotnet test 'Iris project.slnx' --no-build | Exit 0 without test execution output. No tests evidenced. |
| dotnet ef migrations has-pending-model-changes --no-build --context FinanceDbContext | Exit 0, no model drift. |
| dotnet ef migrations has-pending-model-changes --no-build --context SqlServerFinanceDbContext | Exit 0, no model drift. Neither comparison proves applied database state. |

NuGet reported high severity for [Microsoft.OpenApi 2.0.0](https://github.com/advisories/GHSA-v5pm-xwqc-g5wc), [SQLitePCLRaw.lib.e_sqlite3 2.1.11](https://github.com/advisories/GHSA-2m69-gcr7-jv3q) and [System.Security.Cryptography.Pkcs 9.0.4](https://github.com/advisories/GHSA-846f-f764-76mx), plus [moderate severity for Pkcs](https://github.com/advisories/GHSA-2fmv-rv2c-59x7). No upgrades performed.

Launched via Process with dotnet "bin/Debug/net10.0/Iris project.dll" --environment Staging --urls http://127.0.0.1:51873 "--ConnectionStrings:FinanceDatabase=Data Source=:memory:" and issued anonymous Invoke-WebRequest GETs. Cleared the child API key. First run had access-denied logs and /Excel returned 500. Outside the sandbox with temporary LOCALAPPDATA, /Excel returned 200. Both runs returned 200 for /WeatherForecast and /Excel?handler=Template, 500 for / with missing IncomeEntries, and worker errors for missing RecurringTransactions. Both processes stopped. Empty schema was intentional. No database update, populated CRUD, export of records, AI call, production connection or deployment was attempted.

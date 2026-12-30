# YaoFinance

**A single-owner finance app for tracking cash flow, planning monthly spending and measuring net worth.**

![C#](https://img.shields.io/badge/C%23-512BD4)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Razor Pages](https://img.shields.io/badge/UI-Razor%20Pages-24588D)
![EF Core 10](https://img.shields.io/badge/EF%20Core-10-287653)

YaoFinance brings everyday transactions and longer-term financial planning into one private ledger. The owner can see where money went this month, check what is due next and review how cash, investments and debt contribute to net worth.

**Project status** · The owner has confirmed the initial MonsterASP deployment, SQL Server migration, account initialization and production sign-in. The project is approaching its V1 maintenance phase. Full production acceptance remains open.

[Screenshots](#screenshots) · [Features](#features) · [Architecture](#architecture) · [Local setup](#local-setup) · [Configuration](#configuration) · [Maintenance](#maintenance)

## Screenshots

These views come from a local instance with fictional accounts and transactions. Select any screenshot to view it at full size.

<table>
  <tr>
    <td width="50%" rowspan="2" valign="top">
      <strong>Dashboard</strong><br>
      <a href="docs/screenshots/dashboard.png"><img src="docs/screenshots/dashboard.png" alt="Monthly cash flow, account balances, upcoming plans and recent transactions" width="100%"></a>
    </td>
    <td width="50%" valign="top">
      <strong>Transactions</strong><br>
      <a href="docs/screenshots/transactions.png"><img src="docs/screenshots/transactions.png" alt="Transaction history with separate income, expense and transfer labels" width="100%"></a>
    </td>
  </tr>
  <tr>
    <td valign="top">
      <strong>Net worth</strong><br>
      <a href="docs/screenshots/net-worth.png"><img src="docs/screenshots/net-worth.png" alt="Account balances, other assets, investments and liabilities contributing to net worth" width="100%"></a>
    </td>
  </tr>
</table>

| Accounts | Monthly budget | Savings plans |
| --- | --- | --- |
| [![Active and archived accounts](docs/screenshots/accounts.png)](docs/screenshots/accounts.png) | [![Planned and actual spending by category](docs/screenshots/budget.png)](docs/screenshots/budget.png) | [![Monthly contributions and upcoming allocation dates](docs/screenshots/savings-plans.png)](docs/screenshots/savings-plans.png) |

## Features

| Area | What the owner can do |
| --- | --- |
| Dashboard | Review monthly income and spending, category totals, active accounts, recent transactions and upcoming commitments. |
| Accounts and transfers | Set opening balances, apply adjustments, transfer funds, inspect account history and archive or restore accounts. |
| Expenses and income | Record transactions, search the ledger and filter by account, date or type. Optionally scan a receipt and review the suggested expense before saving. |
| Budgets | Set monthly limits by category and compare planned, actual and remaining amounts. |
| Net worth | Track asset values, investment valuations and outstanding liabilities alongside account balances. |
| Recurring transactions | Schedule monthly expenses and transfers, pause a schedule or process due entries manually. |
| Savings plans | Plan monthly contributions, see upcoming dates and optionally link a plan to an investment. Plans do not automatically move funds. |
| Excel | Download a template, preview workbook rows, review duplicates and confirm selected imports. Export transactions, accounts, budgets, holdings, liabilities and net worth. |

### How the ledger works

[AccountBalanceService](Services/AccountBalanceService.cs) calculates each balance from the ledger. The account stores the opening amount and adjustment, with no separate running balance to synchronize.

```text
Account balance = opening balance + adjustment + income − expenses
                  + incoming transfers − outgoing transfers
Net worth       = account balances + assets + investments − liabilities
```

For example, moving RM 200 from a bank account to a savings account reduces one balance by RM 200 and increases the other by the same amount. Combined cash, monthly income and spending stay unchanged. Archiving an account keeps its history and its contribution to net worth.

## Architecture

| Component | Implementation |
| --- | --- |
| Language and runtime | C# on .NET 10 |
| Web application | ASP.NET Core Razor Pages, MVC controllers, CSS and JavaScript |
| Persistence | Entity Framework Core 10 with SQLite for development and SQL Server for production |
| Authentication | ASP.NET Core Identity with cookie authentication |
| Scheduling | Hosted `BackgroundService` with a periodic timer |
| Workbook processing | ClosedXML |
| Tests | xUnit and ASP.NET Core MVC Testing |
| Hosting | MonsterASP, IIS and Visual Studio Web Deploy |

[Program.cs](Program.cs) configures one ASP.NET Core application. [Razor PageModels](Pages/) handle form validation and routine database writes. [Services](Services/) share calculations, reporting, workbook processing and receipt recognition. [Domain models](Models/) and [EF Core configuration](Data/) define financial records and their relationships.

The [recurring worker](Services/RecurringTransactionPostingWorker.cs) checks for due entries at startup and hourly while the app is running. It works without a signed-in session. The [posting service](Services/RecurringTransactionPostingService.cs) writes each transaction and its occurrence together. A unique schedule/date pair prevents repeat posting. A schedule set for the 31st uses the last day of shorter months.

## Local setup

Use PowerShell with Git, the .NET 10 SDK, the .NET 10 ASP.NET Core runtime, a trusted local HTTPS development certificate and the `dotnet-ef` 10.x CLI. The project and solution retain their original **Iris project** filenames.

### 1. Clone and restore

Replace the placeholder with this repository's clone URL. Use a fresh shell without a database connection override in the environment or development secrets.

```powershell
git clone "<repository-url>" YaoFinance
Set-Location YaoFinance
$env:DOTNET_ENVIRONMENT = "Development"
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet restore "Iris project.slnx"
dotnet ef --version
```

### 2. Initialize both SQLite schemas

Run these commands from the repository root. The two contexts share one local SQLite file and maintain separate migration histories.

```powershell
dotnet ef database update --context FinanceDbContext
dotnet ef database update --context OwnerContext
```

### 3. Create the owner and start the app

```powershell
dotnet run --no-launch-profile -- owner init
dotnet run --launch-profile https
```

Enter the password twice at the hidden prompts. Use at least **12 characters** with uppercase and lowercase letters, a digit and a non-alphanumeric character. Initialization refuses to replace an existing account.

Open [the local sign-in page](https://localhost:7088/Login). To try the ledger, create two accounts, record an income entry and an expense, then transfer funds between the accounts. Check the dashboard totals against the example above.

## Configuration

| Environment | Database | Finance context | Identity context |
| --- | --- | --- | --- |
| Development and other non-production environments | SQLite | `FinanceDbContext` | `OwnerContext` |
| Production | SQL Server | `SqlServerFinanceDbContext` | `SqlOwnerContext` |

The environment selects the provider. Production requires both settings below and fails startup if the provider is incorrect or the connection is missing. Setting only `DatabaseProvider` in a non-production environment still selects SQLite.

**Production configuration example** · Supply values through protected hosting settings. Keep the two environment names consistent.

```dotenv
DOTNET_ENVIRONMENT=Production
ASPNETCORE_ENVIRONMENT=Production
DatabaseProvider=SqlServer
ConnectionStrings__FinanceDatabase=<protected-sql-server-connection-string>
```

The [migration sets](Migrations/) are provider-specific. Finance uses `__EFMigrationsHistory` and Identity uses `__OwnerHistory`. The EF design-time factories have their own connection defaults. If you override the runtime connection, verify the migration target separately before applying changes.

**Optional receipt recognition** · Configure `DeepSeekApiSettings:ApiKey` through development User Secrets or `DeepSeekApiSettings__ApiKey` through a protected environment setting. Recognition sends the selected image to an external provider. Use manual entry for receipts you want to keep local.

## Authentication and privacy

- ASP.NET Core Identity hashes passwords. A database constraint and primary key limit the user table to one owner. There is no public registration or browser-based password recovery.
- The fallback authorization policy protects financial pages, handlers and downloads. Razor Pages applies antiforgery validation to form submissions, including sign-out.
- Five failed sign-in attempts trigger a 15-minute lockout. The HTTPS-only, HttpOnly cookie uses SameSite=Lax. Tickets expire after eight hours, or 14 days with **Remember me**. Password changes and resets invalidate older sessions through security-stamp checks.
- Receipts are stored outside the public web root. The [receipt controller](Controllers/ReceiptsController.cs) checks for an expense reference before serving a file. Deleting an expense preserves the file to protect shared references.

## Maintenance

**Local password recovery** · Stop the app and use the same development environment, working directory and database as the original initialization. The [owner CLI](Services/OwnerCommand.cs) prompts for a new password without starting the web server or worker.

```powershell
dotnet run --no-launch-profile -- owner reset-password
```

**Build and test** · The [regression suite](Tests/ReleaseTests.cs) uses isolated SQLite databases and synthetic records. It covers access control, owner credentials, account balances, archived accounts, recurring postings, shared receipts and workbook validation.

```powershell
dotnet build "Iris project.slnx"
dotnet test "Tests/Tests.csproj"
```

**Production operations** · The deployment uses Visual Studio Web Publish with Web Deploy to IIS on MonsterASP. Before publishing an update, review the SQL Server migrations and publish contents. Keep credentials and machine-specific profiles private. Verify HTTPS, persistent Data Protection keys, receipt storage and database backups across restarts and redeployments. Rehearse recovery of both the database and receipt files. Excel exports cover selected reports and cannot restore the complete application.

## Acknowledgements

The project owner is the primary developer and maintains YaoFinance. AI-assisted tools supported implementation, debugging, testing and documentation.

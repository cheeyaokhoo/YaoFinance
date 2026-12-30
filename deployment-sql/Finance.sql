IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [Accounts] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        [Type] nvarchar(40) NOT NULL,
        [IsActive] bit NOT NULL,
        [StartingBalance] decimal(18,2) NOT NULL,
        [BalanceAdjustment] decimal(18,2) NOT NULL,
        [Institution] nvarchar(100) NULL,
        [Notes] nvarchar(1000) NULL,
        CONSTRAINT [PK_Accounts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [Assets] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [Type] nvarchar(50) NOT NULL,
        [CurrentValue] decimal(18,2) NOT NULL,
        [Institution] nvarchar(100) NULL,
        [Notes] nvarchar(1000) NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Assets] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [Budgets] (
        [Id] int NOT NULL IDENTITY,
        [Year] int NOT NULL,
        [Month] int NOT NULL,
        [Category] nvarchar(100) NOT NULL,
        [PlannedAmount] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_Budgets] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [ExcelImportBatches] (
        [Id] int NOT NULL IDENTITY,
        [Fingerprint] nvarchar(64) NOT NULL,
        [FileName] nvarchar(200) NOT NULL,
        [ImportedAt] datetime2 NOT NULL,
        [ImportedRows] int NOT NULL,
        CONSTRAINT [PK_ExcelImportBatches] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [Investments] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [CurrentValue] decimal(18,2) NOT NULL,
        [Institution] nvarchar(100) NULL,
        [Notes] nvarchar(1000) NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Investments] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [Liabilities] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [Type] nvarchar(50) NOT NULL,
        [CurrentBalance] decimal(18,2) NOT NULL,
        [Institution] nvarchar(100) NULL,
        [Notes] nvarchar(1000) NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Liabilities] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [Expenses] (
        [Id] int NOT NULL IDENTITY,
        [Date] datetime2 NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Type] nvarchar(50) NOT NULL,
        [Category] nvarchar(100) NOT NULL,
        [SubCategory] nvarchar(100) NULL,
        [Merchant] nvarchar(200) NULL,
        [AccountId] int NOT NULL,
        [Description] nvarchar(1000) NULL,
        [ReceiptImagePath] nvarchar(max) NULL,
        [AiProcessed] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Expenses] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Expenses_Accounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [Accounts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [IncomeEntries] (
        [Id] int NOT NULL IDENTITY,
        [Date] datetime2 NOT NULL,
        [Source] nvarchar(150) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [AccountId] int NOT NULL,
        [Description] nvarchar(1000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_IncomeEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_IncomeEntries_Accounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [Accounts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [RecurringTransactions] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [Type] nvarchar(max) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Frequency] nvarchar(20) NOT NULL,
        [ScheduledDay] int NOT NULL,
        [StartDate] datetime2 NOT NULL,
        [EndDate] datetime2 NULL,
        [IsActive] bit NOT NULL,
        [AccountId] int NOT NULL,
        [DestinationAccountId] int NULL,
        [Category] nvarchar(100) NULL,
        [Description] nvarchar(1000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RecurringTransactions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RecurringTransactions_Accounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [Accounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RecurringTransactions_Accounts_DestinationAccountId] FOREIGN KEY ([DestinationAccountId]) REFERENCES [Accounts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [Transfers] (
        [Id] int NOT NULL IDENTITY,
        [Date] datetime2 NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [FromAccountId] int NOT NULL,
        [ToAccountId] int NOT NULL,
        [Description] nvarchar(1000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Transfers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Transfers_DifferentAccounts] CHECK (FromAccountId <> ToAccountId),
        CONSTRAINT [CK_Transfers_PositiveAmount] CHECK (Amount > 0),
        CONSTRAINT [FK_Transfers_Accounts_FromAccountId] FOREIGN KEY ([FromAccountId]) REFERENCES [Accounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Transfers_Accounts_ToAccountId] FOREIGN KEY ([ToAccountId]) REFERENCES [Accounts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [SavingsPlans] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [PlanType] nvarchar(40) NOT NULL,
        [MonthlyAmount] decimal(18,2) NOT NULL,
        [Frequency] nvarchar(20) NOT NULL,
        [DayOfMonth] int NULL,
        [StartDate] datetime2 NOT NULL,
        [EndDate] datetime2 NULL,
        [InvestmentId] int NULL,
        [Institution] nvarchar(100) NULL,
        [Notes] nvarchar(1000) NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_SavingsPlans] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SavingsPlans_Investments_InvestmentId] FOREIGN KEY ([InvestmentId]) REFERENCES [Investments] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE TABLE [RecurringTransactionOccurrences] (
        [Id] int NOT NULL IDENTITY,
        [RecurringTransactionId] int NOT NULL,
        [OccurrenceDate] datetime2 NOT NULL,
        [PostedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RecurringTransactionOccurrences] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RecurringTransactionOccurrences_RecurringTransactions_RecurringTransactionId] FOREIGN KEY ([RecurringTransactionId]) REFERENCES [RecurringTransactions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Accounts_Name] ON [Accounts] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Budgets_Year_Month_Category] ON [Budgets] ([Year], [Month], [Category]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ExcelImportBatches_Fingerprint] ON [ExcelImportBatches] ([Fingerprint]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE INDEX [IX_Expenses_AccountId] ON [Expenses] ([AccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE INDEX [IX_IncomeEntries_AccountId] ON [IncomeEntries] ([AccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RecurringTransactionOccurrences_RecurringTransactionId_OccurrenceDate] ON [RecurringTransactionOccurrences] ([RecurringTransactionId], [OccurrenceDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE INDEX [IX_RecurringTransactions_AccountId] ON [RecurringTransactions] ([AccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE INDEX [IX_RecurringTransactions_DestinationAccountId] ON [RecurringTransactions] ([DestinationAccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE INDEX [IX_SavingsPlans_InvestmentId] ON [SavingsPlans] ([InvestmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE INDEX [IX_Transfers_FromAccountId] ON [Transfers] ([FromAccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    CREATE INDEX [IX_Transfers_ToAccountId] ON [Transfers] ([ToAccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013100210_InitialSqlServerCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261013100210_InitialSqlServerCreate', N'10.0.16');
END;

COMMIT;
GO


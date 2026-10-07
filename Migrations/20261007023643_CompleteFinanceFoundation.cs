using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Iris_project.Migrations
{
    /// <inheritdoc />
    public partial class CompleteFinanceFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Expenses_Accounts_AccountId",
                table: "Expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_IncomeEntries_Accounts_AccountId",
                table: "IncomeEntries");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Investments");

            migrationBuilder.RenameColumn(
                name: "CurrentBalance",
                table: "Accounts",
                newName: "StartingBalance");

            migrationBuilder.AddColumn<decimal>(
                name: "BalanceAdjustment",
                table: "Accounts",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "SavingsPlans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    PlanType = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    MonthlyAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                    DayOfMonth = table.Column<int>(type: "INTEGER", nullable: true),
                    Institution = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavingsPlans", x => x.Id);
                });

            migrationBuilder.Sql("""
                INSERT INTO Accounts (Name, Type, StartingBalance, BalanceAdjustment, Notes)
                SELECT 'Unassigned', 'Other', 0, 0, 'Legacy transactions without a recorded account.'
                WHERE (EXISTS (SELECT 1 FROM Expenses WHERE AccountId IS NULL)
                    OR EXISTS (SELECT 1 FROM IncomeEntries WHERE AccountId IS NULL))
                    AND NOT EXISTS (SELECT 1 FROM Accounts WHERE Name = 'Unassigned');

                UPDATE Expenses SET AccountId = (SELECT Id FROM Accounts WHERE Name = 'Unassigned' LIMIT 1)
                WHERE AccountId IS NULL;
                UPDATE IncomeEntries SET AccountId = (SELECT Id FROM Accounts WHERE Name = 'Unassigned' LIMIT 1)
                WHERE AccountId IS NULL;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "AccountId",
                table: "IncomeEntries",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "AccountId",
                table: "Expenses",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_Name",
                table: "Accounts",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_Accounts_AccountId",
                table: "Expenses",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_IncomeEntries_Accounts_AccountId",
                table: "IncomeEntries",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Expenses_Accounts_AccountId",
                table: "Expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_IncomeEntries_Accounts_AccountId",
                table: "IncomeEntries");

            migrationBuilder.DropTable(
                name: "SavingsPlans");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_Name",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "BalanceAdjustment",
                table: "Accounts");

            migrationBuilder.RenameColumn(
                name: "StartingBalance",
                table: "Accounts",
                newName: "CurrentBalance");

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "Investments",
                type: "TEXT",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<int>(
                name: "AccountId",
                table: "IncomeEntries",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AlterColumn<int>(
                name: "AccountId",
                table: "Expenses",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_Accounts_AccountId",
                table: "Expenses",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_IncomeEntries_Accounts_AccountId",
                table: "IncomeEntries",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}

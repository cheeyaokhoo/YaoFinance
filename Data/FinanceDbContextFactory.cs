using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Iris_project.Data;

/// <summary>
/// Keeps SQLite migrations on the SQLite provider when invoked through EF tooling.
/// The design-time connection string is local-only and is not opened by the factory.
/// </summary>
public sealed class FinanceDbContextFactory : IDesignTimeDbContextFactory<FinanceDbContext>
{
    public FinanceDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<FinanceDbContext>()
            .UseSqlite("Data Source=yaofinance.db")
            .Options;

        return new FinanceDbContext(options);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Iris_project.Data;

/// <summary>
/// Forces EF tooling to build the SQL Server model when scaffolding SQL Server migrations.
/// This connection string is a design-time placeholder; the factory never opens a connection.
/// </summary>
public sealed class SqlServerFinanceDbContextFactory : IDesignTimeDbContextFactory<SqlServerFinanceDbContext>
{
    public SqlServerFinanceDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SqlServerFinanceDbContext>()
            .UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=IrisFinanceDesignTime;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;

        return new SqlServerFinanceDbContext(options);
    }
}

using Microsoft.EntityFrameworkCore;

namespace Iris_project.Data;

/// <summary>
/// SQL Server provider context. Kept separate from FinanceDbContext so its migrations
/// can evolve independently from the existing SQLite migration history.
/// </summary>
public class SqlServerFinanceDbContext(DbContextOptions<SqlServerFinanceDbContext> options)
    : FinanceDbContext(options)
{
}

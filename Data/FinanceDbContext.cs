using Iris_project.Models;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Data;

public class FinanceDbContext(DbContextOptions<FinanceDbContext> options) : DbContext(options)
{
    public DbSet<Expense> Expenses => Set<Expense>();
}

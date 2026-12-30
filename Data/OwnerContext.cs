using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Iris_project.Data;

public class OwnerContext : IdentityUserContext<IdentityUser>
{
    public OwnerContext(DbContextOptions<OwnerContext> options) : base(options) { }
    protected OwnerContext(DbContextOptions options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        // The primary key can take exactly one value.
        builder.Entity<IdentityUser>().ToTable("AspNetUsers", t =>
            t.HasCheckConstraint("CK_SingleOwner", "Id = 'owner'"));
    }

    public static void Configure(DbContextOptionsBuilder options, bool sql, string connection)
    {
        if (sql) options.UseSqlServer(connection, o => o.MigrationsHistoryTable("__OwnerHistory"));
        else options.UseSqlite(connection, o => o.MigrationsHistoryTable("__OwnerHistory"));
    }
}

public sealed class SqlOwnerContext(DbContextOptions<SqlOwnerContext> options) : OwnerContext(options);

public class OwnerFactory : IDesignTimeDbContextFactory<OwnerContext>
{
    public OwnerContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<OwnerContext>();
        OwnerContext.Configure(options, false, "Data Source=yaofinance.db");
        return new(options.Options);
    }
}

public class SqlOwnerFactory : IDesignTimeDbContextFactory<SqlOwnerContext>
{
    public SqlOwnerContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SqlOwnerContext>();
        OwnerContext.Configure(options, true, @"Server=(localdb)\MSSQLLocalDB;Database=YaoDesignOnly;Integrated Security=true");
        return new(options.Options);
    }
}

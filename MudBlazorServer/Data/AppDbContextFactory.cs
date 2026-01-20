using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MudBlazorServer.Data;

/// <summary>
/// F
/// </summary>
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        
        // SQL Server  ( tstdb)
        optionsBuilder.UseSqlServer(
            "Server=localhost;Database=tstdb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true",
            b => b.MigrationsAssembly("erver"));

        return new AppDbContext(optionsBuilder.Options);
    }
}

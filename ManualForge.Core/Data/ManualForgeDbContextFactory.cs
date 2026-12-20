using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ManualForge.Core.Data;

public sealed class ManualForgeDbContextFactory : IDesignTimeDbContextFactory<ManualForgeDbContext>
{
    public ManualForgeDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ManualForgeDbContext>()
            .UseSqlite("Data Source=manualforge-design.db")
            .Options;

        return new ManualForgeDbContext(options);
    }
}

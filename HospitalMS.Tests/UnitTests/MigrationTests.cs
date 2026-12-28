using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.UnitTests;

public sealed class MigrationTests
{
    /// <summary>Fails when the model was changed without a migration. DEPLOYMENT.md says how to add one.</summary>
    [Fact]
    public void EveryModelChange_HasAMigration()
    {
        using var context = new HospitalDbContextFactory().CreateDbContext([]); // does not connect
        Assert.False(context.Database.HasPendingModelChanges());
    }
}

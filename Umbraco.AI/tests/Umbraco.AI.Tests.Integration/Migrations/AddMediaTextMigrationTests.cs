// MT14 — It works on every active line and beside ExaminePDF (AC1: same migration everywhere)
//
// A single line can't see the other two, so the check is per line: both providers carry the
// UmbracoAI_AddMediaText migration, and its id is the one recorded in BUILD-LOG.md. The ports
// (T29, T30) keep that constant, so v17, v18 and v19 end up with the same id.
using System.Reflection;

using Microsoft.EntityFrameworkCore.Migrations;

namespace Umbraco.AI.Tests.Integration.Migrations;

public class AddMediaTextMigrationTests
{
    // The id recorded in BUILD-LOG.md; the ports keep it.
    private const string RecordedMigrationId = "20261216141651_UmbracoAI_AddMediaText";

    private static string? IdIn(string assemblyName)
        => Assembly.Load(assemblyName).GetTypes()
            .Where(t => typeof(Migration).IsAssignableFrom(t))
            .Select(t => t.GetCustomAttribute<MigrationAttribute>()?.Id)
            .SingleOrDefault(id => id is not null && id.EndsWith("_UmbracoAI_AddMediaText", StringComparison.Ordinal));

    public class GivenTheMigrationsAreListed
    {
        [Fact]
        public void TheSqliteProviderHasTheRecordedMigrationId()
            => IdIn("Umbraco.AI.Persistence.Sqlite").ShouldBe(RecordedMigrationId);

        [Fact]
        public void TheSqlServerProviderHasTheRecordedMigrationId()
            => IdIn("Umbraco.AI.Persistence.SqlServer").ShouldBe(RecordedMigrationId);
    }
}

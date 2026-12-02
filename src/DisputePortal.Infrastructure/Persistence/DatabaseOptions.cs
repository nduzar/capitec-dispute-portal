namespace DisputePortal.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Applies pending EF Core migrations at start-up. Convenient for a single-instance deployment;
    /// a multi-instance production rollout would run a migration bundle as a pipeline step instead.
    /// </summary>
    public bool MigrateOnStartup { get; set; } = true;

    public bool SeedDemoData { get; set; } = true;
}

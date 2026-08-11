namespace CodeMigration.Domain.Runs;

/// <summary>
/// The kind of code migration a run performs. The first implemented recipe is
/// <see cref="NuGetModernization"/>; the other two are planned (see the plan file's
/// "come back to them" note) and reserved here so the wire/enum values are stable.
/// </summary>
public enum MigrationRecipeKind
{
    /// <summary>Upgrade outdated NuGet packages (to versions available in Nexus) + fix the breaks.</summary>
    NuGetModernization = 0,

    /// <summary>Raise the target framework / SDK-style csproj / fix API deprecations.</summary>
    FrameworkUpgrade = 1,

    /// <summary>Carve a module out of a monolith into a new deployable component.</summary>
    StranglerExtraction = 2,
}

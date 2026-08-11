namespace CodeMigration.Infrastructure.Recipes;

/// <summary>
/// Recipe tuning, bound from <c>Migration:Recipe</c>. Build verification is OFF by default because
/// <c>dotnet build</c> (restore + compile) is slow and can fail for reasons unrelated to the upgrade;
/// enable it (and supply an <c>Ai:ApiKey</c>) to get the AI fix-the-breaks pass.
/// </summary>
public sealed record RecipeOptions
{
    public const string SectionName = "Migration:Recipe";

    /// <summary>When true, run <c>dotnet build</c> after the version bumps and (if AI is configured) attempt fixes.</summary>
    public bool VerifyBuild { get; init; }

    /// <summary>Max AI repair rounds (rebuild after each) before giving up.</summary>
    public int MaxRepairRounds { get; init; } = 3;

    /// <summary>Max failing files to repair per round.</summary>
    public int MaxRepairFilesPerRound { get; init; } = 5;

    /// <summary>Skip AI repair for files larger than this (the full corrected file must fit in the model's output).</summary>
    public int MaxRepairFileChars { get; init; } = 10_000;
}

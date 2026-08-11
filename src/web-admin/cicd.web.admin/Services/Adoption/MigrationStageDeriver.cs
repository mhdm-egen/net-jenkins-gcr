using Deployment.Contracts.AspireApps;
using Deployment.Contracts.Catalog;
using Deployment.Contracts.Mappings;
using Deployment.Contracts.Previews;
using Jenkins.Contracts.Adoption;
using Jenkins.Contracts.Builds;
using Jenkins.Contracts.Repositories;

namespace Cicd.Web.Admin.Services.Adoption;

/// <summary>
/// The strangler-fig onboarding ladder a repo climbs, derived live from real build/deploy
/// state (never from the persisted <see cref="AdoptionTargetDto.Phase"/>, which is only intent).
/// Ordered — a repo has "reached" the highest rung whose condition holds.
/// </summary>
public enum MigrationStage
{
    /// <summary>Tracked as a source repository.</summary>
    Registered = 0,

    /// <summary>At least one build has gone green.</summary>
    BuildingGreen = 1,

    /// <summary>A deployment Service (Standard) or Aspire app (Aspire) is wired to the repo's output.</summary>
    HasService = 2,

    /// <summary>The service is mapped to an environment (Standard) / the Aspire app targets one.</summary>
    Mapped = 3,

    /// <summary>A CI publish auto-triggers a deploy.</summary>
    AutoDeploy = 4,

    /// <summary>PR preview environments are live (Aspire only).</summary>
    Previews = 5,
}

/// <summary>A repo's live position on the ladder plus guardrail overlays and its persisted plan (if any).</summary>
public sealed record RepoMigrationState(
    RepositoryDto Repository,
    MigrationStage ReachedStage,
    bool PreviewsApplicable,
    IReadOnlyList<string> Guardrails,
    AdoptionTargetDto? Plan);

/// <summary>
/// Pure derivation of each tracked repo's onboarding stage — no I/O, so it's unit-testable
/// against crafted inputs. The join key throughout is the <em>container-name string</em>:
/// <c>RepositoryDto.Components[].ContainerName</c> ↔ <c>ServiceDto.ContainerName</c>, then into
/// mappings/previews. Aspire repos resolve via the Aspire app catalog instead of mappings.
/// </summary>
public static class MigrationStageDeriver
{
    /// <summary>The rungs in ladder order, with a short label — the board renders one indicator per entry.</summary>
    public static readonly IReadOnlyList<(MigrationStage Stage, string Label)> Ladder = new[]
    {
        (MigrationStage.Registered,    "Registered"),
        (MigrationStage.BuildingGreen, "Building green"),
        (MigrationStage.HasService,    "Has service"),
        (MigrationStage.Mapped,        "Mapped"),
        (MigrationStage.AutoDeploy,    "Auto-deploy"),
        (MigrationStage.Previews,      "Previews"),
    };

    public static IReadOnlyList<RepoMigrationState> Derive(
        IReadOnlyList<RepositoryDto> repositories,
        IReadOnlyDictionary<Guid, IReadOnlyList<BuildSummaryDto>> buildsByRepo,
        IReadOnlyList<ServiceDto> services,
        IReadOnlyList<EnvironmentDto> environments,
        IReadOnlyList<DeploymentMappingDto> mappings,
        IReadOnlyList<AspireApplicationDto> aspireApps,
        IReadOnlyList<PreviewEnvironmentDto> previews,
        IReadOnlyList<AdoptionTargetDto> plans)
    {
        var planByRepo = plans.ToDictionary(p => p.RepositoryId);
        var envById = environments.ToDictionary(e => e.Id);

        var result = new List<RepoMigrationState>(repositories.Count);
        foreach (var repo in repositories)
        {
            planByRepo.TryGetValue(repo.Id, out var plan);
            var green = buildsByRepo.TryGetValue(repo.Id, out var builds)
                        && builds.Any(b => b.Status == BuildStatusDto.Succeeded);

            var state = repo.BuildKind == BuildKindDto.Aspire
                ? DeriveAspire(repo, green, environments, aspireApps, previews, envById)
                : DeriveStandard(repo, green, services, mappings, envById);

            result.Add(state with { Plan = plan });
        }

        return result;
    }

    private static RepoMigrationState DeriveStandard(
        RepositoryDto repo,
        bool green,
        IReadOnlyList<ServiceDto> services,
        IReadOnlyList<DeploymentMappingDto> mappings,
        IReadOnlyDictionary<Guid, EnvironmentDto> envById)
    {
        var containers = repo.Components
            .Where(c => c.IsActive)
            .Select(c => c.ContainerName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var matchedServiceIds = services
            .Where(s => containers.Contains(s.ContainerName))
            .Select(s => s.Id)
            .ToHashSet();

        var relatedMappings = mappings.Where(m => matchedServiceIds.Contains(m.ServiceId)).ToList();

        var stage = MigrationStage.Registered;
        if (green) stage = MigrationStage.BuildingGreen;
        if (stage == MigrationStage.BuildingGreen && matchedServiceIds.Count > 0) stage = MigrationStage.HasService;
        if (stage == MigrationStage.HasService && relatedMappings.Count > 0) stage = MigrationStage.Mapped;
        if (stage == MigrationStage.Mapped && relatedMappings.Any(m => m.AutoDeploy)) stage = MigrationStage.AutoDeploy;

        var guardrails = new List<string>();
        if (relatedMappings.Any(m => envById.TryGetValue(m.EnvironmentId, out var e) && e.IsProtected))
            guardrails.Add("Protected env");
        AddStrategyBadge(guardrails, relatedMappings.Select(m => m.Kubernetes?.Strategy));

        // Preview environments in this system are Aspire-only, so the 6th rung doesn't apply to Standard repos.
        return new RepoMigrationState(repo, stage, PreviewsApplicable: false, guardrails, Plan: null);
    }

    private static RepoMigrationState DeriveAspire(
        RepositoryDto repo,
        bool green,
        IReadOnlyList<EnvironmentDto> environments,
        IReadOnlyList<AspireApplicationDto> aspireApps,
        IReadOnlyList<PreviewEnvironmentDto> previews,
        IReadOnlyDictionary<Guid, EnvironmentDto> envById)
    {
        // Best-effort join: an Aspire app's SourceKey or Name matches the repo's name.
        var app = aspireApps.FirstOrDefault(a => a.IsActive && (
            string.Equals(a.SourceKey, repo.Name, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a.Name, repo.Name, StringComparison.OrdinalIgnoreCase)));

        var stage = MigrationStage.Registered;
        if (green) stage = MigrationStage.BuildingGreen;
        if (stage == MigrationStage.BuildingGreen && app is not null)
        {
            // An Aspire app inherently targets an environment, so registering it clears both
            // "has service" and "mapped" — it is a deployable unit bound to an env.
            stage = MigrationStage.Mapped;
            if (app.AutoDeploy) stage = MigrationStage.AutoDeploy;

            var hasActivePreview = previews.Any(p => p.ApplicationId == app.Id && p.Status == PreviewStatusDto.Active);
            if (stage == MigrationStage.AutoDeploy && hasActivePreview) stage = MigrationStage.Previews;
        }

        var guardrails = new List<string>();
        if (app is not null && envById.TryGetValue(app.EnvironmentId, out var env) && env.IsProtected)
            guardrails.Add("Protected env");
        if (app is not null) AddStrategyBadge(guardrails, new[] { (RolloutStrategyDto?)app.Strategy });

        return new RepoMigrationState(repo, stage, PreviewsApplicable: true, guardrails, Plan: null);
    }

    private static void AddStrategyBadge(List<string> guardrails, IEnumerable<RolloutStrategyDto?> strategies)
    {
        var set = strategies.Where(s => s.HasValue).Select(s => s!.Value).ToHashSet();
        if (set.Contains(RolloutStrategyDto.Canary)) guardrails.Add("Canary");
        else if (set.Contains(RolloutStrategyDto.BlueGreen)) guardrails.Add("Blue-green");
    }
}

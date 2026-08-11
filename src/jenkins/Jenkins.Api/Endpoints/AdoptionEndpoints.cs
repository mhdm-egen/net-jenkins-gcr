using FluentValidation;
using Jenkins.Application.Features.Adoption;
using Jenkins.Contracts.Adoption;

namespace Jenkins.Api.Endpoints;

/// <summary>
/// HTTP surface for the migration-plan (<c>AdoptionTarget</c>) aggregate: list, per-repo
/// detail, upsert, delete. The plan is repo-anchored, so it lives here in jenkins-api
/// alongside the Repository aggregate. Mirrors <see cref="RepositoriesEndpoints"/> and
/// reuses its <c>ValidateAndRun</c> helper.
/// </summary>
public static class AdoptionEndpoints
{
    public static IEndpointRouteBuilder MapAdoptionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/jenkins/adoption").WithTags("Adoption");

        // --- Reads ---

        group.MapGet("", async (
            ListAdoptionTargetsHandler handler,
            CancellationToken ct) =>
        {
            return Results.Ok(await handler.HandleAsync(new ListAdoptionTargetsQuery(), ct));
        });

        group.MapGet("{repositoryId:guid}", async (
            Guid repositoryId,
            GetAdoptionTargetHandler handler,
            CancellationToken ct) =>
        {
            var hit = await handler.HandleAsync(new GetAdoptionTargetQuery(repositoryId), ct);
            return hit is null ? Results.NotFound() : Results.Ok(hit);
        });

        // --- Upsert (create-or-update, keyed by repository id) ---

        group.MapPost("", async (
            UpsertAdoptionTargetRequest body,
            UpsertAdoptionTargetHandler handler,
            IValidator<UpsertAdoptionTargetCommand> validator,
            CancellationToken ct) =>
        {
            var cmd = new UpsertAdoptionTargetCommand(
                Guid.NewGuid(), body.RepositoryId, body.Owner, body.TargetDate, body.Phase, body.Notes);
            return await RepositoriesEndpoints.ValidateAndRun(validator, cmd, ct, async () =>
                Results.Ok(await handler.HandleAsync(cmd, ct)));
        });

        // --- Delete ---

        group.MapDelete("{repositoryId:guid}", async (
            Guid repositoryId,
            DeleteAdoptionTargetHandler handler,
            IValidator<DeleteAdoptionTargetCommand> validator,
            CancellationToken ct) =>
        {
            var cmd = new DeleteAdoptionTargetCommand(repositoryId);
            return await RepositoriesEndpoints.ValidateAndRun(validator, cmd, ct, async () =>
            {
                var deleted = await handler.HandleAsync(cmd, ct);
                return deleted ? Results.NoContent() : Results.NotFound();
            });
        });

        return app;
    }
}

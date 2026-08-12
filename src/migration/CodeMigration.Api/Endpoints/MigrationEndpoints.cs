using CodeMigration.Application.Features.Migrations;
using CodeMigration.Contracts.Runs;
using FluentValidation;

namespace CodeMigration.Api.Endpoints;

/// <summary>
/// HTTP surface for migration runs: list, detail, request, and the AwaitingReview decisions
/// (approve/reject). The engine is advisory — it produces a diff to review; it never merges.
/// </summary>
public static class MigrationEndpoints
{
    public static IEndpointRouteBuilder MapMigrationEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/migration/runs").WithTags("Migration");

        // --- Reads ---

        g.MapGet("", async (
            Guid? repositoryId,
            ListMigrationRunsHandler handler,
            CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(new ListMigrationRunsQuery(repositoryId), ct)));

        g.MapGet("{id:guid}", async (
            Guid id,
            GetMigrationRunHandler handler,
            CancellationToken ct) =>
        {
            var hit = await handler.HandleAsync(new GetMigrationRunQuery(id), ct);
            return hit is null ? Results.NotFound() : Results.Ok(hit);
        });

        // --- Request a run ---

        g.MapPost("", async (
            RequestMigrationRequest body,
            RequestMigrationHandler handler,
            IValidator<RequestMigrationCommand> validator,
            CancellationToken ct) =>
        {
            var cmd = new RequestMigrationCommand(
                Guid.NewGuid(),
                body.RepositoryId,
                body.RepositoryName ?? string.Empty,
                body.GitUrl,
                body.Branch?.Trim() ?? string.Empty,   // empty => the repo's default branch
                body.Recipe,
                string.IsNullOrWhiteSpace(body.TriggeredBy) ? "manual" : body.TriggeredBy!);

            var result = await validator.ValidateAsync(cmd, ct);
            if (!result.IsValid)
            {
                var errors = result.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(gr => gr.Key, gr => gr.Select(x => x.ErrorMessage).ToArray());
                return Results.ValidationProblem(errors);
            }

            var dto = await handler.HandleAsync(cmd, ct);
            return Results.Created($"/api/migration/runs/{dto.Id}", dto);
        });

        // --- AwaitingReview decisions ---

        g.MapPost("{id:guid}/approve", async (
            Guid id,
            MigrationDecisionRequest? body,
            ApproveMigrationHandler handler,
            CancellationToken ct) =>
        {
            var res = await handler.HandleAsync(new ApproveMigrationCommand(id, body?.By), ct);
            return res.Applied ? Results.Ok(res) : Results.Problem(title: "Not applied", detail: res.Outcome, statusCode: 409);
        });

        g.MapPost("{id:guid}/reject", async (
            Guid id,
            MigrationDecisionRequest? body,
            RejectMigrationHandler handler,
            CancellationToken ct) =>
        {
            var res = await handler.HandleAsync(new RejectMigrationCommand(id, body?.By, body?.Reason), ct);
            return res.Applied ? Results.Ok(res) : Results.Problem(title: "Not applied", detail: res.Outcome, statusCode: 409);
        });

        return app;
    }
}

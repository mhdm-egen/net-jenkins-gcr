using System.Text.Json.Serialization;
using Cicd.Ai;
using CodeMigration.Api.Endpoints;
using CodeMigration.Application;
using CodeMigration.Domain.Abstractions;
using CodeMigration.Domain.Runs;
using CodeMigration.Infrastructure;
using CodeMigration.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.SqlServer;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddMigrationApplication();
builder.Services.AddMigrationInfrastructure(builder.Configuration);

// AI chokepoint for the fix-the-breaks pass. Soft-fails without Ai:ApiKey — the recipe checks
// IsConfigured and leaves the breaks for a human. Token usage is POSTed to the metering ledger
// when Metering:Api:BaseUrl is set (mirrors web-admin / deployment-api).
// AddCicdAi's shared AiExplanationRunner needs an IDistributedCache the host owns (no Redis here —
// this service doesn't cache insights, so the in-memory cache is sufficient).
builder.Services.AddDistributedMemoryCache();
builder.Services.AddCicdAi(builder.Configuration);

// Wolverine: the in-process bus drives the run executor off MigrationRunRequested; the SQL
// outbox lives in the Migration DB. No cross-service broker for v0 (the engine consumes an
// in-process domain event, not ci/deployment events), so the bus runs without RabbitMQ.
builder.Host.UseWolverine(opts =>
{
    opts.Discovery.IncludeAssembly(typeof(CodeMigration.Application.DependencyInjection).Assembly);

    // The run store + UnitOfWork resolve to types that need the scoped DbContext, which Wolverine's
    // generated handler code can't `new` up — service-locate them or the MigrationRunRequested handler
    // won't compile and runs stay Pending (mirrors deployment-api's repository handling).
    opts.CodeGeneration.AlwaysUseServiceLocationFor<IMigrationRunStore>();
    opts.CodeGeneration.AlwaysUseServiceLocationFor<IUnitOfWork>();
    // The recipe runner has an injected typed HttpClient (the NuGet version source) that generated
    // handler code can't construct inline — service-locate it too.
    opts.CodeGeneration.AlwaysUseServiceLocationFor<CodeMigration.Application.Abstractions.IMigrationRecipeRunner>();
    // Same for the PR publisher (typed HttpClient for the GitHub API).
    opts.CodeGeneration.AlwaysUseServiceLocationFor<CodeMigration.Application.Abstractions.IPullRequestPublisher>();

    // Agent-driven migration runs can take minutes; don't let Wolverine's 60s default cancel the handler.
    opts.DefaultExecutionTimeout = TimeSpan.FromMinutes(30);

    opts.UseEntityFrameworkCoreTransactions();

    var connection = builder.Configuration.GetConnectionString("Migration");
    if (!string.IsNullOrEmpty(connection))
        opts.PersistMessagesWithSqlServer(connection);
});

var app = builder.Build();

app.MapDefaultEndpoints();

// Apply EF migrations on startup (SQL may not be ready on cold start — retry).
if (builder.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<MigrationDbContext>();
    for (var attempt = 1; ; attempt++)
    {
        try { await db.Database.MigrateAsync(); break; }
        catch (Exception ex) when (attempt < 12)
        {
            app.Logger.LogWarning(ex, "DB migrate attempt {Attempt} failed; retrying in 5s…", attempt);
            await Task.Delay(TimeSpan.FromSeconds(5));
        }
    }
}

// Reap runs a previous process left mid-flight. The in-process executor doesn't survive a restart,
// so a Running/Publishing run would otherwise hang forever — fail it cleanly so it can be re-run.
// AwaitingReview runs are a passive, restart-safe pause and are left alone. Best-effort.
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<MigrationDbContext>();
        var stuck = await db.MigrationRuns
            .Where(r => r.Status == MigrationRunStatus.Running || r.Status == MigrationRunStatus.Publishing)
            .ToListAsync();
        if (stuck.Count > 0)
        {
            var now = TimeProvider.System.GetUtcNow();
            foreach (var run in stuck)
            {
                if (run.Status == MigrationRunStatus.Running)
                    run.Fail("Interrupted by a service restart — please re-run the migration.", null, now);
                else
                    run.PublishFailed("Interrupted by a service restart during delivery — please re-run the migration.", now);
            }
            await db.SaveChangesAsync();
            app.Logger.LogWarning("Reaped {Count} interrupted migration run(s) on startup.", stuck.Count);
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Startup reaper skipped (database not ready?).");
    }
}

if (app.Environment.IsDevelopment()) app.MapOpenApi();
if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();

app.MapGet("/", () => Results.Ok(new { name = "CodeMigration.Api", status = "ready" }));
app.MapMigrationEndpoints();

app.Run();

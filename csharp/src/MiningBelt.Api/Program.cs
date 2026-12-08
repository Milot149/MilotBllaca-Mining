using System.Globalization;
using System.Text.Json.Serialization;
using MiningBelt.Api;
using MiningBelt.Core;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(_ => AsteroidBelt.Load());
builder.Services.AddSingleton<SolutionStore>();
builder.Services.AddSingleton<JobManager>();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals);
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins("http://localhost:5173", "http://127.0.0.1:5173").AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();

var belt = app.Services.GetRequiredService<AsteroidBelt>();

app.MapGet("/api/health", () => Results.Ok(new
{
    ok = true,
    asteroids = belt.Count,
    projectRoot = DataLocator.FindProjectRoot(),
    cores = Environment.ProcessorCount,
}));

app.MapGet("/api/dataset", () =>
{
    var counts = new int[4];
    var mass = new double[4];
    for (int j = 0; j < belt.Count; j++) { counts[belt.Material[j]]++; mass[belt.Material[j]] += belt.Mass[j]; }
    return Results.Ok(new
    {
        mu = belt.Mu / 1e27,
        material = belt.Material,
        mass = belt.Mass.Select(m => Math.Round(m, 3)).ToArray(),
        a = belt.A.Select(v => v / 1e9).ToArray(),
        e = belt.E,
        inc = belt.Inc,
        raan = belt.Raan,
        argPeri = belt.ArgPeri,
        m0 = belt.M0,
        counts,
        totalMass = mass.Select(m => Math.Round(m, 1)).ToArray(),
    });
});

app.MapGet("/api/positions", (double? t) =>
{
    double day = Math.Clamp(t ?? 0, 0, Constants.MissionDays + 60);
    var x = new double[belt.Count];
    var y = new double[belt.Count];
    for (int j = 0; j < belt.Count; j++)
    {
        var r = belt.Eph(j, day).R;
        x[j] = Math.Round(r.X / 1e9, 3);
        y[j] = Math.Round(r.Y / 1e9, 3);
    }
    return Results.Ok(new { t = day, x, y });
});

app.MapGet("/api/solutions", (SolutionStore store) => Results.Ok(store.List()));

app.MapGet("/api/solutions/{name}", (string name, SolutionStore store) =>
    store.Report(name) is { } r ? Results.Ok(r) : Results.NotFound());

app.MapGet("/api/solutions/{name}/submission", (string name, SolutionStore store) =>
{
    var path = store.PathOf(name);
    if (path == null) return Results.NotFound();
    var tmp = Path.Combine(Path.GetTempPath(), $"submission_{name}.json");
    var sol = Solution.Load(path);
    Submission.Write(tmp, sol.ToChromosome(), name, $"min material {(sol.Score ?? Lns.ScoreOf(belt, sol)):F4}");
    return Results.File(File.ReadAllBytes(tmp), "application/json", $"submission_{name}.json");
});

app.MapGet("/api/validate", () =>
{
    var f = Evaluator.Fitness(belt, Evaluator.ExampleSolution().ToChromosome());
    var rows = f.Legs.Select((l, i) => new
    {
        leg = i + 1,
        asteroid = l.Ast,
        officialDv = Evaluator.OfficialExampleDv[i],
        ourDv = Math.Round(l.Dv, 2),
        match = Math.Abs(Math.Round(l.Dv, 2) - Evaluator.OfficialExampleDv[i]) < 0.006,
        fuel = Math.Round(l.Fuel, 2),
    }).ToList();
    return Results.Ok(new
    {
        score = f.Score,
        officialScore = Evaluator.OfficialExampleScore,
        allMatch = rows.All(r => r.match) && Math.Abs(f.Score - Evaluator.OfficialExampleScore) < 1e-6,
        legs = rows,
    });
});

app.MapPost("/api/solve", (SolveRequest req, JobManager jobs) =>
{
    if (req.BeamWidth is < 1 or > 1000 || req.NCandidates is < 1 or > 2000 || req.LnsMinutes is < 0 or > 240)
        return Results.BadRequest(new { error = "parameters out of range" });
    var job = jobs.Start(req);
    return Results.Ok(job.View());
});

app.MapGet("/api/jobs", (JobManager jobs) => Results.Ok(jobs.All()));

app.MapGet("/api/jobs/{id}", (string id, JobManager jobs) =>
    jobs.Get(id) is { } j ? Results.Ok(j.View()) : Results.NotFound());

app.MapPost("/api/jobs/{id}/cancel", (string id, JobManager jobs) =>
{
    var j = jobs.Get(id);
    if (j == null) return Results.NotFound();
    j.Cts.Cancel();
    return Results.Ok(j.View());
});

app.Run();

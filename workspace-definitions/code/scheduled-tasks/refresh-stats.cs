[task: Curiosity.Tasks.Name("Refresh Stats")]
[task: Curiosity.Tasks.UID("StatsReFresh1111111111")]
[task: Curiosity.Tasks.Schedule("*/15 * * * *")]

// Runs every 15 minutes (cron is UTC). Precomputes the Medicine Explorer counts
// and writes them as JSON into a single reserved-key StatsSnapshot node. The
// "stats" endpoint only ever READS that node, so no user request pays the
// aggregation cost and concurrent requests can't stampede the graph.
//
// Idempotent: each run overwrites the snapshot (last-write-wins). Keep the
// StatsResponse shape and SnapshotKey identical to endpoints/stats.cs — the two
// compile independently, so any drift silently breaks deserialization.
// See the curiosity-scheduled-tasks skill (.claude/skills/) for the full pattern.

class StatsResponse
{
    public int    MedicineCount   { get; set; }
    public int    SideEffectCount { get; set; }
    public int    IndicationCount { get; set; }
    public string GeneratedAtUtc  { get; set; }
    public bool   FromCache       { get; set; }
}

const string SnapshotKey = "__stats_snapshot_v1";

try
{
    var stats = new StatsResponse
    {
        MedicineCount   = (int)Q().StartAt(N.Medicine.Type).Count(),
        SideEffectCount = (int)Q().StartAt(N.SideEffect.Type).Count(),
        IndicationCount = (int)Q().StartAt(N.Indication.Type).Count(),
        GeneratedAtUtc  = DateTime.UtcNow.ToString("o"),
        FromCache       = false,
    };

    var json   = Newtonsoft.Json.JsonConvert.SerializeObject(stats);
    var locked = await Graph.GetOrAddLockedAsync(N.StatsSnapshot.Type, SnapshotKey);
    locked.SetString(N.StatsSnapshot.Id,        SnapshotKey);
    locked.SetString(N.StatsSnapshot.Content,   json);
    locked.SetString(N.StatsSnapshot.CreatedAt, stats.GeneratedAtUtc);
    await Graph.CommitAsync(locked);

    Logger.LogInformation("Stats snapshot refreshed: {Count} medicines.", stats.MedicineCount);
    return new { ok = true, generatedAtUtc = stats.GeneratedAtUtc, medicineCount = stats.MedicineCount };
}
catch (Exception ex)
{
    // Never throw out of a scheduled task — log and report failure so the run
    // record is clean and the previous good snapshot stays in place.
    Logger.LogError(ex, "Stats snapshot refresh failed");
    return new { ok = false, error = ex.Message };
}

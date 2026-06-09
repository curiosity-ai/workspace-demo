[endpoint: Curiosity.Endpoints.Path("stats")]
[endpoint: Curiosity.Endpoints.AccessMode("AllUsers")]
[endpoint: Curiosity.Endpoints.ReadOnly]

// READ ONLY. Returns the precomputed counts snapshot written by the "Refresh Stats"
// scheduled task (scheduled-tasks/refresh-stats.cs). It never computes on the
// request path, so latency is tiny and constant and concurrent calls can't
// stampede the graph. Keep StatsResponse + SnapshotKey identical to the task.
// See the curiosity-scheduled-tasks skill for the full pattern.

class StatsResponse
{
    public int    MedicineCount   { get; set; }
    public int    SideEffectCount { get; set; }
    public int    IndicationCount { get; set; }
    public string GeneratedAtUtc  { get; set; }
    public bool   FromCache       { get; set; }
}

const string SnapshotKey       = "__stats_snapshot_v1";
const int    StaleAfterMinutes = 60;

try
{
    var cached = Q().StartAt(N.StatsSnapshot.Type, SnapshotKey).AsEnumerable().FirstOrDefault();
    if (cached != null && cached.UID.IsNotNull())
    {
        var json = cached.GetString(N.StatsSnapshot.Content);
        if (!string.IsNullOrEmpty(json))
        {
            var hit = Newtonsoft.Json.JsonConvert.DeserializeObject<StatsResponse>(json);
            if (hit != null)
            {
                hit.FromCache = true;

                var createdRaw = cached.GetString(N.StatsSnapshot.CreatedAt);
                System.DateTime createdAt;
                if (System.DateTime.TryParse(createdRaw, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.RoundtripKind, out createdAt)
                    && createdAt < System.DateTime.UtcNow.AddMinutes(-StaleAfterMinutes))
                {
                    Logger.LogWarning("Stats snapshot is stale — is the 'Refresh Stats' scheduled task running?");
                }

                return hit;
            }
        }
    }
}
catch (Exception ex)
{
    Logger.LogWarning(ex, "Failed to read stats snapshot");
}

// Cold cache: the task hasn't produced a snapshot yet. Return an empty shape so
// the UI can show a "preparing…" state instead of erroring.
return new StatsResponse { FromCache = false, GeneratedAtUtc = null };

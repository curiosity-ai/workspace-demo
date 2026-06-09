[endpoint: Curiosity.Endpoints.Path("medicines/similar")]
[endpoint: Curiosity.Endpoints.AccessMode("AllUsers")]
[endpoint: Curiosity.Endpoints.ReadOnly]

// "More like this" using the Curiosity Similarity Engine:
//   https://docs.curiosity.ai/workspace-build/similarity-and-vector-search/similarity-engine
//
// Given a seed Medicine (by its Id/key), it FUSES several similarity signals into
// one ranked list of similar medicines:
//   - SimilarName        : semantic/vector similarity on the name. Needs AI Search
//                          (embeddings) enabled on Medicine.Name — see
//                          search-configuration/INSTRUCTIONS.md. If it isn't enabled
//                          this signal is simply empty and the graph signals below
//                          still produce a ranking (graceful degradation).
//   - SharedSideEffects  : graph co-occurrence — medicines that share a side effect.
//   - SharedIndications  : graph co-occurrence — medicines that share an indication.
//   - DeclaredSubstitute : the seed's explicit HasSubstitute edges (strongest signal).
// Signals are combined with Reciprocal Rank Fusion; an optional rule restricts
// results to a therapeutic class. See the curiosity-graph-queries skill (.claude/skills/).
//
// Call from the front-end with:
//   await Mosaik.API.Endpoints.CallAsync<List<SimilarItem>>("medicines/similar",
//                                  new { MedicineId = "augmentin-625-duo" });

class SimilarRequest
{
    public string MedicineId       { get; set; }   // the seed medicine's Id (key)
    public string TherapeuticClass { get; set; }   // optional: restrict results to this class
}

class SimilarItem
{
    public string Uid   { get; set; }
    public string Id    { get; set; }
    public string Name  { get; set; }
    public float  Score { get; set; }
}

var request = Body.FromJson<SimilarRequest>();
if (request == null || string.IsNullOrWhiteSpace(request.MedicineId))
    return new List<SimilarItem>();

var seed = Q().StartAt(N.Medicine.Type, request.MedicineId).AsEnumerable().FirstOrDefault();
if (seed == null || !seed.UID.IsNotNull())
    return new List<SimilarItem>();

var seedUID  = seed.UID;
var seedName = seed.GetString(N.Medicine.Name);

var result = await Q()
    .StartAt(seedUID)
    .ToSimilarity(o => o
        .MaxCandidates(200)
        .MaxCandidatesPerSignal(100))

    .AddSignal("SimilarName", s => s
        .Describe("Semantic similarity on the medicine name")
        .Weight(1.0f)
        .Limit(100)
        .From(ctx => ctx.Graph.Query()
            .StartAtSimilarText(seedName, nodeTypes: new[] { N.Medicine.Type }, count: 100)
            .Except(ctx.Subjects)
            .AsUIDEnumerable()))

    .AddSignal("SharedSideEffects", s => s
        .Describe("Medicines that share a side effect with the seed")
        .Weight(0.7f)
        .From(ctx => ctx.Graph.Query()
            .StartAt(ctx.Subjects)
            .Out(N.SideEffect.Type, E.HasSideEffect)
            .Out(N.Medicine.Type,   E.HasSideEffect)
            .Except(ctx.Graph.Query().StartAt(ctx.Subjects))
            .AsUIDEnumerable()))

    .AddSignal("SharedIndications", s => s
        .Describe("Medicines that share an indication with the seed")
        .Weight(0.5f)
        .From(ctx => ctx.Graph.Query()
            .StartAt(ctx.Subjects)
            .Out(N.Indication.Type, E.HasIndication)
            .Out(N.Medicine.Type,   E.HasIndication)
            .Except(ctx.Graph.Query().StartAt(ctx.Subjects))
            .AsUIDEnumerable()))

    .AddSignal("DeclaredSubstitute", s => s
        .Describe("Medicines the seed explicitly lists as substitutes")
        .Weight(1.2f)
        .From(ctx => ctx.Graph.Query()
            .StartAt(ctx.Subjects)
            .Out(N.Medicine.Type, E.HasSubstitute)
            .AsUIDEnumerable()))

    .Fuse(f => f.UsingReciprocalRankFusion(o => o.RankOffset(60)))

    .AddRule("TherapeuticClassFilter", r =>
    {
        r.Enabled(!string.IsNullOrEmpty(request.TherapeuticClass));
        r.Filter((ctx, candidates) => ctx.Graph.Query()
            .StartAt(candidates)
            .Where(n => n.GetString(N.Medicine.TherapeuticClass) == request.TherapeuticClass)
            .AsUIDEnumerable());
    })

    .ExecuteAsync(CancellationToken);

// SimilarityResult.Scores is the final fused ranking (Dictionary<UID128, float>).
// Map the top results to friendly fields for the caller.
return result.Scores
    .OrderByDescending(kv => kv.Value)
    .Take(25)
    .Select(kv =>
    {
        var node = Graph.Get(kv.Key);
        return new SimilarItem
        {
            Uid   = kv.Key.ToString(),
            Id    = node.GetString(N.Medicine.Id),
            Name  = node.GetString(N.Medicine.Name),
            Score = kv.Value,
        };
    })
    .ToList();

[endpoint: Curiosity.Endpoints.Path("medicines/related")]
[endpoint: Curiosity.Endpoints.AccessMode("AllUsers")]
[endpoint: Curiosity.Endpoints.ReadOnly]

// Business logic over the graph: given a Medicine key (its Id), walk the edges to
// return that medicine's side effects, indications and substitutes in one call.
// Demonstrates Out() traversal from a typed key. Call with:
//   await Mosaik.API.Endpoints.CallAsync<RelatedResponse>("medicines/related", new { MedicineId = "augmentin-625-duo" });

class RelatedRequest
{
    public string MedicineId { get; set; }
}

class RelatedResponse
{
    public string       Medicine    { get; set; }
    public List<string> SideEffects { get; set; } = new List<string>();
    public List<string> Indications { get; set; } = new List<string>();
    public List<string> Substitutes { get; set; } = new List<string>();
}

var request = Body.FromJson<RelatedRequest>();
if (request == null || string.IsNullOrWhiteSpace(request.MedicineId))
    return new RelatedResponse();

var medicine = Q().StartAt(N.Medicine.Type, request.MedicineId).AsEnumerable().FirstOrDefault();
if (medicine == null || !medicine.UID.IsNotNull())
    return new RelatedResponse();

var response = new RelatedResponse { Medicine = medicine.GetString(N.Medicine.Name) };

foreach (var n in Q().StartAt(N.Medicine.Type, request.MedicineId).Out(N.SideEffect.Type, E.HasSideEffect).Take(100).AsEnumerable())
    response.SideEffects.Add(n.GetString(N.SideEffect.Name));

foreach (var n in Q().StartAt(N.Medicine.Type, request.MedicineId).Out(N.Indication.Type, E.HasIndication).Take(100).AsEnumerable())
    response.Indications.Add(n.GetString(N.Indication.Name));

foreach (var n in Q().StartAt(N.Medicine.Type, request.MedicineId).Out(N.Medicine.Type, E.HasSubstitute).Take(100).AsEnumerable())
    response.Substitutes.Add(n.GetString(N.Medicine.Name));

return response;

[endpoint: Curiosity.Endpoints.Path("medicines/search")]
[endpoint: Curiosity.Endpoints.AccessMode("AllUsers")]
[endpoint: Curiosity.Endpoints.ReadOnly]

// Full-text search over Medicine names, paginated.
// Requires Full-Text Search enabled on Medicine.Name (see search-configuration/INSTRUCTIONS.md).
// With no query it just lists medicines. Call from the front-end with:
//   await Mosaik.API.Endpoints.CallAsync<EmitResult>("medicines/search", new { Query = "amox", Page = 0 });
// See the curiosity-endpoints and curiosity-graph-queries skills for details.

class SearchRequest
{
    public string Query { get; set; }
    public int    Page  { get; set; }
}

const int pageSize = 25;
var request = string.IsNullOrWhiteSpace(Body) ? new SearchRequest() : Body.FromJson<SearchRequest>();

if (string.IsNullOrWhiteSpace(request.Query))
    return Q().StartAt(N.Medicine.Type).Skip(request.Page * pageSize).Take(pageSize).Emit();

return Q().StartSearch(N.Medicine.Type, N.Medicine.Name,
                       SearchExpression.For(SearchToken.StartsWith(request.Query), request.Query))
          .Skip(request.Page * pageSize).Take(pageSize).Emit();

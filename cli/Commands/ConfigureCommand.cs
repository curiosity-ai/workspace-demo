using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace McpDemo.Cli.Commands;

/// <summary>
/// Applies the demo's <c>workspace-config.json</c> (search / AI-search / facets / NLP /
/// synonyms / reparse) by calling the workspace's EXISTING admin endpoints with the
/// library token as a bearer token. No endpoint is added to the workspace. Every call
/// is best-effort and non-fatal so a single unsupported item never aborts the deploy;
/// failures are reported with a "configure manually in the admin UI" hint.
/// </summary>
internal static class ConfigureCommand
{
    public static Task RunAsync() => RunAsync(DemoManifest.Load());

    public static async Task RunAsync(DemoManifest demo)
    {
        var config = WorkspaceConfig.Load(demo.WorkspaceConfigPath);
        if (config is null)
        {
            Out.Skip("workspace configuration (no workspace-config.json in the demo folder).");
            return;
        }
        if (config.IsEmpty)
        {
            Out.Info("workspace-config.json has nothing to apply.");
            return;
        }

        var url = Repo.CuriosityUrl;
        var apiToken = Repo.Get(Repo.LibraryTokenVar);
        if (Repo.IsPlaceholder(apiToken))
            throw new CliException(
                $"Missing {Repo.LibraryTokenVar} (must be a system-admin library token).\n" +
                $"Set it in {Repo.RootDir}/.env — see {Repo.RootDir}/docs/API-KEYS.md");

        var baseUrl = url.EndsWith("/", StringComparison.Ordinal) ? url : url + "/";
        var lang = string.IsNullOrWhiteSpace(config.Language) ? "en" : config.Language!;

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        http.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiToken);

        Out.Step("Applying workspace configuration via existing admin endpoints...");
        var ok = 0;
        var failed = 0;
        void Tally(bool success) { if (success) ok++; else failed++; }

        // 1. Language — download/enable NLP models.
        if (!string.IsNullOrWhiteSpace(config.Language))
        {
            Tally(await PostAsync(http, baseUrl + $"api/nlp/pipelines/configure-language?language={Esc(lang)}",
                content: null, $"configure-language {lang}"));
        }

        // 2. Full-text search — one SimpleTextIndex per (nodeType, field).
        foreach (var f in config.FullTextSearch)
        {
            if (!Valid(f.NodeType, f.Field)) continue;
            var body = Settings(("FieldName", f.Field));
            Tally(await PostAsync(http,
                baseUrl + $"api/index/new?indexType=SimpleTextIndex&nodeType={Esc(f.NodeType)}",
                body, $"full-text index {f.NodeType}.{f.Field}"));
        }

        // 3. AI / vector search — one SentenceEmbeddingsIndex per field, then enable AI search.
        if (config.AiSearch is { } ai)
        {
            foreach (var idx in ai.Indexes)
            {
                if (!Valid(idx.NodeType, idx.Field)) continue;
                var body = Settings(("FieldName", idx.Field), ("ChunkText", idx.ChunkText.ToString().ToLowerInvariant()));
                Tally(await PostAsync(http,
                    baseUrl + $"api/index/new?indexType=SentenceEmbeddingsIndex&nodeType={Esc(idx.NodeType)}",
                    body, $"AI-search index {idx.NodeType}.{idx.Field}{(idx.ChunkText ? " (chunked)" : "")}"));
            }

            Tally(await PostAsync(http, baseUrl + "api/aisearch/preferences",
                JsonContent.Create(new { Enabled = ai.Enabled }), $"AI-search enabled={ai.Enabled}"));
        }

        // 4. Facets / filters.
        if (config.Facets is { } facets)
        {
            var body = JsonContent.Create(new
            {
                DefaultIgnoreTypes    = facets.DefaultIgnoreTypes,
                SaveViewsOf           = facets.SaveViewsOf,
                DefaultRelatedFacets  = facets.DefaultRelatedFacets,
                ExcludedFromTimestamp = facets.ExcludedFromTimestamp,
            });
            Tally(await SendAsync(http, HttpMethod.Put, baseUrl + "api/search/facets/settings", body, "facet settings"));
        }

        // 5. NLP — pipeline + register-for-field, node spotters, entity linking.
        if (config.Nlp is { } nlp)
        {
            if (nlp.Pipeline is { } pipeline)
            {
                var newUrl = baseUrl +
                    $"api/nlp/pipelines/new?language={Esc(lang)}&name={Esc(pipeline.Name)}&forSearch={pipeline.ForSearch.ToString().ToLowerInvariant()}";
                var pipelineUid = await PostForStringAsync(http, newUrl, $"create pipeline '{pipeline.Name}'");
                Tally(pipelineUid is not null);

                if (pipelineUid is not null)
                {
                    foreach (var reg in pipeline.RegisterFor)
                    {
                        if (!Valid(reg.NodeType, reg.Field)) continue;
                        Tally(await PostAsync(http,
                            baseUrl + $"api/nlp/pipelines/register/node?pipelineUID={Esc(pipelineUid)}&nodeType={Esc(reg.NodeType)}&fieldName={Esc(reg.Field)}",
                            content: null, $"register pipeline for {reg.NodeType}.{reg.Field}"));
                    }
                }
            }

            foreach (var sp in nlp.NodeSpotters)
            {
                if (!Valid(sp.NodeType, sp.Field)) continue;
                var body = JsonContent.Create(new
                {
                    NodeType             = sp.NodeType,
                    FieldName            = sp.Field,
                    Language             = lang,
                    IncludeAlias         = sp.IncludeAlias,
                    IgnoreCase           = sp.IgnoreCase,
                    IgnoreNumbers        = sp.IgnoreNumbers,
                    MinimumLength        = sp.MinimumLength,
                    Exceptions           = Array.Empty<string>(),
                    RefreshIfNodeChanged = true,
                    ParallelizeBuild     = false,
                });
                Tally(await PostAsync(http, baseUrl + "api/nlp/models/new/spotter-from-graph",
                    body, $"node spotter {sp.NodeType}.{sp.Field}"));
            }

            foreach (var link in nlp.Linking)
            {
                var body = JsonContent.Create(new
                {
                    EntityType       = link.EntityType,
                    NodeType         = link.NodeType,
                    EdgeTypeToEntity = link.EdgeTypeToEntity,
                    EdgeTypeToNode   = link.EdgeTypeToNode,
                    AddIfNotFound    = link.AddIfNotFound,
                    IgnoreCase       = link.IgnoreCase,
                    IndexOf          = new { NodeType = link.DataNodeType, FieldName = link.DataNodeField },
                });
                Tally(await SendAsync(http, HttpMethod.Put, baseUrl + "api/nlp/entities/linking",
                    body, $"entity linking {link.EntityType} -> {link.NodeType}"));
            }
        }

        // 6. Synonyms — the importer reads but does not yet apply these.
        foreach (var s in config.Synonyms)
        {
            if (string.IsNullOrWhiteSpace(s.Token)) continue;
            var query =
                $"api/search/synonyms/for?token={Esc(s.Token)}&lang={Esc(s.Language)}" +
                $"&ignoreCase={s.IgnoreCase.ToString().ToLowerInvariant()}&replace={s.Replace.ToString().ToLowerInvariant()}";
            var body = JsonContent.Create(new { Synonyms = s.Synonyms, Alternates = s.Alternates, Blocked = s.Blocked });
            Tally(await SendAsync(http, HttpMethod.Put, baseUrl + query, body, $"synonyms for '{s.Token}'"));
        }

        // 7. Reparse — run NLP over the already-ingested nodes.
        foreach (var r in config.Reparse)
        {
            if (!Valid(r.NodeType, r.Field)) continue;
            Tally(await PostAsync(http,
                baseUrl + $"api/nlp/pipelines/reparse?nodeType={Esc(r.NodeType)}&fieldName={Esc(r.Field)}",
                content: null, $"reparse {r.NodeType}.{r.Field}"));
        }

        Out.Info($"Configuration applied: {ok} succeeded, {failed} failed (see log above).");
    }

    private static string Esc(string s) => Uri.EscapeDataString(s);

    private static bool Valid(string nodeType, string field) =>
        !string.IsNullOrWhiteSpace(nodeType) && !string.IsNullOrWhiteSpace(field);

    // Builds a List<Setting>-shaped body for the /api/index/new endpoint.
    private static HttpContent Settings(params (string Name, string Value)[] settings)
    {
        var list = new object[settings.Length];
        for (int i = 0; i < settings.Length; i++)
            list[i] = new { Name = settings[i].Name, Value = settings[i].Value };
        return JsonContent.Create(list);
    }

    private static Task<bool> PostAsync(HttpClient http, string uri, HttpContent? content, string label)
        => SendAsync(http, HttpMethod.Post, uri, content, label);

    private static async Task<bool> SendAsync(
        HttpClient http, HttpMethod method, string uri, HttpContent? content, string label)
    {
        try
        {
            using var request = new HttpRequestMessage(method, uri) { Content = content };
            using var response = await http.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                Out.Info($"  [ok] {label}");
                return true;
            }

            Out.Info($"  [!!] {label} -> HTTP {(int)response.StatusCode} {response.ReasonPhrase} (configure manually in the admin UI)");
            return false;
        }
        catch (Exception ex)
        {
            Out.Info($"  [!!] {label} -> {ex.Message} (configure manually in the admin UI)");
            return false;
        }
    }

    // POSTs and returns the (unquoted) string body on success, else null.
    private static async Task<string?> PostForStringAsync(HttpClient http, string uri, string label)
    {
        try
        {
            using var response = await http.PostAsync(uri, content: null);
            if (!response.IsSuccessStatusCode)
            {
                Out.Info($"  [!!] {label} -> HTTP {(int)response.StatusCode} {response.ReasonPhrase} (configure manually in the admin UI)");
                return null;
            }

            var body = (await response.Content.ReadAsStringAsync()).Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(body))
            {
                Out.Info($"  [!!] {label} -> empty response (configure manually in the admin UI)");
                return null;
            }

            Out.Info($"  [ok] {label} (uid {body})");
            return body;
        }
        catch (Exception ex)
        {
            Out.Info($"  [!!] {label} -> {ex.Message} (configure manually in the admin UI)");
            return null;
        }
    }
}

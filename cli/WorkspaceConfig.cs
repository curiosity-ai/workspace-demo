using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace McpDemo.Cli;

/// <summary>
/// Declarative model of <c>workspace-config.json</c> — the admin-UI configuration a
/// demo needs beyond code + data. The <c>import-workspace-definitions</c> bundle
/// carries the endpoints; this file carries the search / NLP / facet / synonym
/// settings, which the CLI applies by calling the workspace's EXISTING admin
/// endpoints (no endpoint is added to the workspace). Every section is optional, so a
/// demo declares only what it needs. See <see cref="Commands.ConfigureCommand"/>.
/// </summary>
internal sealed record WorkspaceConfig
{
    /// <summary>Language code to enable/download NLP models for (e.g. <c>en</c>).</summary>
    public string? Language { get; init; }

    /// <summary>Full-text search: one entry per (nodeType, field) to make searchable.</summary>
    public List<FieldRef> FullTextSearch { get; init; } = new();

    /// <summary>AI / vector search configuration.</summary>
    public AiSearchConfig? AiSearch { get; init; }

    /// <summary>Facet / filter defaults.</summary>
    public FacetsConfig? Facets { get; init; }

    /// <summary>NLP pipeline + spotters + entity linking.</summary>
    public NlpConfig? Nlp { get; init; }

    /// <summary>Search synonyms (the importer does not apply these from a bundle).</summary>
    public List<SynonymEntry> Synonyms { get; init; } = new();

    /// <summary>Fields to reparse after configuration so NLP runs over existing nodes.</summary>
    public List<FieldRef> Reparse { get; init; } = new();

    internal sealed record FieldRef
    {
        public string NodeType { get; init; } = "";
        public string Field { get; init; } = "";
    }

    internal sealed record AiSearchConfig
    {
        public bool Enabled { get; init; } = true;
        public List<AiIndex> Indexes { get; init; } = new();
    }

    internal sealed record AiIndex
    {
        public string NodeType { get; init; } = "";
        public string Field { get; init; } = "";
        public bool ChunkText { get; init; }
    }

    internal sealed record FacetsConfig
    {
        public string[] DefaultRelatedFacets { get; init; } = Array.Empty<string>();
        public string[] ExcludedFromTimestamp { get; init; } = Array.Empty<string>();
        public string[] DefaultIgnoreTypes { get; init; } = Array.Empty<string>();
        public string[] SaveViewsOf { get; init; } = Array.Empty<string>();
    }

    internal sealed record NlpConfig
    {
        public PipelineConfig? Pipeline { get; init; }
        public List<NodeSpotter> NodeSpotters { get; init; } = new();
        public List<LinkingEntry> Linking { get; init; } = new();
    }

    internal sealed record PipelineConfig
    {
        public string Name { get; init; } = "Data Parsing";
        public bool ForSearch { get; init; }
        public List<FieldRef> RegisterFor { get; init; } = new();
    }

    internal sealed record NodeSpotter
    {
        public string NodeType { get; init; } = "";
        public string Field { get; init; } = "";
        public bool IgnoreCase { get; init; } = true;
        public bool IncludeAlias { get; init; } = true;
        public bool IgnoreNumbers { get; init; }
        public int MinimumLength { get; init; } = 4;
    }

    internal sealed record LinkingEntry
    {
        public string EntityType { get; init; } = "";
        public string NodeType { get; init; } = "";
        public string DataNodeType { get; init; } = "";
        public string DataNodeField { get; init; } = "";
        public string? EdgeTypeToEntity { get; init; }
        public string? EdgeTypeToNode { get; init; }
        public bool AddIfNotFound { get; init; }
        public bool IgnoreCase { get; init; } = true;
    }

    internal sealed record SynonymEntry
    {
        public string Token { get; init; } = "";
        public string Language { get; init; } = "en";
        public bool IgnoreCase { get; init; } = true;
        public bool Replace { get; init; }
        public string[] Synonyms { get; init; } = Array.Empty<string>();
        public string[] Alternates { get; init; } = Array.Empty<string>();
        public string[] Blocked { get; init; } = Array.Empty<string>();
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Loads the config from <paramref name="path"/>, or null if it does not exist.</summary>
    public static WorkspaceConfig? Load(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        return JsonSerializer.Deserialize<WorkspaceConfig>(File.ReadAllText(path), JsonOptions)
               ?? throw new CliException($"Could not parse {path}");
    }

    /// <summary>True when there is nothing to apply.</summary>
    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(Language)
        && FullTextSearch.Count == 0
        && (AiSearch is null || AiSearch.Indexes.Count == 0)
        && Facets is null
        && Nlp is null
        && Synonyms.Count == 0
        && Reparse.Count == 0;
}

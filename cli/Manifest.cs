using System.IO;
using System.Text.Json;

namespace McpDemo.Cli;

/// <summary>
/// Describes the layout of a demo folder so the CLI can be pointed at any repo
/// (not just this template). Loaded from <c>demo.json</c> in <see cref="Repo.SourceDir"/>;
/// when absent, a manifest is synthesized from the old convention (single <c>*.sln</c>
/// + fixed relative paths) so existing demos keep working with no manifest.
///
/// All path fields are relative to the demo folder (<see cref="Repo.SourceDir"/>).
/// </summary>
internal sealed record DemoManifest
{
    /// <summary>Display/project name (used only in log output).</summary>
    public string Name { get; init; } = "Curiosity Workspace";

    /// <summary>Name shown for the data-connector source in the workspace.</summary>
    public string? ConnectorName { get; init; }

    /// <summary>Path to the data-connector <c>.csproj</c>.</summary>
    public string DataConnector { get; init; } = "";

    /// <summary>Path to the front-end <c>.csproj</c>.</summary>
    public string FrontEnd { get; init; } = "";

    /// <summary>Path to the built h5 output folder uploaded to the workspace.</summary>
    public string FrontEndOutput { get; init; } = "";

    /// <summary>Path to the workspace-definitions folder imported by curiosity-cli.</summary>
    public string WorkspaceDefinitions { get; init; } = "workspace-definitions";

    /// <summary>Optional path to the workspace-config.json applied by the configure step.</summary>
    public string? WorkspaceConfig { get; init; }

    /// <summary>
    /// Optional path to the workspace <c>.csproj</c> that the <c>native</c> backend runs
    /// (<c>dotnet run --project …</c>) to start a workspace directly, without Docker.
    /// Only required when using the native backend; the docker backend ignores it.
    /// </summary>
    public string? Workspace { get; init; }

    // ── Resolved absolute paths ──────────────────────────────────────────────────

    public string DataConnectorPath => Resolve(DataConnector);
    public string FrontEndPath => Resolve(FrontEnd);
    public string FrontEndOutputPath => Resolve(FrontEndOutput);
    public string WorkspaceDefinitionsPath => Resolve(WorkspaceDefinitions);
    public string? WorkspaceConfigPath =>
        string.IsNullOrWhiteSpace(WorkspaceConfig) ? null : Resolve(WorkspaceConfig!);
    public string? WorkspacePath =>
        string.IsNullOrWhiteSpace(Workspace) ? null : Resolve(Workspace!);

    private static string Resolve(string relative) =>
        Path.GetFullPath(Path.Combine(Repo.SourceDir, relative.Replace('\\', '/')));

    private const string FileName = "demo.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>
    /// Loads <c>demo.json</c> from the demo folder, or synthesizes a manifest from the
    /// old single-<c>.sln</c> convention when the file is absent.
    /// </summary>
    public static DemoManifest Load()
    {
        var manifestPath = Path.Combine(Repo.SourceDir, FileName);
        if (File.Exists(manifestPath))
        {
            var manifest = JsonSerializer.Deserialize<DemoManifest>(File.ReadAllText(manifestPath), JsonOptions)
                           ?? throw new CliException($"Could not parse {manifestPath}");
            manifest.Validate(manifestPath);
            return manifest;
        }

        // No manifest: fall back to the convention used before demo.json existed.
        var project = Repo.DetectProjectName();
        return new DemoManifest
        {
            Name                 = project,
            ConnectorName        = project,
            DataConnector        = $"data-connector/{project}.DataConnector.csproj",
            FrontEnd             = $"custom-front-end/{project}.FrontEnd.csproj",
            FrontEndOutput       = "custom-front-end/bin/Release/netstandard2.0/h5",
            WorkspaceDefinitions = "workspace-definitions",
            WorkspaceConfig      = "workspace-config.json",
        };
    }

    private void Validate(string manifestPath)
    {
        void Require(string value, string field)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new CliException($"{manifestPath}: missing required field \"{field}\".");
        }

        Require(DataConnector, nameof(DataConnector));
        Require(FrontEnd, nameof(FrontEnd));
        Require(FrontEndOutput, nameof(FrontEndOutput));
        Require(WorkspaceDefinitions, nameof(WorkspaceDefinitions));
    }
}

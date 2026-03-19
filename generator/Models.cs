using System.Text.Json.Serialization;

namespace CuriosityGenerator;

record GeneratorConfig
{
    [JsonPropertyName("projectName")]   public string           ProjectName   { get; init; } = "MyProject";
    [JsonPropertyName("workspaceName")] public string           WorkspaceName { get; init; } = "My Workspace";
    [JsonPropertyName("nodes")]         public List<NodeConfig> Nodes         { get; init; } = [];
    [JsonPropertyName("edges")]         public List<EdgeConfig> Edges         { get; init; } = [];
    [JsonPropertyName("frontEnd")]      public FrontEndConfig?  FrontEnd      { get; init; }
}

record NodeConfig
{
    [JsonPropertyName("name")]             public string               Name             { get; init; } = "";
    [JsonPropertyName("keyField")]         public string               KeyField         { get; init; } = "Id";
    [JsonPropertyName("overwrite")]        public bool                 Overwrite        { get; init; } = false;
    [JsonPropertyName("properties")]       public List<PropertyConfig> Properties       { get; init; } = [];
    [JsonPropertyName("generatePreview")]  public bool?                GeneratePreview  { get; init; }
    [JsonPropertyName("displayName")]      public string?              DisplayName      { get; init; }
    [JsonPropertyName("color")]            public string?              Color            { get; init; }
    [JsonPropertyName("icon")]             public string?              Icon             { get; init; }
    [JsonPropertyName("sidebar")]          public bool                 Sidebar          { get; init; } = false;
}

record PropertyConfig
{
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("type")] public string Type { get; init; } = "string";
}

record EdgeConfig
{
    [JsonPropertyName("fromNode")] public string FromNode { get; init; } = "";
    [JsonPropertyName("toNode")]   public string ToNode   { get; init; } = "";
    [JsonPropertyName("name")]     public string Name     { get; init; } = "";
    [JsonPropertyName("hasMany")]  public bool   HasMany  { get; init; } = true;
}

record FrontEndConfig
{
    [JsonPropertyName("primaryNode")] public string PrimaryNode { get; init; } = "";
}
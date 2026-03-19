# Custom Scripts (Endpoints and ChatAI Tools)

Scripts in this directory run inside the Curiosity Workspace runtime. They use a special syntax that is not standard C# and are uploaded via `curiosity-cli`.

## Upload

```bash
# Upload all workspace definitions (endpoints + ChatAI tools) at once
curiosity-cli import-workspace-definitions -s http://localhost:8080/ -t $CURIOSITY_API_TOKEN \
  --import-path workspace-definitions --zip true
```

Or use the script:
```bash
./scripts/run-demo.sh
```

## Structure

```
workspace-definitions/code/
├── endpoints/
│   └── hello.cs                    # Sample REST endpoint
└── chat-ai-tools/
    └── .gitkeep                    # Add your ChatAI tools here
```

## Writing Endpoints

Endpoint files are plain `.cs` files with header attributes:

```csharp
[endpoint: Curiosity.Endpoints.Path("my-endpoint")]
[endpoint: Curiosity.Endpoints.AccessMode("AllUsers")]

// Global scope has: Graph, Q(), Body, CurrentUser, CancellationToken, Logger, ChatAI
return "Hello World";
```

Access modes: `Unrestricted`, `AllUsers`, `AdminOnly`

## Writing ChatAI Tools

Tool files define a class with `[Tool]` methods and return an instance:

```csharp
[tools: Curiosity.ChatAITools.UID("MyToolId")]
[tools: Curiosity.ChatAITools.DisplayName("My Tool")]
[tools: Curiosity.ChatAITools.Description("Detailed description of what this tool does")]
[tools: Curiosity.ChatAITools.AccessMode("AllUsers")]

public class MyTool
{
    [Tool("What this method does")]
    public async Task<string> DoSomething(
        ToolScope scope,
        [Parameter("Description of param", required: true)] string query)
    {
        scope.SetToolCallDisplayName($"Processing '{query}'");
        // Use scope.Graph, scope.Q(), scope.CurrentUser, scope.CancellationToken
        var results = scope.Q().StartAt("MyType").Take(10).AsEnumerable().ToList();
        return results.ToJson();
    }
}

return new MyTool();
```

## Connecting Tools to the Front-End Chat

To use ChatAI tools from a front-end chat view, reference them by UID:

```csharp
Mosaik.API.ChatAI.PostMessage(
    chatUID, message,
    useTools: new UID128[] { (UID128)"MyToolId" },
    cancellationToken: ct);
```

The UID must match the `Curiosity.ChatAITools.UID` in the tool file.

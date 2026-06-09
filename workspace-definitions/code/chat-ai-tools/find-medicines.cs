[tools: Curiosity.ChatAITools.UID("FindMeDicines111111111")]
[tools: Curiosity.ChatAITools.DisplayName("Find medicines")]
[tools: Curiosity.ChatAITools.Description("Search medicines by name or therapeutic class and return their side effects and indications from the Medicine Explorer graph. Use it to ground answers about medicines in the workspace data.")]
[tools: Curiosity.ChatAITools.Icon("fi-rr-medicine")]
[tools: Curiosity.ChatAITools.AccessMode("AllUsers")]

// A tool the in-product LLM can call during a chat. It reads the graph through the
// ToolScope and returns budgeted JSON the model can reason over (UIDs included so
// the model can follow up). See the curiosity-chat-ai-tools skill (.claude/skills/).
// Enable it for a chat by passing its UID, e.g. from the front-end:
//   Mosaik.API.ChatAI.PostMessage(chatUID, message, useTools: new UID128[] { (UID128)"FindMeDicines111111111" }, cancellationToken: ct);

public class FindMedicinesTool
{
    const int MAX_LINKED = 25;

    [Tool("Search medicines by a free-text query against name and therapeutic class. Returns up to 'limit' medicines, each with its therapeutic/chemical class plus its linked side effects and indications.")]
    public static async Task<string> Find(ToolScope scope,
        [Parameter("Free-text query — a medicine name fragment or a therapeutic class.", required: true)] string query,
        [Parameter("Maximum number of medicines to return (default 5).", required: false)] int limit = 5)
    {
        if (string.IsNullOrWhiteSpace(query)) return "{\"error\":\"query is required\"}";
        if (limit <= 0) limit = 5;

        scope.SetToolCallDisplayName($"Searching medicines for \"{query}\"");
        var q = query.ToLowerInvariant();

        var medicines = scope.Q().StartAt(N.Medicine.Type)
            .Where(n => (n.GetString(N.Medicine.Name) ?? "").ToLowerInvariant().Contains(q)
                     || (n.GetString(N.Medicine.TherapeuticClass) ?? "").ToLowerInvariant().Contains(q))
            .Take(limit)
            .AsEnumerable()
            .ToList();

        var result = medicines.Select(m => new
        {
            uid              = m.UID.ToString(),
            id               = m.GetString(N.Medicine.Id),
            name             = m.GetString(N.Medicine.Name),
            therapeuticClass = m.GetString(N.Medicine.TherapeuticClass),
            chemicalClass    = m.GetString(N.Medicine.ChemicalClass),
            sideEffects      = scope.Q().StartAt(m.UID).Out(N.SideEffect.Type, E.HasSideEffect)
                                    .Take(MAX_LINKED).AsEnumerable().Select(s => s.GetString(N.SideEffect.Name)).ToList(),
            indications      = scope.Q().StartAt(m.UID).Out(N.Indication.Type, E.HasIndication)
                                    .Take(MAX_LINKED).AsEnumerable().Select(i => i.GetString(N.Indication.Name)).ToList(),
        }).ToList();

        return result.ToJson();
    }
}

return new FindMedicinesTool();

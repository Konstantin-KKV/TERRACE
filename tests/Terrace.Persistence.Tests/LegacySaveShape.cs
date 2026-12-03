using System.Text.Json.Nodes;

namespace Terrace.Persistence.Tests;

/// <summary>
/// Rewrites a current save of the pilot campaign into the shape written by older builds: before format 4 the pilot campaign had
/// only Red Stars and White Borough and the two fixtures 01 (10 July) and 02 (24 July), and no league season. Fields introduced
/// after the target version are removed. A version 4 target keeps the league pilot and only drops the format 5 lists. Identifier consumption of the pilot campaign is unchanged by the season (adding it draws
/// no IDs), so a July 1 save rewritten this way matches what the older build wrote.
/// </summary>
internal static class LegacySaveShape
{
    private static readonly HashSet<string> LegacyFixtureIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "40000000-0000-0000-0000-000000000001",
        "40000000-0000-0000-0000-000000000002"
    };

    private static readonly HashSet<string> LegacyClubIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "10000000-0000-0000-0000-000000000001",
        "10000000-0000-0000-0000-000000000002"
    };

    public static void Downgrade(JsonObject snapshot, int version)
    {
        if (version is < 1 or > 5) throw new ArgumentOutOfRangeException(nameof(version));
        snapshot["FormatVersion"] = version;
        // Format 6 fields: iceberg lists, history visibility, event counterparts, gated choices, effect durations, and the
        // advance-request definition that no older build registered.
        snapshot.Remove("RelationshipFacts");
        snapshot.Remove("HiddenMotives");
        snapshot.Remove("InformationLeads");
        snapshot.Remove("KnowledgeClaims");
        foreach (var history in snapshot["History"]!.AsArray())
            history!.AsObject().Remove("RestrictedTo");
        foreach (var triggered in snapshot["TriggeredEvents"]?.AsArray() ?? new JsonArray())
            triggered!.AsObject().Remove("CounterpartOrganizationId");
        if (snapshot["EventDefinitions"] is JsonArray definitions)
        {
            RemoveWhere(definitions, item => item["Id"]!.GetValue<string>() == "advance-request");
            foreach (var choice in definitions.SelectMany(definition => definition!["Choices"]!.AsArray()))
            {
                choice!.AsObject().Remove("RequiresCorroboratedTopic");
                foreach (var effect in choice["Effects"]!.AsArray())
                    effect!.AsObject().Remove("Days");
            }
        }
        if (version == 5) return;
        // Format 5 fields. A version 4 save is otherwise the current pilot shape (four clubs, twelve fixtures, one season).
        snapshot.Remove("Choreographies");
        snapshot.Remove("ChoreographyProposals");
        snapshot.Remove("OrganizationRelationships");
        if (version == 4) return;
        snapshot.Remove("Seasons");
        RemoveWhere(snapshot["Fixtures"]!.AsArray(), item => !LegacyFixtureIds.Contains(item["Id"]!.GetValue<string>()));
        RemoveWhere(snapshot["Clubs"]!.AsArray(), item => !LegacyClubIds.Contains(item["Id"]!.GetValue<string>()));
        if (version < 3)
            snapshot.Remove("MatchdayPlans");
        if (version < 2)
        {
            snapshot.Remove("IdentifierSequence");
            snapshot.Remove("Memories");
            snapshot.Remove("EventDefinitions");
            snapshot.Remove("TriggeredEvents");
        }
    }

    private static void RemoveWhere(JsonArray array, Func<JsonNode, bool> predicate)
    {
        for (var index = array.Count - 1; index >= 0; index--)
            if (predicate(array[index]!))
                array.RemoveAt(index);
    }
}

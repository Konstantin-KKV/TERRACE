using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>One versioned decision after founding a tradition. Prices are frozen contract checks,
/// never an alternative payment system. The simulation verifies them against its local booking terms.</summary>
public sealed record TraditionProject(int Version, string Id, string Trigger, int DecisionDays, int DeliveryDays,
    string En, string Ru, IReadOnlyList<TraditionProject.Option> Choices)
{
    public sealed record Option(string Id, string En, string Ru, CommunityEventKind? Kind, decimal Cost, int People);

    public static readonly EventDefinitionId Key = new("tradition-project-v1");
    public const string Reserve = "keep-reserve";
    public const string Expiry = "The volunteer window closed without a booking";
    public static TraditionProject Current { get; } = Load();

    private static TraditionProject Load()
    {
        using var stream = typeof(TraditionProject).Assembly.GetManifestResourceStream("Terrace.Core.Content.tradition-project.json")
            ?? throw new InvalidDataException("Missing tradition project catalogue.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    public static TraditionProject Parse(string json)
    {
        static void CheckFields(JsonElement record)
        {
            if (record.ValueKind != JsonValueKind.Object
                || record.EnumerateObject().GroupBy(p => p.Name, StringComparer.Ordinal).Any(g => g.Count() > 1))
                throw new InvalidDataException("Invalid or repeated project fields.");
        }

        static bool Text(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 80;
        TraditionProject rule;
        try
        {
            using var doc = JsonDocument.Parse(json);
            CheckFields(doc.RootElement);
            if (doc.RootElement.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array)
                foreach (var choice in choices.EnumerateArray()) CheckFields(choice);
            rule = doc.Deserialize<TraditionProject>(new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
                Converters = { new JsonStringEnumConverter<CommunityEventKind>(allowIntegerValues: false) }
            }) ?? throw new InvalidDataException("Missing project definition.");
        }
        catch (JsonException ex) { throw new InvalidDataException("Invalid tradition project definition.", ex); }

        if (rule.Version != 1 || rule.Id != Key.Value || rule.Trigger != "CommunityTraditionEstablished"
            || rule.DecisionDays is < 1 or > 30 || rule.DeliveryDays is < 4 or > 30
            || !Text(rule.En) || !Text(rule.Ru) || rule.Choices is not { Count: 3 })
            throw new InvalidDataException("Invalid project version, cause, schedule or translation.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var kinds = new HashSet<CommunityEventKind?>();
        foreach (var choice in rule.Choices)
        {
            if (choice is null || !Text(choice.Id) || !choice.Id.All(c => char.IsAsciiLetterLower(c) || c == '-')
                || !ids.Add(choice.Id) || !kinds.Add(choice.Kind) || !Text(choice.En) || !Text(choice.Ru)
                || (choice.Kind is null
                    ? choice.Id != Reserve || choice.Cost != 0 || choice.People != 0
                    : choice.Id == Reserve || choice.Cost <= 0 || choice.People < 1 ||
                        choice.Kind is not (CommunityEventKind.Charity or CommunityEventKind.Tournament)))
                throw new InvalidDataException("Invalid project choice, eligibility, price or translation.");
        }
        return rule with { Choices = Array.AsReadOnly(rule.Choices.ToArray()) };
    }

    public EventDefinition Definition() => new(Key, En, EventTriggerKind.CommunityTradition,
        EventEligibilityKind.OrganizationMembers, Choices.Select(c => new EventChoice(c.Id,c.En,[])).ToArray());

    public bool Matches(EventDefinition definition) =>
        definition.Id == Key && definition.Title == En && definition.Trigger == EventTriggerKind.CommunityTradition
        && definition.Eligibility == EventEligibilityKind.OrganizationMembers && !definition.Repeatable
        && definition.Choices.Count == Choices.Count
        && definition.Choices.Zip(Choices).All(p => p.First.Id == p.Second.Id && p.First.Label == p.Second.En
            && p.First.RequiresCorroboratedTopic is null && p.First.Effects.Count == 0);
}

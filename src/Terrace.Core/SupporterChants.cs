namespace Terrace.Core;

public readonly record struct ChantPlanId(Guid Value);

/// <summary>Booking terms shared by command previews and the save reader. Historic fees are part of the receipt.</summary>
public readonly record struct ChantTerms(decimal Cost, int Days, int Voices)
{
    public const string Pulse = "north-bank-pulse";
    public const string Echo = "two-ends-echo";
    public const string Category = "Chant rehearsal";
    public static ChantTerms StandardPulse => new(20m, 1, 2);
    public static ChantTerms StandardEcho => new(45m, 3, 4);
    public static ChantTerms PairEcho => new(60m, 5, 2);

    public static bool Valid(string motif, decimal cost, int days, int voices, bool familiar)
    {
        if (motif == Echo && new ChantTerms(cost, days, voices) == PairEcho) return true;
        if (motif is not (Pulse or Echo)) return false;
        var standard = motif == Pulse ? StandardPulse : StandardEcho;
        return cost == standard.Cost && days == standard.Days && voices == standard.Voices - (familiar ? 1 : 0);
    }
}

public enum ChantPerformance { NotPerformed, Fragmented, Coordinated }

/// <summary>One paid preparation with the rules and familiarity that applied when it was confirmed.</summary>
public sealed record ChantPlan(
    ChantPlanId Id,
    OrganizationId OrganizationId,
    FixtureId FixtureId,
    MatchdayPlanId AttendancePlanId,
    string MotifId,
    string MotifName,
    DateOnly ConfirmedOn,
    decimal Cost,
    int RehearsalDays,
    int RequiredVoices,
    bool EstablishedTradition,
    Guid TransactionId,
    EventId ConfirmationHistoryId)
{
    public bool PairPractice => MotifId == ChantTerms.Echo && RehearsalDays == ChantTerms.PairEcho.Days;
    public ChantOutcome? Outcome { get; init; }
}

public sealed record ChantOutcome(
    DateOnly PerformedOn,
    ChantPerformance Performance,
    IReadOnlyList<CharacterId> Voices,
    int CrowdIntensity,
    EventId HistoryId,
    EventId? TraditionHistoryId);

// The two original nonverbal cues are tied to immutable motif IDs. Existing
// receipts already store those keys, the commissioning group and fixture.
// Never relabel a historical key when adding a new arrangement.
public sealed record ChantCredit(string Id,int Edition,string Author,string Language,string Source,string Parts,
    string Access,string Commercial,string Evidence,IReadOnlyList<string> Uses)
{
    public bool Permits(string use)=>Author=="TERRACE" && Source=="Procedural" && Language=="zxx" &&
        Access=="Internal" && Commercial=="PendingReview" && Edition==1 &&
        Evidence=="docs/production/PHASE_73_AUDIO_REPORT.md" &&
        (Id==ChantTerms.Pulse && Parts=="Unison" || Id==ChantTerms.Echo && Parts=="Answer") &&
        use is "Studio" or "Stand" or "Replay" && Uses!=null && Uses.Contains(use);
}

public static class ChantLibrary
{
    private sealed record Index(int Revision,string Mixer,List<ChantCredit> Cues);
    private static readonly IReadOnlyDictionary<string,ChantCredit> Credits=Read();
    public static ChantCredit? Find(string id)=>id!=null ? Credits.GetValueOrDefault(id) : null;
    public static bool Permits(string id,string use)=>Find(id)?.Permits(use)==true;

    private static Dictionary<string,ChantCredit> Read()
    {
        using var stream=typeof(ChantLibrary).Assembly.GetManifestResourceStream("Terrace.Core.Content.chant-library-v1.json");
        if(stream==null) return [];
        try
        {
            var index=System.Text.Json.JsonSerializer.Deserialize<Index>(stream);
            if(index is not {Revision:1,Cues.Count:2,Mixer.Length:64}) return [];
            var result=new Dictionary<string,ChantCredit>(StringComparer.Ordinal);
            foreach(var cue in index.Cues)
            {
                if(cue?.Id==null || cue.Uses==null ||
                    !result.TryAdd(cue.Id,cue with {Uses=Array.AsReadOnly(cue.Uses.ToArray())})) return [];
            }
            return result;
        }
        catch(System.Text.Json.JsonException) { return []; }
    }
}

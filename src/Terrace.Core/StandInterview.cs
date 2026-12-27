namespace Terrace.Core;

public enum ReadingFocus { Together, Expense, Access }

/// <summary>One attributed extract and a separate editorial interpretation.
/// The fee buys a private transcript, never the source or a public right.</summary>
public sealed record StandInterview(OrganizationId Group,EventId Fact,MemoryId Memory,CharacterId Speaker,
    CharacterId Editor,DateOnly Filed,ReadingFocus Focus,EventId? Retirement,EventId? Previous)
{
    public const string FiledKind="StandInterviewFiled", Fee="Private transcript";
    public const decimal Cost=6m;
    public const int Gap=7;
    private static readonly Guid Active=ArtBrief.Seal("stand/interview/active"),
        First=ArtBrief.Seal("stand/interview/first");
    private static Guid Topic(ReadingFocus reading)=>ArtBrief.Seal($"stand/interview/{reading}");
    public static bool Possible(ReadingFocus reading,MatchdayPlan plan) => reading switch
    {
        ReadingFocus.Together=>plan.Outcome?.Attendance>0,
        ReadingFocus.Expense=>plan.Cost>0,
        ReadingFocus.Access=>plan.Outcome?.LeftBehind.Count>0,
        _=>false
    };

    private Guid Key(string kind,PersonalMemory source) => ArtBrief.Seal(FormattableString.Invariant(
        $"{kind}|{Group.Value:N}|{Fact.Value:N}|{Memory.Value:N}|{Speaker.Value:N}|{Editor.Value:N}|{Filed.DayNumber}|{Focus}|{Retirement?.Value:N}|{Previous?.Value:N}|{source.Summary}"));

    public FinancialTransaction Charge(PersonalMemory source)=>new(Key(Fee,source),Filed,-Cost,
        Group.Value.ToString(),Fee,Fee);

    public HistoricalEvent Paper(PersonalMemory source)
    {
        var line=Focus switch
        {
            ReadingFocus.Together=>"What mattered most was showing up together.",
            ReadingFocus.Access=>"The important story is who could not come.",
            _=>"The real question is whether it was worth the money."
        };
        return new(new(Key(FiledKind,source)),Filed,FiledKind,
            $"Personal recollection, unverified · “{source.Summary}” Group editor's interpretation · {line}",
            [Group.Value,Fact.Value,Memory.Value,Speaker.Value,Editor.Value,Topic(Focus),Charge(source).Id,
                Retirement?.Value??Active,Previous?.Value??First])
            {RestrictedTo=[Group],Provenance=DataProvenance.Simulated};
    }

    public static StandInterview? Decode(HistoricalEvent paper)
    {
        if(paper.Type!=FiledKind || paper.RelatedEntityIds.Count!=9) return null;
        var ids=paper.RelatedEntityIds.ToArray();
        foreach(var focus in Enum.GetValues<ReadingFocus>())
            if(Topic(focus)==ids[5])
                return new(new(ids[0]),new(ids[1]),new(ids[2]),new(ids[3]),new(ids[4]),paper.Date,focus,
                    ids[7]==Active?null:new EventId(ids[7]),ids[8]==First?null:new EventId(ids[8]));
        return null;
    }
}

namespace Terrace.Core;

public enum PressLens { Panorama, Detail }

/// <summary>Reprint from a settled performance, original design revision and
/// a fixed in-game lens. Only these credited facts may leave the album.</summary>
public sealed record MatchPrint(PublicBrief Moment,PressLens Lens,string Byline,string Ground)
{
    public bool Shows(WitnessFocus focus) => focus switch
    {
        WitnessFocus.Turnout => Lens==PressLens.Panorama,
        WitnessFocus.Pattern => Lens==PressLens.Detail,
        _ => false
    };
}

public sealed record Negative(EventId Id,FixtureId Fixture,CharacterId Owner,EventId Result,EventId Stamp,
    DateOnly Developed,MatchPrint Print)
{
    public const string Evidence="PrivateStandPhotograph";
    public HistoricalEvent Receipt()=>new(Id,Developed,Evidence,
        FormattableString.Invariant($"{Print.Byline} · {Print.Moment.Day:yyyy-MM-dd} · {Print.Ground} · {Print.Lens} · {Print.Moment.Facts}"),
        [Owner.Value,Fixture.Value,Result.Value,Stamp.Value,Print.Moment.Source.Value])
        {RestrictedTo=[],Provenance=DataProvenance.Simulated};
}

using System.Text.Json;

namespace Terrace.Core;

/// <summary>A temporary display licence for the photographed group's own
/// archive. The original film and the photographer's travel documents stay private.</summary>
public sealed record ArchivePrint(EventId Opening,OrganizationId Host,DateOnly Granted,DateOnly Through,
    MatchPrint Image,EventId? Returned=null)
{
    public const string Lent="GroupPhotoOnLoan",Recalled="GroupPhotoReturned";
    public const int Days=30;
    public bool Active(DateOnly day)=>Returned==null && day>=Granted && day<=Through;

    public static ArchivePrint Grant(Negative original,DateOnly day)
    {
        var seal=ArtBrief.Seal($"group-photo/{original.Id.Value:N}/{day.DayNumber}/"+JsonSerializer.Serialize(original.Print));
        return new(new(seal),original.Print.Moment.Group,day,day.AddDays(Days-1),original.Print);
    }

    public HistoricalEvent OpeningPaper(FixtureId match)=>new(Opening,Granted,Lent,
        FormattableString.Invariant($"Print by {Image.Byline} · {Image.Ground} · {Image.Moment.Day:yyyy-MM-dd}. Group display through {Through:yyyy-MM-dd}."),
        [Host.Value,match.Value,Image.Moment.Source.Value]){RestrictedTo=[Host],Provenance=DataProvenance.Simulated};

    public HistoricalEvent ReturnPaper(DateOnly day)=>new(new(ArtBrief.Seal($"group-return/{Opening.Value:N}/{day.DayNumber}")),
        day,Recalled,"The photographer ended the group display early.",[Host.Value,Opening.Value])
        {RestrictedTo=[Host],Provenance=DataProvenance.Simulated};

    public static ArchivePrint? Find(WorldState world,Negative original)
    {
        var source=original.Print.Moment.Source.Value;
        var paper=world.History.FirstOrDefault(e=>e.Type==Lent && e.RelatedEntityIds.Last()==source);
        if(paper==null) return null;
        var loan=Grant(original,paper.Date);
        if(loan.Opening!=paper.Id) return null;
        var end=world.History.FirstOrDefault(e=>e.Type==Recalled && e.RelatedEntityIds.Last()==paper.Id.Value);
        return loan with { Returned=end?.Id };
    }
}

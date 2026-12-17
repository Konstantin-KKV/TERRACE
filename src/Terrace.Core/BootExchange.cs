using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public sealed record BootLoan(CommunityEvent Collection, CommunityEvent Cup, CharacterId[] Debutants);

public sealed partial record OralLeaf
{
    public const string SizeFee="Anonymous kit size sheets";
    public const int PairLimit=2;
    public const int CollectionDays=14;

    // The print table issues anonymous size slips. Only a completed drive with both
    // sorters can release the donated pairs. Family names are never collected.
    public bool CanSort(WorldState w,OrganizationId group,DateOnly date,IReadOnlyList<CharacterId> participants) =>
        Edition==OralEdition.BootSizes && Group==group && Partner is { } other &&
        date.DayNumber-Day.DayNumber is >0 and <=CollectionDays && participants.Contains(Host) &&
        participants.Contains(other) && BootCollection(w)==null;

    public CommunityEvent? BootCollection(WorldState w)
    {
        if(Edition!=OralEdition.BootSizes || Partner is not { } other) return null;
        return w.CommunityEvents.Where(e=>e.OrganizationId==Group && e.Kind==CommunityEventKind.Charity &&
            e.EventDate.DayNumber-Day.DayNumber is >0 and <=CollectionDays &&
            e.Outcome is {Result:CommunityEventResult.Completed} o &&
            o.Participants.Contains(Host) && o.Participants.Contains(other)).MinBy(e=>e.EventDate);
    }

    private CharacterId[] FirstPlayers(WorldState w,CommunityEvent collection,DateOnly date,
        IReadOnlyList<CharacterId> players)
    {
        if(date<=collection.EventDate || !Eligible(date,Group) || Partner is not { } other ||
            !players.Contains(Host) && !players.Contains(other)) return [];
        var previous=w.CommunityEvents.Where(e=>e.Kind==CommunityEventKind.Tournament &&
            e.OrganizationId==Group && e.EventDate<date && e.Outcome is {Result:CommunityEventResult.Completed})
            .SelectMany(e=>e.Outcome!.Participants).ToHashSet();
        // One of the sorters must bring the box. Neither can claim a pair.
        return players.Where(p=>p!=Host && p!=other && !previous.Contains(p)).Distinct()
            .OrderBy(p=>p.Value).Take(PairLimit).ToArray();
    }

    public BootLoan? Loan(WorldState w)
    {
        if(BootCollection(w) is not { } collection) return null;
        foreach(var cup in w.CommunityEvents.Where(e=>e.OrganizationId==Group &&
            e.Kind==CommunityEventKind.Tournament && e.EventDate>collection.EventDate && Eligible(e.EventDate,Group) &&
            e.Outcome is {Result:CommunityEventResult.Completed}).OrderBy(e=>e.EventDate))
        {
            var people=FirstPlayers(w,collection,cup.EventDate,cup.Outcome!.Participants);
            if(people.Length>0) return new(collection,cup,people);
        }
        return null;
    }

    private int LoanForecast(WorldState w,DateOnly day,IReadOnlyList<CharacterId> roster)
    {
        if(BootCollection(w) is not { } collected || Loan(w)!=null) return 0;
        return FirstPlayers(w,collected,day,roster).Length;
    }

    private IEnumerable<HistoricalEvent> KitReceipts(WorldState w)
    {
        if(BootCollection(w) is not { } drive) yield break;
        HistoricalEvent EvidenceFor(CommunityEvent item,CharacterId[] players)
        {
            var result=item.Outcome!;
            Guid[] ids=[Entry().Id.Value,item.Id.Value,result.HistoryId.Value,drive.Id.Value,Host.Value,
                Partner!.Value.Value,..players.Select(p=>p.Value)];
            var bytes=JsonSerializer.SerializeToUtf8Bytes(new{ids,item.EventDate,result.Participants,result.Impact,result.TournamentPlace});
            var proof=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
            return new(proof,item.EventDate,UseEvidence,Edition.ToString(),ids)
                {RestrictedTo=[],Provenance=DataProvenance.Simulated};
        }
        yield return EvidenceFor(drive,[]);
        if(Loan(w) is { } loan) yield return EvidenceFor(loan.Cup,loan.Debutants);
    }
}

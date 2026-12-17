using System.Security.Cryptography;

namespace Terrace.Core;

public enum StandContact { OldFriends, Derby }

/// <summary>Two volunteer desks arrange local readings. Each stand may use its
/// own signed sheet once, at its first subsequent local collection. Nobody
/// outside those meetings is counted as a donor or a political signatory.</summary>
public sealed record GateCollection(OrganizationId Owner, OrganizationId Partner, CharacterId Editor,
    EventId Issue, DateOnly ReadOn, PressCredit Credit, int Returning, bool EditorPresent)
{
    public const string Record="GateCollectionReported";
    public const int Window=28;
    public int Needed => Credit==PressCredit.Shared ? 3 : 1;
    public int Parcels => !EditorPresent || Returning<Needed ? 0 : Credit==PressCredit.Shared ? 4 : 2;

    public static StandContact? Contact(WorldState world,OrganizationId one,OrganizationId other)
    {
        if(world.CircuitOrigin?.Key!=LeagueCalendar.Filigrana) return null;
        bool Pair(int i,int j)=>one==EditorialRegister.Group(i) && other==EditorialRegister.Group(j)
            || one==EditorialRegister.Group(j) && other==EditorialRegister.Group(i);
        return Pair(1301,1302) ? StandContact.OldFriends : Pair(1321,1322) ? StandContact.Derby : null;
    }

    // A previous personal friendship can open a desk, never a vote. Rival
    // editors first exchange two separately signed issues and keep in touch.
    public static bool Joint(StandContact? contact,PressLink link) =>
        contact!=StandContact.Derby || link.Friends && link.Rhythm==PressRhythm.InTouch;

    public static GateCollection? For(WorldState world, OrganizationId owner, CommunityEventKind kind,
        CommunityEventScale scale, DateOnly booked, DateOnly on, IReadOnlyList<CharacterId> attending)
    {
        if(kind!=CommunityEventKind.Charity || scale!=CommunityEventScale.Local ||
            world.CircuitOrigin?.Key!=LeagueCalendar.Filigrana) return null;
        var letter=world.TwinEditions.LastOrDefault(t=>
            (t.Home.Group==owner || t.Guest.Group==owner) &&
            t.Result==ReadingResult.Exchanged && t.On<=booked && on.DayNumber-t.On.DayNumber is >0 and <=Window &&
            Contact(world,t.Home.Group,t.Guest.Group)!=null);
        if(letter?.Receipt is not { } signed || world.CommunityEvents.Any(e=>
            e.OrganizationId==owner && e.Kind==kind && e.Scale==scale && e.ScheduledOn>=letter.On &&
            e.EventDate<on && e.EventDate>letter.On && e.Outcome!=null)) return null;
        var (local,other)=letter.Home.Group==owner ? (letter.Home,letter.Guest) : (letter.Guest,letter.Home);
        var reading=world.CommunityEvents.Single(e=>e.Id==local.Meeting).Outcome!;
        return new(owner,other.Group,local.Editor,signed,letter.On,letter.Credit,
            reading.Participants.Intersect(attending).Count(),attending.Contains(local.Editor));
    }

    public static GateCollection? At(WorldState world,CommunityEvent drive) =>
        drive.Outcome is {Result:CommunityEventResult.Completed} result
            ? For(world,drive.OrganizationId,drive.Kind,drive.Scale,drive.ScheduledOn,drive.EventDate,result.Participants)
            : null;

    public HistoricalEvent Paper(CommunityEvent drive)
    {
        var result=drive.Outcome!;
        var hash=SHA256.HashData([..Issue.Value.ToByteArray(),..drive.Id.Value.ToByteArray()]);
        var text=FormattableString.Invariant($"Gate collection · {Credit} · returning {Returning} · editor {EditorPresent} · extra parcels {Parcels} · total {result.Impact}");
        return new HistoricalEvent(new(new Guid(hash.AsSpan(0,16))),drive.EventDate,Record,text,
            [drive.Id.Value,Owner.Value,Partner.Value,Editor.Value,Issue.Value,drive.TransactionId,result.HistoryId.Value])
            {RestrictedTo=[Owner,Partner]};
    }
}

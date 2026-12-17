using Terrace.Core;

namespace Terrace.Simulation;

public sealed record RoomOffer(OrganizationId Group, EventId Mandate, DateOnly Date, decimal Cash)
{
    public DateOnly ReviewOn() => new(ReadingRoom.Season(Date)+1,7,1);
}
public sealed record ReadingNight(OrganizationId Group, EventId Project, DateOnly On, DateOnly EventDate,
    int Cost, int Expected, bool InRoom);

public sealed partial class CampaignSimulator
{
    public RoomOffer? RoomProject(OrganizationId owner)
    {
        if (_world.NorthRoom != null || _world.ClubTrust is not { Ruling: { Decision: TrustDecision.Seated } decision } t ||
            t.Founder != owner || !IsPlayerControlled(owner) || !GroundTransfer.Pilot(_world) ||
            t.Club != GroundTransfer.Club || _world.CurrentDate.Year >= 9999) return null;
        return new(owner,decision.Record,_world.CurrentDate,GetOrganization(owner).Cash);
    }

    public ReadingRoom ApplyForRoom(RoomOffer offer)
    {
        const int bill = ReadingRoom.Study + ReadingRoom.Works;
        if (RoomProject(offer.Group) != offer || offer.Cash < bill ||
            offer.ReviewOn().DayNumber - offer.Date.DayNumber < 30)
            throw new InvalidOperationException("Recheck the mandate, budget and application period.");
        var founder = GetOrganization(offer.Group);
        var room = new ReadingRoom(offer.Group,offer.Mandate,offer.Date,_world.NextDeterministicGuid(),
            _world.NextDeterministicGuid(),default);
        var payer = offer.Group.Value.ToString();
        _world.Organizations[offer.Group] = founder with { Cash = founder.Cash - bill };
        _world.Transactions.Add(new(room.Survey,offer.Date,-ReadingRoom.Study,payer,ReadingRoom.Office,ReadingRoom.SurveyCharge));
        _world.Transactions.Add(new(room.Deposit,offer.Date,-ReadingRoom.Works,payer,room.Account(),ReadingRoom.Pledge));
        var entry = RecordInternal(founder,ReadingRoom.FiledType,room.OpeningText(),null,room.OpeningLinks());
        return _world.NorthRoom = room with { Application=entry.Id };
    }

    private void DecideRoom(DateOnly on)
    {
        if (_world.NorthRoom is not { Outcome: null } room || room.ReviewOn() != on) return;
        var (decision,session,dues) = room.Evidence(_world,_world.ClubTrust!);
        var payment = _world.NextDeterministicGuid();
        var group = GetOrganization(room.Group);
        if (decision == RoomDecision.Open)
            _world.Transactions.Add(new(payment,on,-ReadingRoom.Works,room.Account(),ReadingRoom.Office,ReadingRoom.Contract));
        else
        {
            _world.Organizations[group.Id] = group with { Cash = group.Cash + ReadingRoom.Works };
            _world.Transactions.Add(new(payment,on,ReadingRoom.Works,room.Account(),group.Id.Value.ToString(),ReadingRoom.Refund));
        }
        var result = new RoomHandover(decision,session,dues,payment,default);
        var record = AddHistory(on,ReadingRoom.AwardType,room.ClosingText(result),room.ClosingLinks(result));
        _world.NorthRoom = room with { Outcome=result with { Entry=record.Id } };
    }

    public ReadingNight? NextReading(OrganizationId id)
    {
        if (_world.NorthRoom is not { } room || id != room.Group || !IsPlayerControlled(id) ||
            room.Outcome != null && room.Outcome.Decision != RoomDecision.Open) return null;
        var hired = room.Outcome != null;
        if (!hired && room.Evidence(_world,_world.ClubTrust!).Session != null) return null;
        var today = _world.CurrentDate;
        var subject = CommunityEventKind.Culture;
        var lead = CommunityEventCatalog.Find(subject).LeadDays;
        var founder = GetOrganization(id);
        for (int i = lead; i <= CommunityEventCatalog.MaximumPlanningDays && i <= DateOnly.MaxValue.DayNumber-today.DayNumber; ++i)
        {
            var date = today.AddDays(i);
            if (!hired && date >= room.ReviewOn()) break;
            if (CommunityScheduleReason(founder,subject,date,lead) != null) continue;
            if (hired)
            {
                if (room.Used(_world,date) >= ReadingRoom.NightsPerSeason) continue;
                return new(id,room.Application,today,date,ReadingRoom.Rent,ReadingRoster(founder).Count,true);
            }
            var preview = PreviewCommunityEvent(id,subject,CommunityEventScale.Local,date);
            return new(id,room.Application,today,date,(int)preview.Cost,preview.ExpectedParticipants,false);
        }
        return null;
    }

    private IReadOnlyList<CharacterId> ReadingRoster(Organization group) => MatchdayRoster(group).Take(ReadingRoom.Places).ToArray();

    public CommunityEvent BookReading(ReadingNight offer)
    {
        var founder = GetOrganization(offer.Group);
        if (offer != NextReading(offer.Group) || founder.Cash < offer.Cost)
            throw new InvalidOperationException("Recheck the venue, date and available funds.");
        if (!offer.InRoom)
            return ScheduleCommunityEvent(offer.Group,CommunityEventKind.Culture,CommunityEventScale.Local,offer.EventDate,null);

        var room = _world.NorthRoom!;
        var template = CommunityEventCatalog.Find(CommunityEventKind.Culture);
        var funding = new CommunityFundingOption(null,"Ordinary cash",null);
        var roster = ReadingRoster(founder);
        var impact = ImpactOf(template,CommunityEventScale.Local,roster,template.Participants,
            StoryLink(offer.Group,template.Kind,offer.EventDate,roster,template.Participants)).Impact;
        var preview = new CommunityEventPreview(template,offer.EventDate,ReadingRoom.Site,offer.Cost,
            template.Participants,offer.Expected,impact,[funding]);
        var scheduled = WriteCommunityEvent(founder,CommunityEventScale.Local,preview,funding,null,
            [room.Outcome!.Entry.Value]);
        room.Nights.Add(scheduled.Id);
        return scheduled;
    }
}

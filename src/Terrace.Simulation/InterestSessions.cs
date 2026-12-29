using Terrace.Core;

namespace Terrace.Simulation;

public enum DirectionReason { Move, Break, RecentWork, Completion }
public sealed record DirectionSuggestion(CareerAim Aim,DirectionReason Reason,DateOnly On,EventId Source);
public sealed record InterestInvitation(InterestSession Session,int HoursLeft);

public sealed partial class CampaignSimulator
{
    // Propose, never overwrite. Losing a current option cannot erase a goal
    // or an earlier conversation. A fresh decision supersedes old suggestions.
    public DirectionSuggestion? NextDirection()
    {
        var career=ActiveCareer();
        var last=career.Aims?.LastOrDefault();
        var today=_world.CurrentDate;
        var choices=new List<DirectionSuggestion>();
        void Offer(CareerAim aim,DirectionReason reason,DateOnly on,EventId source)
        {
            if (last!=null && (aim==last.Aim || on<last.On || on==last.On &&
                (reason!=DirectionReason.Completion || career.InterestSessions?.LastOrDefault()?.Plan!=last.Record))) return;
            if (today.DayNumber-on.DayNumber is >=0 and <=90)
                choices.Add(new(aim,reason,on,source));
        }
        if (career.CurrentRetirement() is { } stop)
            Offer(CareerAim.Mentor,DirectionReason.Break,stop.On,stop.RecordId);
        if (career.Moves?.LastOrDefault() is { } move)
            Offer(CareerAim.Grounds,DirectionReason.Move,move.On,move.Record);
        if (career.InterestSessions?.LastOrDefault() is { } done)
        {
            // A new contact is not a teaching qualification. An unaffiliated
            // supporter can act on the invitation without taking a seat.
            var follow=done.Field switch
            {
                CareerAim.Photography=>CareerAim.Press,
                CareerAim.Artwork or CareerAim.Collecting=>CareerAim.Archive,
                CareerAim.LocalSport=>CareerAim.Community,
                _=>career.IsRetired ? CareerAim.Mentor : CareerAim.Grounds
            };
            Offer(follow,DirectionReason.Completion,done.Day,done.Meeting);
        }
        var used=(career.InterestSessions??[]).SelectMany(s=>new[]{s.Work.First.Source,s.Work.Latest.Source}).ToHashSet();
        foreach (var group in career.InterestExamples().Where(s=>!used.Contains(s.Source)).GroupBy(s=>s.Aim))
        {
            var recent=group.MaxBy(s=>s.Day)!;
            Offer(group.Key,DirectionReason.RecentWork,recent.Day,recent.Source);
        }
        return choices.OrderByDescending(c=>c.On).ThenBy(c=>c.Reason).ThenBy(c=>c.Aim).FirstOrDefault();
    }

    public InterestPair? InterestWork(CareerAim aim)
    {
        var career=ActiveCareer();
        return PersonalCareer.PairFor(aim,_world.CurrentDate,career.InterestExamples(),career.InterestSessions??[]);
    }

    // Suggest a private notebook entry from a real attended, paid fixture.
    // An auction, a transfer or a previous entry is never a fresh stub.
    // A personal purchase can still end in a group admission. The visit
    // qualifies for a private album entry, never for a transferable stub.
    public PersonalTrip? GroupAlbumLead()
    {
        var career=ActiveCareer();
        if (career.Aims?.LastOrDefault() is not {Aim: CareerAim.Collecting} plan ||
            career.InterestSessions?.Any(s=>s.Plan==plan.Record)==true) return null;
        return career.Trips.Where(t=>t.Result==PersonalTripResult.AttendedWithGroup && t.Cost>0 &&
                career.Keepsakes?.Any(k=>k.Kind==PassportKeepsakeKind.TicketCollection && k.FixtureId==t.FixtureId)!=true)
            .LastOrDefault();
    }

    public TicketStub? CollectionLead()
    {
        var career=ActiveCareer();
        if (career.Aims?.LastOrDefault() is not {Aim: CareerAim.Collecting} plan ||
            career.InterestSessions?.Any(s=>s.Plan==plan.Record)==true) return null;
        var recorded=(career.Keepsakes??[]).Where(k=>k.Kind==PassportKeepsakeKind.TicketCollection)
            .Select(k=>k.FixtureId).ToHashSet();
        var seen=career.InterestExamples().Where(w=>w.Aim==CareerAim.Collecting)
            .Select(w=>w.Subject).ToHashSet();
        return PersonalTickets().Where(t=>t.Owner==career.CharacterId && t.Latest is not {Result:null}
                && !recorded.Contains(t.Stub.Fixture))
            .OrderBy(t=>seen.Contains(t.Stub.Fixture.Value)).ThenByDescending(t=>t.Stub.Acquired)
            .ThenBy(t=>t.Stub.Id).Select(t=>t.Stub).FirstOrDefault();
    }

    public IReadOnlyList<InterestInvitation> InterestInvitations()
    {
        var career=ActiveCareer();
        var day=_world.CurrentDate;
        var me=GetCharacter(career.CharacterId);
        if (career.Aims?.LastOrDefault() is not { } aim || !InterestSession.Related(aim.Aim) ||
            me.Age(day)<18 || ItineraryAt(career,day)!=null ||
            career.InterestSessions?.Any(s=>s.Day==day || s.Plan==aim.Record ||
                s.Field==aim.Aim && day.DayNumber-s.Day.DayNumber<InterestSession.DaysBetween)==true ||
            InterestWork(aim.Aim) is not { } pair) return [];
        var hours=PersonalFreeHours(day);
        if (hours<InterestSession.Hours) return [];
        var busy=_world.PassportStamps.Where(s=>s.Date==day).Select(s=>s.CharacterId)
            .Concat(career.Commitments.Where(c=>c.On==day && c.Counterpart!=null).Select(c=>c.Counterpart!.Value)).ToHashSet();
        if (busy.Contains(me.Id)) return [];
        var options=new List<InterestInvitation>();
        var here=LocalityOf(me);
        foreach (var group in CareerOrganizations())
        {
            if (_world.IsDissolved(group.Id) || LocalityOf(group)!=here ||
                _world.CommunityEvents.Any(e=>e.OrganizationId==group.Id && e.EventDate==day)) continue;
            foreach (var id in VotingMembers(group))
            {
                if (id==me.Id || busy.Contains(id) || _world.SectionDuty(id,day)) continue;
                var other=GetCharacter(id);
                if (other.Age(day)<18 || other.SteppedBackOn<=day || LocalityOf(other)!=here ||
                    !InterestSession.Interested(other,aim.Aim) ||
                    TieOf(id,me.Id) is {Trust:<0} || TieOf(me.Id,id) is {Trust:<0} ||
                    CareerChoiceBlockedReason(career,CareerCommitmentKind.MeetSupporter,group,id,null)!=null) continue;
                var request=new InterestSession(day,aim.Aim,aim.Record,pair,group.Id,id,default);
                var proof=request.Entry(career);
                options.Add(new(request with {Meeting=proof.Id},hours-InterestSession.Hours));
            }
        }
        return options.OrderBy(x=>x.Session.Contact.Value).ThenBy(x=>x.Session.Circle.Value)
            .DistinctBy(x=>x.Session.Contact).ToArray();
    }

    public InterestSession MeetThroughInterest(InterestInvitation expected)
    {
        var career=ActiveCareer();
        if (!InterestInvitations().Contains(expected))
            throw new InvalidOperationException("Recheck the work, contact, time and active direction.");
        var session=expected.Session;
        var note=session.Entry(career);
        if (_world.History.Any(e=>e.Id==note.Id)) throw new InvalidOperationException("Already recorded.");
        // The meeting is the only commitment. No award, skill, salary or office
        // follows from the sport, photograph or paper itself.
        _world.History.Add(note);
        career.Commitments.Add(new(CareerCommitmentKind.MeetSupporter,session.Day,InterestSession.Hours,
            note.Id,session.Circle,session.Contact,null));
        (career.InterestSessions??=[]).Add(session);
        MeetCareerSupporter(career.CharacterId,session.Contact);
        return session;
    }
}

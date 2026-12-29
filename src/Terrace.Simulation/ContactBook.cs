using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Directed, auditable observations from the active holder's private archive.
/// A co-signature is evidence of giving credit. A disagreement is never inferred
/// from a low trust value, a missed promise, a private vote or an absent response.</summary>
public sealed record ContactBook(CharacterId Owner,CharacterId Peer,int? Friendship,int? Trust,
    IReadOnlyList<ContactFact> Sources)
{
    public bool Assessed=>Friendship.HasValue && Trust.HasValue;
    public int Familiarity=>Sources.Where(f=>f.Met).Select(f=>f.On).Distinct().Count();
    public int Cooperation=>Sources.Count(f=>f.Worked);
    public int RespectGiven=>Sources.Count(f=>f.CreditedPeer);
    public int RespectReceived=>Sources.Count(f=>f.CreditedOwner);
    public int Disagreements=>Sources.Count(f=>f.Differed);
}

public enum ContactSource { Ordinary, Editor, WorkshopThanks, PrivateCall, Meeting, SharedSignature, Endorsement, Lesson, FirstShift, ReturnShift, CityWork }

public sealed record ContactFact(EventId Source,DateOnly On,bool Met=false,bool Worked=false,
    bool CreditedPeer=false,bool CreditedOwner=false,bool Differed=false,ContactSource Reason=ContactSource.Ordinary);

public sealed partial class CampaignSimulator
{
    private HashSet<EventId> SharedCityWork(PersonalCareer career, CharacterId peer)
    {
        if (career.CityVisits is not { Count: > 0 } visits) return [];
        var meetings = visits.Where(v => v.Host == peer).ToDictionary(v => v.Receipt.Value);
        if (meetings.Count == 0) return [];

        // The meeting stays the single timeline entry. A verified follow-up
        // changes what happened that day without adding a second contact.
        var tasks = career.Activities.Select(a => (a.On, a.RecordId.Value))
            .Concat(career.Commitments.Where(c => c.Kind == CareerCommitmentKind.HelpGroup)
                .Select(c => (c.On, c.RecordId.Value))).ToHashSet();
        var worked = new HashSet<EventId>();
        foreach (var reply in _world.History)
        {
            if (reply.Type != CityVisit.FollowUp || reply.RestrictedTo is not { Count: 0 } ||
                reply.RelatedEntityIds.Count != 4 ||
                reply.RelatedEntityIds.First() != career.CharacterId.Value || reply.RelatedEntityIds.ElementAt(1) != peer.Value ||
                !meetings.TryGetValue(reply.RelatedEntityIds.ElementAt(2), out var visit) || visit.On != reply.Date) continue;
            if (tasks.Contains((visit.On, reply.RelatedEntityIds.Last()))) worked.Add(visit.Meeting);
        }
        return worked;
    }

    public ContactBook? ReadContactBook(CharacterId holder,CharacterId peer)
    {
        if(_world.Career is not {IsPersonalMode:true} career || holder!=career.CharacterId ||
           peer==holder || !_world.Characters.ContainsKey(peer)) return null;
        var visible=PersonalHistory(holder);
        var cityWork = SharedCityWork(career, peer);
        var interactions=career.Commitments.Where(c=>c.Counterpart==peer || c.Partner?.Pupil==peer ||
            c.OpeningPair?.Peer==peer).ToDictionary(c=>c.RecordId);
        var exchanges=(career.SectionFriends??[]).Where(x=>x.Contact==peer).ToDictionary(x=>x.Receipt);
        var editions=(career.Folios??[]).Where(f=>f.Reader==peer).ToDictionary(f=>f.Entry(career).Id);
        var notes=new List<ContactFact>();
        foreach(var e in visible)
        {
            if(editions.TryGetValue(e.Id,out var folio))
                notes.Add(new(e.Id,e.Date,Met:true,Worked:true,CreditedPeer:folio.Editor==peer,
                    CreditedOwner:folio.Editor==holder,Reason:ContactSource.Editor));
            else if(interactions.TryGetValue(e.Id,out var role))
            {
                // The public shift is the dated work. Its private receipt names the other
                // worker only for the holder, and never creates a second meeting or credit.
                if (role.Kind==CareerCommitmentKind.HelpGroup && (role.Partner!=null || role.OpeningPair!=null))
                {
                    notes.Add(new(e.Id,e.Date,Met:true,Worked:true,Reason:role.Partner!=null
                        ? ContactSource.ReturnShift : ContactSource.FirstShift));
                    continue;
                }
                bool worked = cityWork.Contains(e.Id) || role.Kind is CareerCommitmentKind.Mentor
                    or CareerCommitmentKind.Contribute or CareerCommitmentKind.MatchDebrief or CareerCommitmentKind.ShareHistory;
                notes.Add(new(e.Id,e.Date,Met:worked || role.Kind==CareerCommitmentKind.MeetSupporter,
                    Worked:worked,CreditedPeer:role.Kind==CareerCommitmentKind.VouchForTrainee,
                    Reason:role.Kind switch
                    {
                        CareerCommitmentKind.VouchForTrainee=>ContactSource.Endorsement,
                        CareerCommitmentKind.MeetSupporter=>worked ? ContactSource.CityWork : ContactSource.Meeting,
                        CareerCommitmentKind.Mentor or CareerCommitmentKind.Contribute=>ContactSource.Lesson,
                        _=>ContactSource.Ordinary
                    }));
            }
            else if(e.Type == IntervalMeeting.Settlement && e.Description == nameof(IntervalResult.Met) &&
                e.RelatedEntityIds.ElementAtOrDefault(1) == peer.Value)
                notes.Add(new(e.Id,e.Date,Met:true));
            else if(exchanges.TryGetValue(e.Id,out var exchange))
                notes.Add(new(e.Id,e.Date,Met:true,Worked:exchange.Introduction!=null));
            else if(e.Type==LeavingContact.Evidence && e.RelatedEntityIds.ElementAt(1)==peer.Value)
                notes.Add(new(e.Id,e.Date,Met:true,CreditedOwner:e.Description=="Workshop",
                    Reason:e.Description=="Workshop"?ContactSource.WorkshopThanks:ContactSource.PrivateCall));
            else if(e.Type is PromisedAccount.Evidence or ContactRepair.Evidence or WitnessPage.Evidence &&
                e.RelatedEntityIds.ElementAtOrDefault(1)==peer.Value)
            {
                bool signed=e.Type==WitnessPage.Evidence && e.Description=="Together";
                bool disagreement=e.Type==WitnessPage.Evidence && e.Description=="DifferentFocus";
                bool delivered=e.Type==PromisedAccount.Evidence && e.Description is nameof(AccountStep.Kept) or nameof(AccountStep.Late);
                notes.Add(new(e.Id,e.Date,Met:signed || disagreement || delivered || e.Type==ContactRepair.Evidence,
                    Worked:signed,CreditedPeer:signed,CreditedOwner:signed,Differed:disagreement,
                    Reason:signed?ContactSource.SharedSignature:ContactSource.Ordinary));
            }
        }
        if(notes.Count==0) return null;
        var mine=_world.Relationships.LastOrDefault(r=>r.From==holder && r.To==peer && r.IsKnown);
        return new(holder,peer,mine?.Affinity,mine?.Trust,notes);
    }
}

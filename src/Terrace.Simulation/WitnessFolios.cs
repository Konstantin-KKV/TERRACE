using Terrace.Core;

namespace Terrace.Simulation;

public sealed record FolioInvitation(CharacterId Reader,OrganizationId Circle,WitnessPage First,WitnessPage Second,
    DateOnly Today,int Hours)
{
    public DateOnly Until=>DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,Second.Day.DayNumber+WitnessFolio.Window));
}

public sealed partial class CampaignSimulator
{
    public FolioInvitation? FolioOffer()
    {
        var c=ActiveCareer();
        var day=_world.CurrentDate;
        if(c.WitnessPages is not {Count:>=2} pages || c.Folios?.Any(f=>f.Day==day)==true ||
           pages[^1].Day.DayNumber<day.DayNumber-WitnessFolio.Window || ItineraryAt(c,day)!=null) return null;
        var me=GetCharacter(c.CharacterId);
        var hours=PersonalFreeHours(day);
        if(me.Age(day)<18 || hours<2 || _world.SectionDuty(me.Id,day)) return null;
        foreach(var reader in pages.AsEnumerable().Reverse().TakeWhile(p=>day.DayNumber-p.Day.DayNumber<=WitnessFolio.Window)
            .Select(p=>p.Reader).Distinct())
        {
            if(WitnessFolio.Pair(c,reader,day) is not { } pair) continue;
            var peer=GetCharacter(reader);
            if(peer.Age(day)<18 || peer.SteppedBackOn<=day || LocalityOf(peer)!=LocalityOf(me) ||
                TieOf(reader,me.Id) is not {Known:true,Trust:>0} || TieOf(me.Id,reader) is not {Known:true,Trust:>0} ||
                c.Commitments.Any(m=>m.On==day && m.Counterpart==reader) ||
                c.ContactRepairs?.Any(r=>r.Reader==reader && r.Day==day)==true ||
                pages.Any(p=>p.Day==day && p.Reader==reader) || _world.SectionDuty(reader,day) || _world.CourtDuty(reader,day) ||
                _world.PassportStamps.Any(s=>s.Date==day && (s.CharacterId==reader || s.CharacterId==me.Id)) ||
                _world.CommunityEvents.Any(e=>e.EventDate==day &&
                    _world.Organizations[e.OrganizationId].Members.TryGetValue(reader,out var status) && WorldState.IsCurrentMember(status))) continue;
            foreach(var group in CareerOrganizations().OrderBy(g=>g.Id.Value))
            {
                if(LocalityOf(group)!=LocalityOf(me) || !VotingMembers(group).Contains(reader) ||
                   CareerChoiceBlockedReason(c,CareerCommitmentKind.MeetSupporter,group,reader,null)!=null ||
                   GuestInvitations(c,group).ContainsKey(reader)) continue;
                return new(reader,group.Id,pair.First,pair.Second,day,hours);
            }
        }
        return null;
    }

    public WitnessFolio BindWitnessFolio(FolioInvitation invitation,bool edit)
    {
        if(invitation==null || invitation!=FolioOffer() || edit && invitation.Hours<3)
            throw new InvalidOperationException("Recheck both signed pages and the time available for editing.");
        var c=ActiveCareer();
        var me=c.CharacterId;
        var peer=invitation.Reader;
        var folio=new WitnessFolio(peer,invitation.Circle,invitation.First.Page,invitation.Second.Page,
            invitation.Today,edit?me:peer);
        var proof=folio.Entry(c);
        if(_world.History.Any(h=>h.Id==proof.Id)) throw new InvalidOperationException("Already bound.");
        _world.History.Add(proof);
        c.Commitments.Add(new(CareerCommitmentKind.MeetSupporter,folio.Day,folio.Hours,proof.Id,folio.Circle,peer));
        (c.Folios??=[]).Add(folio);
        MeetCareerSupporter(me,peer);
        ShiftPersonalTie(edit?peer:me,folio.Editor,trust:3,affinity:0,knownIfNew:false);
        return folio;
    }
}

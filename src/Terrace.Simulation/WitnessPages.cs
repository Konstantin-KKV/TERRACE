using Terrace.Core;

namespace Terrace.Simulation;

public sealed record PageInvitation(EventId Letter,CharacterId Reader,FixtureId Game,DateOnly Today,DateOnly Until,
    PassportKeepsakeKind Proposal,string JointCaption,string OwnCaption,bool JointOpen,bool OwnOpen);

public sealed partial class CampaignSimulator
{
    // A witness is free to suggest a pair of signatures only after reading an
    // on-time account. No copy of the message is added to the passport.
    public PageInvitation? WitnessInvitation()
    {
        var c=ActiveCareer();
        if(c.LettersHome==null) return null;
        var day=_world.CurrentDate;
        foreach(var letter in c.LettersHome.AsEnumerable().Reverse())
        {
            if(letter.Sent is not { } sent || day.DayNumber-sent.DayNumber is <1 or >WitnessPage.Window ||
                letter.State!=AccountStep.Kept || letter.Request.ReaderStamp==null) continue;
            var q=letter.Request;
            var reader=q.Reader;
            if(c.WitnessPages?.Any(w=>w.Game==q.Game || w.Day==day)==true ||
                c.Commitments.Any(a=>a.Counterpart==reader && a.On==day) ||
                c.Farewells?.Any(r=>r.Peer==reader && r.Day==day)==true ||
                c.ContactRepairs?.Any(r=>r.Reader==reader && r.Day==day)==true ||
                _world.PassportStamps.Any(s=>s.CharacterId==reader && s.Date==day) ||
                _world.CommunityEvents.Any(e=>e.Outcome is {Result:CommunityEventResult.Completed} o &&
                    o.Date==day && o.Participants.Contains(reader)) ||
                TieOf(reader,c.CharacterId) is not {Known:true,Trust:>0}) continue;
            if(_world.PassportStamps.FirstOrDefault(s=>s.CharacterId==reader && s.FixtureId==q.Game &&
                s.HistoryId==q.ReaderStamp) is not { } stamp ||
                _world.Fixtures.FirstOrDefault(f=>f.Id==q.Game) is not {Result:not null} game) continue;
            var first=!_world.PassportStamps.Any(s=>s.CharacterId==reader && s.Ground==stamp.Ground &&
                s.HostClubId==stamp.HostClubId && s.Date<stamp.Date);
            var idea=WitnessPage.Theme(stamp,first);
            bool Empty(PassportKeepsakeKind kind)=>c.Keepsakes?.Any(k=>k.FixtureId==q.Game && k.Kind==kind)!=true;
            bool shared=Empty(idea),solo=Empty(PassportKeepsakeKind.MatchReport);
            if(!shared || !solo) continue; // Never solicit a rewrite of an existing page.
            var hours=PersonalFreeHours(day);
            var until=DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,sent.DayNumber+WitnessPage.Window));
            return new(letter.Entries(c).Last().Id,reader,q.Game,day,until,idea,
                WitnessPage.Caption(stamp,game,_world,c.CharacterId,true),
                WitnessPage.Caption(stamp,game,_world,c.CharacterId,false),hours>=2,hours>=1);
        }
        return null;
    }

    public HistoricalEvent FileWitnessPage(PageInvitation invitation,bool joint)
    {
        if(invitation==null || WitnessInvitation()!=invitation || !(joint?invitation.JointOpen:invitation.OwnOpen))
            throw new InvalidOperationException("Recheck the reader, your page and both schedules.");
        var c=ActiveCareer();
        var caption=joint?invitation.JointCaption:invitation.OwnCaption;
        FilePassportKeepsake(invitation.Game,joint?invitation.Proposal:PassportKeepsakeKind.MatchReport,caption);
        var page=new WitnessPage(invitation.Reader,invitation.Letter,invitation.Game,invitation.Today,
            invitation.Proposal,joint,c.Keepsakes![^1].HistoryId);
        (c.WitnessPages??=[]).Add(page);
        var receipt=page.Entry(c,caption);
        _world.History.Add(receipt);
        return receipt;
    }
}

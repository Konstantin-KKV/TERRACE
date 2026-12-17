using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // One request per existing acquaintance and real match. A previous
    // broken promise needs another conversation after the breach or late reply.
    public AccountRequest? AccountInvitation()
    {
        var career=ActiveCareer();
        var me=career.CharacterId;
        var today=_world.CurrentDate;
        if(career.CanAnswer(today) || !career.Commitments.Any(c=>c.Kind==CareerCommitmentKind.MeetSupporter)) return null;
        var visits=_world.PassportStamps.Where(s=>s.CharacterId==me && s.Date>=career.StartedOn &&
            s.Date<today && today.DayNumber-s.Date.DayNumber<=14).OrderByDescending(s=>s.Date).ThenBy(s=>s.FixtureId.Value);
        var visit=visits.FirstOrDefault();
        if(visit==null || career.LettersHome?.Any(l=>l.Request.Game==visit.FixtureId)==true) return null;
        var club=_world.PrimaryClub(me);
        var next=_world.Fixtures.Where(f=>f.Date>visit.Date && (f.HomeClubId==club || f.AwayClubId==club) &&
            f.Kind==FootballFixtureKind.Club).OrderBy(f=>f.Date).ThenBy(f=>f.Id.Value).FirstOrDefault();
        if(next==null || next.Result!=null || next.Date.DayNumber-today.DayNumber<2 ||
           next.Date.DayNumber-visit.Date.DayNumber>28) return null;
        var there=_world.PassportStamps.Where(s=>s.FixtureId==visit.FixtureId).ToDictionary(s=>s.CharacterId);
        foreach(var talk in career.Commitments.Where(c=>c.Kind==CareerCommitmentKind.MeetSupporter &&
            c.Counterpart.HasValue && c.On<visit.Date).Reverse().DistinctBy(c=>c.Counterpart))
        {
            var reader=talk.Counterpart!.Value;
            if(TieOf(reader,me) is not {Known:true,Trust:>0} ||
               TieOf(me,reader) is not {Known:true,Trust:>=0} || GetCharacter(reader).Age(today)<18) continue;
            // After a disagreement the reader waits for another shared experience
            // before asking for a second perspective. They need no apology.
            if(career.WitnessPages?.FindLast(w=>w.Reader==reader) is {Joint:false} difference &&
               (visit.Date<=difference.Day || !there.ContainsKey(reader))) continue;
            var earlier=career.LettersHome?.Where(l=>l.Request.Reader==reader).ToArray() ?? [];
            if(earlier.Count(x=>x.Missed!=null)>=2 ||
               earlier.Any(x=>x.Request.Contact==talk.RecordId || x.Missed!=null && (x.Sent ?? x.Missed)>=talk.On)) continue;
            return new(reader,talk.RecordId,visit.FixtureId,visit.HistoryId,next.Id,today,next.Date.AddDays(-1),there.GetValueOrDefault(reader)?.HistoryId);
        }
        return null;
    }

    public PromisedAccount ReplyToAccountRequest(AccountRequest request,bool accept)
    {
        if(request==null || request!=AccountInvitation() || accept && PersonalHoursBalance(request.Due)<PromisedAccount.Hours)
            throw new InvalidOperationException("Recheck this invitation and the day before the next fixture.");
        var person=ActiveCareer();
        var letter=new PromisedAccount(request,accept);
        (person.LettersHome??=[]).Add(letter);
        _world.History.Add(letter.Entries(person).Single());
        return letter;
    }

    public PromisedAccount DraftPrivateAccount(PromisedAccount letter,string value)
    {
        var career=ActiveCareer();
        if(letter==null || value==null || !career.CanAnswer(_world.CurrentDate) ||
            career.LettersHome?.LastOrDefault()!=letter || !PromisedAccount.ValidDraft(value))
            throw new InvalidOperationException("Recheck the open request and the draft text.");
        var edited=letter with {Draft=value.Length==0?null:value};
        career.LettersHome[^1]=edited;
        return edited;
    }

    public bool CanWriteAccount(PromisedAccount letter) =>
        letter!=null && letter.State is AccountStep.Promised or AccountStep.Missed &&
        ActiveCareer().LettersHome?.LastOrDefault()==letter && ActiveCareer().CanAnswer(_world.CurrentDate) &&
        PersonalHoursBalance(_world.CurrentDate)+letter.HoursOn(_world.CurrentDate)>=PromisedAccount.Hours;

    public PromisedAccount SendPrivateAccount(PromisedAccount letter,string copy)
    {
        var clean=copy?.Trim();
        if(!CanWriteAccount(letter) || !PromisedAccount.ValidCopy(clean))
            throw new InvalidOperationException("Recheck the reader, your note and available hours.");
        var person=ActiveCareer();
        var updated=letter with {Sent=_world.CurrentDate,Copy=clean,Draft=null};
        person.LettersHome![^1]=updated;
        _world.History.Add(updated.Entries(person).Last());
        // A late account acknowledges the hurt without cancelling the breach.
        ShiftPersonalTie(letter.Request.Reader,person.CharacterId,updated.State==AccountStep.Late?3:6,0,true);
        return updated;
    }

    private void CheckAccountDeadline(PersonalCareer career,DateOnly day)
    {
        if(career.LettersHome?.LastOrDefault() is not {State:AccountStep.Promised} pending ||
            day<=pending.Request.Due) return;
        var missed=pending with {Missed=day};
        career.LettersHome[^1]=missed;
        _world.History.Add(missed.Entries(career).Last());
        var repeated=career.LettersHome.Any(c=>c!=missed && c.Request.Reader==pending.Request.Reader && c.Missed!=null);
        ShiftPersonalTie(pending.Request.Reader,career.CharacterId,repeated?-14:-8,repeated?-3:0,true);
    }
}

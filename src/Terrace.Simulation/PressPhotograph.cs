using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // An attended performance can stand alone in a personal album, without
    // accepting a commission, becoming a member or writing an article.
    public Negative? FrameDisplay(FixtureId fixture,PressLens lens)
    {
        if (!Enum.IsDefined(lens)) return null;
        var career=ActiveCareer();
        var game=GetFixture(fixture);
        var day=_world.CurrentDate;
        if (game.Result==null || game.Date<career.StartedOn || day<game.Date ||
            day.DayNumber-game.Date.DayNumber>SectionSwap.FilmDays(career,fixture) ||
            career.Press?.Film?.Exists(p=>p.Fixture==fixture)==true ||
            career.Press?.Reports.Exists(a=>a.Fixture==fixture && (a.Post!=null || a.Circle!=null))==true ||
            _world.PassportStamps.FirstOrDefault(s=>s.FixtureId==fixture && s.CharacterId==career.CharacterId) is not { } ticket ||
            !_world.Choreographies.Exists(c=>c.FixtureId==fixture && c.Outcome?.Participants>0) ||
            ResultSource(game) is not { } result) return null;
        var file=new OfficialPressFile(_world);
        foreach (var show in _world.Choreographies.Where(c=>c.FixtureId==fixture).OrderBy(c=>c.Id.Value))
        {
            if (show.Outcome is not {Result:ChoreographyResult.Partial or ChoreographyResult.Complete,Participants:>0} action ||
                file.Find(action.HistoryId) is not {Subject:PressSubject.Display} subject) continue;
            var credit=new MatchPrint(subject,lens,career.Signature(GetCharacter(career.CharacterId)),ticket.Ground);
            return new(PressKey(career,fixture,Negative.Evidence),fixture,career.CharacterId,result.Id,ticket.HistoryId,day,credit);
        }
        return null;
    }

    public Negative DevelopDisplay(Negative offer)
    {
        if (offer?.Print==null || FrameDisplay(offer.Fixture,offer.Print.Lens)!=offer || PersonalFreeHours(_world.CurrentDate)<1)
            throw new InvalidOperationException("Recheck the photograph, attendance and time available.");
        var career=ActiveCareer();
        var book=career.Press??=new();
        (book.Film??=[]).Add(offer);
        _world.History.Add(offer.Receipt());
        return offer;
    }
}

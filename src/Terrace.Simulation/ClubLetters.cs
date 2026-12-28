using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public ClubLetter? PreviewClubLetter(EventId meeting)
    {
        var career=ActiveCareer();
        var day=_world.CurrentDate;
        if (career.IsRetired || career.Conversations?.SingleOrDefault(e=>e.Record==meeting) is not {} source ||
            !ClubLetter.Eligible(source,career.LatestClub(source.Team),day) ||
            career.ClubLetters?.Any(p=>p.Meeting==meeting)==true ||
            TieOf(source.Friend,career.CharacterId) is not { Known:true,Trust:>0 } ||
            TieOf(career.CharacterId,source.Friend) is not { Known:true,Trust:>0 }) return null;
        return new(source.Team,source.Friend,source.Record,day,default);
    }

    public ClubLetter SendClubLetter(ClubLetter offer)
    {
        if (offer==null || PreviewClubLetter(offer.Meeting)!=offer || PersonalFreeHours(offer.Sent)<ClubLetter.Hours)
            throw new InvalidOperationException("Recheck this invitation, day and free time.");
        var career=ActiveCareer();
        var note=AddPersonalHistory(ClubLetter.Posted,ClubLetter.Caption,offer.Links(career.CharacterId));
        var entry=offer with {Record=note.Id};
        (career.ClubLetters??=[]).Add(entry);
        return entry;
    }

    private void ReadClubResults(Fixture game,HistoricalEvent report)
    {
        if (_world.Career is not {ClubLetters:{} mail} career) return;
        for (var index=0;index<mail.Count;index++)
        {
            var letter=mail[index];
            if (letter.Cutting!=null || !letter.Covers(game,_world.PrimaryClub(career.CharacterId))) continue;
            bool posted=TieOf(letter.Reader,career.CharacterId) is { Known:true,Trust:>0 } &&
                TieOf(career.CharacterId,letter.Reader) is { Known:true,Trust:>0 };
            var reply=new ClubCutting(report.Id,game.Id,game.Date,posted,default);
            var note=letter.Reply(career.CharacterId,game,reply);
            _world.History.Add(note);
            mail[index]=letter with {Cutting=reply with {Record=note.Id}};
            if (posted) ShiftPersonalTie(letter.Reader,career.CharacterId,2,1,true);
        }
    }
}

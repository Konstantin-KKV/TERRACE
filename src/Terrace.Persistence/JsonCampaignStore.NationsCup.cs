using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateNationsCup(WorldState w,int version)
    {
        var entries=w.History.Where(h=>h.Type==NationsCup.Evidence).ToArray();
        var payments=w.Transactions.Where(t=>t.Category==NationsCup.Account).ToArray();
        var fixtures=w.Fixtures.Where(f=>f.Id==NationsCup.Second || f.Id==NationsCup.Third).ToArray();
        var editions=w.Seasons.Where(s=>s.Id==NationsCup.Edition || s.CompetitionId==NationsCup.Competition).ToArray();
        if(w.Nations is not {} cup)
        {
            if(version==NationsVersion || entries.Length+payments.Length+fixtures.Length+editions.Length>0 ||
                w.Clubs.ContainsKey(NationsCup.Veyland))
                throw new InvalidDataException("A three-nations draw is missing.");
            return;
        }
        var model=cup.Season();
        var notice=cup.Draw();
        var days=cup.Games();
        if(version<NationsVersion || cup.Record.Value==Guid.Empty || cup.Transfer==Guid.Empty ||
            cup.Filed>w.CurrentDate || w.Interruption!=null || w.CoastAgreements.Count!=0 ||
            !w.Venues.ContainsKey(NationsCup.MainEnd) || !w.Venues.ContainsKey(InterruptedSeason.Harbour) ||
            !w.Clubs.TryGetValue(NationsCup.Veyland,out var team) || team!=NationsCup.Visitors(w) ||
            w.InternationalPrograms.Find(p=>p.FixtureId==cup.Opening) is not {Kind:InternationalProgramKind.NationalMatch} opening ||
            opening.OrganizerId!=cup.Organizer || opening.AgreedOn>cup.Filed || opening.AgreementHistoryId!=cup.Agreement ||
            w.Fixtures.Find(f=>f.Id==cup.Opening) is not {} first ||
            first.HomeClubId!=NationsCup.Domestic || first.AwayClubId!=NationsCup.Norhaven ||
            first.Date.DayNumber-cup.Filed.DayNumber<4 ||
            cup.Northport.DayNumber-first.Date.DayNumber is <7 or >14 ||
            cup.Breakwater.DayNumber-cup.Northport.DayNumber is <7 or >14 ||
            editions is not [var season] || season.Id!=model.Id || season.CompetitionId!=model.CompetitionId ||
            season.Name!=model.Name || season.CompetitionName!=model.CompetitionName || season.Provenance!=model.Provenance ||
            !season.Participants.SequenceEqual(model.Participants) || !season.FixtureIds.SequenceEqual(model.FixtureIds) ||
            fixtures.Length!=2 || days.Any(game=>!fixtures.Any(f=>f with {Result=null}==game)) ||
            entries is not [var record] || record with {RelatedEntityIds=notice.RelatedEntityIds}!=notice ||
            !record.RelatedEntityIds.SequenceEqual(notice.RelatedEntityIds) ||
            w.History.FindIndex(h=>h.Id==cup.Agreement)>=w.History.IndexOf(record) ||
            payments is not [var money] || money!=cup.Charge())
            throw new InvalidDataException("The three-nations schedule, participants or payment were changed.");
    }
}

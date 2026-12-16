using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Run before validating bilateral travel. Later exchange rights depend on the first match.
    private static void LoadHarbourReturn(CampaignSnapshot snapshot,WorldState world)
    {
        var notices=world.History.Where(h=>h.Type==HarbourReturn.Evidence).ToArray();
        var payments=world.Transactions.Where(t=>t.Category==HarbourReturn.Account).ToArray();
        var seasons=world.Seasons.Where(s=>s.Id==HarbourReturn.Edition).ToArray();
        var games=world.Fixtures.Where(f=>f.Id==HarbourReturn.Home || f.Id==HarbourReturn.Away).OrderBy(f=>f.Date).ToArray();
        if (snapshot.Homecoming is not { } entry)
        {
            if (snapshot.FormatVersion==ReturnVersion || notices.Length+payments.Length+seasons.Length+games.Length!=0)
                throw new InvalidDataException("A reopening is missing its programme.");
            return;
        }
        if (snapshot.FormatVersion<ReturnVersion || snapshot.Interruption is not {Reissued:not null} pause ||
            pause.On.DayNumber>DateOnly.MaxValue.DayNumber-98 || entry.Filed<HarbourReturn.Earliest(pause) ||
            entry.Filed>world.CurrentDate || entry.Filed.DayNumber>DateOnly.MaxValue.DayNumber-28 ||
            world.CivicOn(HarbourLease.Norhaven,entry.Filed) is not { } mandate ||
            mandate.Record!=entry.Mandate || !HarbourReturn.Cleared(mandate) ||
            HarbourReturn.EvidenceOfTurnout(world,entry.Filed) is not { Outcome:{ } proof } visit ||
            proof.HistoryId!=entry.Turnout || proof.Attendees.Distinct().Count()!=proof.Attendees.Count ||
            proof.ResolvedOn!=pause.Programme().Single(g=>g.Id==visit.FixtureId).Date ||
            entry.ByCouncil && (entry.Filed.Month!=10 || entry.Filed.Day!=15 || proof.Attendees.Count<2) ||
            !world.Organizations.TryGetValue(HarbourLease.Assembly,out var assembly))
            throw new InvalidDataException("The assembly had no standing to restore Harbour Field.");
        var rooms=world.HeadquartersDecisions.Where(d=>d.OrganizationId==assembly.Id).ToArray();
        var before=rooms.LastOrDefault(d=>d.EffectiveOn<entry.Filed);
        var later=rooms.Where(d=>d.EffectiveOn>=entry.Filed).ToArray();
        if (before?.Kind==HeadquartersDecisionKind.RentRoom &&
            !later.Any(d=>d.EffectiveOn==entry.Filed && d.EndsTenancyId==before.Id) ||
            (later.Length==0 ? assembly.Seat!=HarbourReturn.Room : assembly.Seat!=later[^1].Place &&
                !(later[^1].EffectiveOn==entry.Filed && later[^1].Kind!=HeadquartersDecisionKind.RentRoom &&
                    assembly.Seat==HarbourReturn.Room)))
            throw new InvalidDataException("A current tenancy prevents moving the assembly.");
        var index=IndexFor(world);
        var expected=entry.Announcement(pause);
        var registered=entry.Season();
        if (payments is not [var charge] || charge!=entry.Charge() || entry.Transfer==default ||
            index.Transactions[charge.Id].Count!=1 || entry.Record==default || index.History[entry.Record].Count!=1 ||
            index.Transactions[visit.TransactionId] is not [var fare] || fare.Amount!=-visit.Cost ||
            fare.Source!=assembly.Id.Value.ToString() || fare.Date!=visit.ConfirmedOn ||
            index.History[proof.HistoryId] is not [{Type:"MatchdayOutcome"} turnout] ||
            turnout.Date!=proof.ResolvedOn || !turnout.RelatedEntityIds.Contains(visit.Id.Value) ||
            notices is not [var paper] || paper.Id!=entry.Record || paper.RestrictedTo!=null ||
            paper.Description!=expected.Description || paper.Date!=entry.Filed || paper.Provenance!=expected.Provenance ||
            !paper.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
            throw new InvalidDataException("Invalid return payment or assembly receipt.");
        if (seasons is not [var season] || season.CompetitionId!=registered.CompetitionId ||
            season.Provenance!=registered.Provenance || season.CompetitionName!=registered.CompetitionName ||
            season.Name!=registered.Name || !season.Participants.SequenceEqual(registered.Participants) ||
            !season.FixtureIds.SequenceEqual(registered.FixtureIds) || games.Length!=2 ||
            games.Zip(entry.Programme()).Any(pair=>(pair.First with {Result=null})!=pair.Second ||
                (pair.First.Result!=null)!=(pair.First.Date<=world.CurrentDate)) ||
            world.MatchdayPlans.Any(p=>(p.FixtureId==HarbourReturn.Home || p.FixtureId==HarbourReturn.Away) && p.ConfirmedOn<entry.Filed))
            throw new InvalidDataException("Reopening dates or participants were rewritten.");
        CheckCupScores(world,games);
        world.Homecoming=entry;
    }
}

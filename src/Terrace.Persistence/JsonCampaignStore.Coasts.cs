using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateCoastTickets(WorldState world,int version)
    {
        var trips=world.Career?.Trips.Where(t=>t.Passage!=null).ToArray() ?? [];
        int records=world.History.Count(e=>e.Type==CoastTicket.Receipt);
        if(records!=trips.Length || records==0 && version==CoastTicketVersion ||
            records>0 && version<CoastTicketVersion)
            throw new InvalidDataException("A personal crossing lost its clearance or format.");
        if(records==0) return;
        var (at,check)=MatchRecordOrder(world,trips);
        var actor=world.Career!.CharacterId;
        foreach(var trip in trips)
        {
            var game=world.Fixtures.Single(f=>f.Id==trip.FixtureId);
            var terms=trip.Passage!;
            if (trip.Venue!=MatchdayVenue.Away || trip.Shift!=null || trip.Crossing!=null ||
                terms!=CoastTicket.Quote(world,game,trip.Travel,trip.BookedOn) || trip.BookedOn>terms.Deadline ||
                world.CoastTravelBlock(game.AwayClubId,game,trip.BookedOn)!=null ||
                trip.Cost!=terms.Total(world,game,trip.Travel,trip.BookedOn) ||
                check(terms.Evidence(actor,trip))!=at(trip.BookedId)+1)
                throw new InvalidDataException("The private journey differs from the published terms at purchase.");
        }
    }

    private static void LoadCoasts(CampaignSnapshot snapshot,WorldState world)
    {
        var papers = world.History.Where(h => h.Type == CoastAgreement.Source).ToArray();
        if (snapshot.CoastAgreements is not { } rows)
        {
            if (papers.Length != 0 || snapshot.FormatVersion == CoastVersion ||
                world.History.Any(h => h.Type == "InternationalProgramAgreed" && h.RelatedEntityIds.Count == 5))
                throw new InvalidDataException("A bilateral agreement register is missing.");
            return;
        }
        if (snapshot.FormatVersion < CoastVersion || rows.Count == 0 || papers.Length != rows.Count ||
            world.CivicLife.Count != 2 * rows.Count || rows[0] == null || !Enum.IsDefined(rows[0].Opening) ||
            rows[0].Opening == CoastStart.None)
            throw new InvalidDataException("The Two Coasts calendar does not match the civic pilot.");
        var index = IndexFor(world);
        for (int i = 0;i < rows.Count;i++)
        {
            var a = world.CivicLife[2*i];
            var b = world.CivicLife[2*i+1];
            var expected = i == 0 ? CoastAgreement.Start(rows[0].Opening,a,b) :
                rows[i-1].Review(world.RandomSeed,a,b,world.CoastVisits(rows[i-1].Issued,a.On));
            var paper = expected.Paper();
            var actual = papers[i];
            if (rows[i] != expected || actual.Id != paper.Id || actual.Date != paper.Date || actual.Description != paper.Description ||
                actual.RestrictedTo != null || actual.Provenance != paper.Provenance || index.History[actual.Id].Count != 1 ||
                !actual.RelatedEntityIds.SequenceEqual(paper.RelatedEntityIds))
                throw new InvalidDataException("A bilateral decision is out of order or has incompatible mandates.");
            world.CoastAgreements.Add(expected);
        }
        foreach (var program in world.InternationalPrograms.Where(p => p.Kind != InternationalProgramKind.NationalMatch))
        {
            var agreed = program.AgreedOn;
            var game = index.Fixtures[program.FixtureId].Single();
            var visit = program.Kind == InternationalProgramKind.VisitAbroad;
            if (world.CoastOn(agreed) is not { } terms ||
                world.CountryOf(world.Organizations[program.OrganizerId].ClubId)?.Id != terms.Origin ||
                program.PartnerId is not { } guest || world.CountryOf(world.Organizations[guest].ClubId)?.Id != terms.Partner ||
                world.CoastProgramBlock(agreed,game.Date) != null ||
                game.Date.DayNumber-agreed.DayNumber < (visit ? 10 : 8) + terms.Processing(program.Kind) ||
                program.Cost != (visit ? 60m : 40m) + terms.Fee(program.Kind) ||
                index.History[program.AgreementHistoryId] is not [{ Type:"InternationalProgramAgreed",RestrictedTo:null } h] ||
                h.Date != agreed || h.Provenance != DataProvenance.Simulated ||
                !h.RelatedEntityIds.SequenceEqual(new[]{program.Id.Value,program.OrganizerId.Value,game.Id.Value,
                    program.TransactionId,terms.Record.Value}))
                throw new InvalidDataException("An exchange payment, date or agreement scope is inconsistent.");
        }
        foreach (var plan in world.MatchdayPlans)
            if (world.CoastTravelBlock(world.Organizations[plan.OrganizationId].ClubId,
                    index.Fixtures[plan.FixtureId].Single(),plan.ConfirmedOn) != null)
                throw new InvalidDataException("The group could not obtain a travel permit on its booking date.");
        if (world.Career is not { } career) return;
        foreach (var trip in career.Trips)
            if (world.CoastTravelBlock(world.Characters[career.CharacterId].ClubAffinity,
                    index.Fixtures[trip.FixtureId].Single(),trip.BookedOn) != null)
                throw new InvalidDataException("The visitor could not obtain a permit on the ticket date.");
    }
}

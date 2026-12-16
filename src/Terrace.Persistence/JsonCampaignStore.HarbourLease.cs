using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadHarbourLease(CampaignSnapshot snapshot,WorldState world)
    {
        var trail=world.History.Where(e=>HarbourLease.IsRecord(e.Type)).ToArray();
        var payments=world.Transactions.Where(t=>t.Category==HarbourLease.Purpose).ToArray();
        if (snapshot.NorthportLease is not { } lease)
        {
            if (snapshot.FormatVersion==LeaseReviewVersion || trail.Length!=0 || payments.Length!=0)
                throw new InvalidDataException("A renewal decision needs its original case.");
            return;
        }
        if (snapshot.FormatVersion<LeaseReviewVersion || lease.Club!=HarbourLease.Northport ||
            lease.Host!=HarbourLease.Assembly || lease.Visitor==lease.Host ||
            !world.Organizations.TryGetValue(lease.Host,out var host) || host.ClubId!=lease.Club ||
            !world.Organizations.TryGetValue(lease.Visitor,out var group) ||
            !world.Clubs.TryGetValue(lease.Club,out var club) || club.HomeVenueId!=lease.Ground ||
            world.Seasons.Any(s=>s.Participants.Contains(lease.Club)) ||
            world.InternationalPrograms.FirstOrDefault(p=>p.Id==lease.Visit) is not { } visit ||
            visit.Kind!=InternationalProgramKind.VisitAbroad || visit.PartnerId!=lease.Host ||
            visit.FixtureId!=lease.Fixture || visit.OrganizerId!=lease.Visitor || visit.Cost<HarbourLease.Reserve ||
            visit.AgreedOn>lease.Filed || lease.Filed>=lease.Match || lease.Filed>world.CurrentDate ||
            lease.Match.DayNumber>DateOnly.MaxValue.DayNumber-HarbourLease.Days ||
            world.Fixtures.Find(f=>f.Id==lease.Fixture) is not {Kind:FootballFixtureKind.InternationalClubFriendly} game ||
            game.Date!=lease.Match || game.HomeClubId!=lease.Club || game.AwayClubId!=group.ClubId ||
            game.VenueId!=lease.Ground || (world.CurrentDate>=game.Date)!=(lease.Assessment!=null) ||
            visit.Outcome?.Participants.Count!=lease.Assessment?.Attended ||
            !world.Transactions.Any(t=>t.Id==visit.TransactionId && t.Date==visit.AgreedOn &&
                t.Source==lease.Visitor.Value.ToString() && t.Category=="International program" && t.Amount==-visit.Cost))
            throw new InvalidDataException("The renewal needs a paid visit and its actual host and attendance.");

        if (payments.Length!=(lease.Grant==null ? 0 : 1) ||
            lease.Grant is { } aid && (lease.Assessment==null || lease.Gap()<=0m || aid.PaidOn<lease.Match ||
                aid.PaidOn>world.CurrentDate || aid.PaidOn>=lease.Hearing() || aid.Payment==visit.TransactionId ||
                payments[0]!=new FinancialTransaction(aid.Payment,aid.PaidOn,-lease.Gap(),
                    lease.Visitor.Value.ToString(),lease.Club.Value.ToString(),HarbourLease.Purpose)) ||
            (world.CurrentDate>=lease.Hearing())!=(lease.Ruling!=null) ||
            lease.Ruling is { } ruling && (lease.Assessment==null || ruling.Renewed!=(lease.Gap()==0 || lease.Grant!=null)))
            throw new InvalidDataException("The ground grant and hearing must reconcile against the visit.");

        var events=lease.Evidence(visit).ToArray();
        if (events.Length!=trail.Length || events.Select(e=>e.Id).Distinct().Count()!=events.Length)
            throw new InvalidDataException("Incorrect number of renewal records.");
        for (int i=0;i<events.Length;i++)
        {
            var e=events[i];
            var record=trail[i];
            if (record.Id!=e.Id || record.Date!=e.Date || record.Type!=e.Type || record.RestrictedTo!=null ||
                record.Provenance!=e.Provenance || record.Description!=e.Description ||
                !record.RelatedEntityIds.SequenceEqual(e.RelatedEntityIds))
                throw new InvalidDataException("The published ground account no longer matches the original.");
        }
        int Position(EventId id)=>world.History.FindIndex(h=>h.Id==id);
        if (Position(visit.AgreementHistoryId)>=Position(lease.Opening) ||
            lease.Assessment is { } bill && Position(visit.Outcome!.HistoryId)>=Position(bill.Id) ||
            world.Fixtures.Any(f=>f.Id!=game.Id && f.Date>lease.Filed &&
                (f.HomeClubId==lease.Club || f.AwayClubId==lease.Club) &&
                (lease.Ruling?.Renewed!=true || f.Date<=lease.Hearing())) ||
            world.InternationalPrograms.Any(p=>p.Id!=visit.Id && p.PartnerId==lease.Host &&
                Position(p.AgreementHistoryId)>Position(lease.Opening) && (lease.Ruling?.Renewed!=true ||
                    p.AgreedOn<lease.Hearing() || Position(p.AgreementHistoryId)<Position(lease.Ruling.Id))))
            throw new InvalidDataException("A club cannot enter a new exchange while its registration is suspended.");
        world.NorthportLease=lease;
    }
}

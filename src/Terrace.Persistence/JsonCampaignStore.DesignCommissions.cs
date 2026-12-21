using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateDesignCommissions(CampaignSnapshot snapshot, WorldState world)
    {
        bool patron = world.Career?.DesignCommissions?.Any(j=>j?.Terms is { Issuer: not ArtIssuer.Group })==true;
        if (patron && snapshot.FormatVersion<ArtPatronVersion || !patron && snapshot.FormatVersion==ArtPatronVersion)
            throw new InvalidDataException("Incorrect format for funded design commissions.");
        bool pitched = world.Career?.DesignCommissions?.Any(j=>j?.Terms?.Pitch!=null)==true;
        if (pitched && snapshot.FormatVersion<ArtPitchVersion || !pitched && snapshot.FormatVersion==ArtPitchVersion)
            throw new InvalidDataException("Incorrect format for artist proposals.");
        const string fee = "Personal: " + ArtCommission.Fee;
        // An adjustment on the reserve still belongs to this ledger even when its label changes.
        int bills = world.Transactions.Count(t => t.Category is ArtCommission.Held or ArtCommission.Returned or ArtCommission.Share or fee ||
            ArtCommission.IsReserveAccount(t.Source) || ArtCommission.IsReserveAccount(t.Destination) ||
            ArtBrief.IsPatronAccount(t.Source) || ArtBrief.IsPatronAccount(t.Destination));
        int records = world.History.Count(e => e.Type is ArtCommission.Signed or ArtCommission.Declined or ArtCommission.Reviewed or ArtCommission.Closed);
        if (world.Career?.DesignCommissions is not { Count: > 0 } jobs)
        {
            if (bills != 0 || records != 0 || snapshot.FormatVersion == DesignCommissionFormatVersion ||
                world.Career?.DesignCommissions != null)
                throw new InvalidDataException("A design contract is missing.");
            return;
        }
        if (snapshot.FormatVersion < DesignCommissionFormatVersion)
            throw new InvalidDataException("Personal commissions require a newer format.");
        var index = IndexFor(world);
        var used = new HashSet<Guid>();
        var games = new HashSet<FixtureId>();
        // Rebuild each year's balance in signing order. An overdraft cannot be
        // hidden by a later cancellation or charged to another year's account.
        var funds = new Dictionary<string,decimal>(StringComparer.Ordinal);
        // The two append-only lists preserve ordering within a day. Each cursor walks
        // the campaign once, skipping unrelated activity between signing and settlement.
        int eventCursor = 0, billCursor = 0;
        bool NextEvent(EventId id)
        {
            while (eventCursor < world.History.Count)
                if (world.History[eventCursor++].Id == id) return true;
            return false;
        }
        bool Entry(EventId id, string kind, DateOnly on, Guid[] links)
        {
            records--;
            return id.Value != Guid.Empty && used.Add(id.Value) && NextEvent(id) && index.History[id] is [var e] &&
                e.Type == kind && e.Date == on && e.RestrictedTo is { Count: 0 } && e.RelatedEntityIds != null &&
                e.RelatedEntityIds.SequenceEqual(links);
        }
        bool Payment(Guid id, DateOnly on, decimal amount, string from, string to, string kind)
        {
            bills--;
            while (billCursor < world.Transactions.Count)
                if (world.Transactions[billCursor++].Id == id)
                    return id != Guid.Empty && used.Add(id) && index.Transactions[id] is [var charge] &&
                        charge == new FinancialTransaction(id,on,amount,from,to,kind);
            return false;
        }
        var lastDrawing = new Dictionary<OrganizationId,StandDesignRevision>();
        int standing = 0;
        var last = world.Career.StartedOn;
        foreach (var job in jobs)
        {
            if (job?.Terms is not { } b || job.Studies == null || b.Artist != world.Career.CharacterId ||
                b.Reviewer == b.Artist || !world.Characters.ContainsKey(b.Reviewer) ||
                b.Contributor is { } coworker && (coworker == b.Artist || coworker == b.Reviewer || !world.Characters.ContainsKey(coworker)) ||
                !world.Organizations.TryGetValue(b.Client,out var client) || b.Reputation != standing ||
                !games.Add(b.Fixture) || index.Fixtures[b.Fixture] is not [var match] ||
                match.HomeClubId != client.ClubId || match.Kind == FootballFixtureKind.NationalFriendly ||
                b.Offered < last || b.Offered > world.CurrentDate || b.Deadline <= b.Offered ||
                match.Date.DayNumber - b.Deadline.DayNumber != ArtBrief.Lead ||
                !ArtBrief.Allows(b.Issuer,b.Compact,b.Contributor.HasValue,b.Pitch) ||
                b.Pitch.HasValue && job.Reserve == null ||
                (b.Issuer == ArtIssuer.Group ? b.Patron.HasValue :
                    !b.Patron.HasValue || b.Patron != ArtBrief.PatronFor(world,client.ClubId,b.Issuer) ||
                    world.ClubDissolved(client.ClubId,b.Offered) ||
                    !world.Characters.TryGetValue(b.Artist,out var artist) || artist.ClubAffinity != client.ClubId) ||
                match.Date.DayNumber - b.Offered.DayNumber > (b.Pitch.HasValue ? ArtBrief.PitchWindow : ArtBrief.Window) ||
                !Entry(job.Brief,job.Reserve == null ? ArtCommission.Declined : ArtCommission.Signed,b.Offered,b.Links(job.Reserve)))
                throw new InvalidDataException("Invalid client, fixture, contributor, deadline or commission terms.");
            if (job.Draft != null && (!job.Open || !job.Draft.Valid()))
                throw new InvalidDataException("A saved private proof requires an active design brief.");
            if (b.Issuer != ArtIssuer.Group)
            {
                var remaining = funds.GetValueOrDefault(b.FundingAccount,ArtBrief.AnnualLimit(b.Issuer));
                if (b.Budget > remaining)
                    throw new InvalidDataException("Commission exceeds its issuer's annual allowance.");
                if (job.Reserve.HasValue) funds[b.FundingAccount] = remaining - b.Budget;
            }
            last = b.Offered;
            if (job.Reserve is not { } debit)
            {
                if (job.Closure != null || job.Studies.Count != 0)
                    throw new InvalidDataException("A declined design brief contains work.");
                continue;
            }
            if (!Payment(debit,b.Offered,-b.Budget,b.FundingAccount,job.Account,ArtCommission.Held) ||
                job.Studies.Count > 2)
                throw new InvalidDataException("Invalid brief reservation or revision count.");

            ArtStudy? prior = null;
            foreach (var study in job.Studies)
            {
                if (study?.Cut == null || !study.Cut.Valid() || study.On < last || study.On > b.Deadline ||
                    study.On > world.CurrentDate || study.Hours != (prior == null ? b.Hours : 1) ||
                    prior != null && (prior.Verdict == ArtVerdict.Approved || (prior.Cut with { Title=study.Cut.Title }) == study.Cut) ||
                    study.Materials <= 0 || study.Hands <= 0 || study.Quality is < 0 or > 100 ||
                    study.Verdict != study.Cut.Verdict(b,study.Materials,study.Hands,lastDrawing.GetValueOrDefault(b.Client)) ||
                    !Entry(study.Review,ArtCommission.Reviewed,study.On,study.Links(job)))
                    throw new InvalidDataException("Invalid artist time, proof or review.");
                prior = study;
                last = study.On;
            }
            bool approved = prior?.Verdict == ArtVerdict.Approved;
            if (job.Closure is not { } end)
            {
                if (approved || job.Studies.Count > 1 || !ReferenceEquals(jobs[^1],job) || world.CurrentDate > b.Deadline)
                    throw new InvalidDataException("An open commission is stale or already decided.");
                continue;
            }
            bool late = end.Result == ArtResult.Late;
            if (!Enum.IsDefined(end.Result) || end.On < last || end.On > world.CurrentDate ||
                (late ? end.On.DayNumber != b.Deadline.DayNumber + 1 : end.On > b.Deadline) ||
                (end.Result == ArtResult.Accepted) != approved ||
                (end.Result == ArtResult.Rejected) != (!approved && job.Studies.Count == 2) ||
                end.Result is ArtResult.Accepted or ArtResult.Rejected && end.On != last)
                throw new InvalidDataException("Invalid commission outcome or timing.");
            if (approved)
            {
                var art = world.StandDesigns.SingleOrDefault(d => d.Id == end.Drawing);
                if (art == null || art.OwnerId != b.Client || art.DesignerId != b.Artist || art.CreatedOn != end.On ||
                    art.Name != prior!.Cut.Title || !used.Add(art.Id.Value) || art.Revisions[0].SavedOn != end.On ||
                    art.Revisions[0].SectorId != StandSurface.LowerId || art.Revisions[0].PrintFormat != StandPrintFormat.Workshop ||
                    !art.Revisions[0].Layers.SequenceEqual(prior.Cut.Layers(job.Brief,b.Contributor)) ||
                    !NextEvent(art.Revisions[0].HistoryId) ||
                    index.History[art.Revisions[0].HistoryId] is not [{ Type: "StandDesignCreated", RestrictedTo: null } issued] ||
                    issued.Date != end.On || issued.RelatedEntityIds == null ||
                    !issued.RelatedEntityIds.SequenceEqual([art.Id.Value,b.Client.Value,b.Artist.Value]) ||
                    !Payment(end.Payment,end.On,b.ArtistPay,job.Account,b.Artist.Value.ToString(),fee) ||
                    end.Share.HasValue != b.Contributor.HasValue ||
                    b.Contributor is { } other && !Payment(end.Share!.Value,end.On,b.ContributorPay,job.Account,
                        other.Value.ToString(),ArtCommission.Share))
                    throw new InvalidDataException("Lost signed artwork, participant share or designer payment.");
                lastDrawing[b.Client] = art.Revisions[0];
            }
            else if (end.Drawing != null || end.Share != null ||
                !Payment(end.Payment,end.On,b.Budget,job.Account,b.FundingAccount,ArtCommission.Returned))
                throw new InvalidDataException("An unapproved design must release the complete reserve.");
            else if (b.Issuer != ArtIssuer.Group)
                funds[b.FundingAccount] += b.Budget;
            if (!Entry(end.Receipt,ArtCommission.Closed,end.On,end.Links(job)))
                throw new InvalidDataException("A commission lacks its final receipt.");
            standing += job.Standing;
            last = end.On;
        }
        if (records != 0 || bills != 0) throw new InvalidDataException("Unmatched design payment or decision.");
    }
}

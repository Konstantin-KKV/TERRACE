using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void RestoreTrust(WorldState world, CampaignSnapshot snapshot)
    {
        var entries = world.History.Where(h => SupporterTrust.IsRecord(h.Type)).ToArray();
        var payments = world.Transactions.Where(p => SupporterTrust.IsPayment(p.Category)).ToArray();
        if (snapshot.ClubTrust is not { } trust)
        {
            if (entries.Length != 0 || payments.Length != 0 || snapshot.FormatVersion == TrustVersion)
                throw new InvalidDataException("A club subscription lost its mandate.");
            return;
        }

        if (snapshot.FormatVersion < TrustVersion || trust.Opened > world.CurrentDate ||
            world.ClubTransitions.SingleOrDefault(p => p.Id == trust.Transfer) is not
                { Regional: null, TransferId: not null } transfer || transfer.ObserverId != trust.Founder ||
            transfer.ClubId != trust.Club || trust.Opened.DayNumber - transfer.TransferOn.DayNumber is < 0 or > 14 ||
            SupporterTrust.HomeDate(world,trust.Club,trust.Opened) is not { } home ||
            home.Id != trust.Fixture || home.Date != trust.Match || !Enum.IsDefined(trust.Rule) ||
            trust.Roll is not { Count: >= 2 } || trust.Roll.Any(v => v == null || !Enum.IsDefined(v.Position) ||
                v.Weight is < 1 or > 10000 || !world.Characters.ContainsKey(v.Voter) ||
                trust.Rule == GovernanceKind.Democratic && v.Weight != 1) ||
            !trust.Roll.Select(v => v.Voter).SequenceEqual(trust.Roll.Select(v => v.Voter).Distinct().OrderBy(id => id.Value)) ||
            !trust.Roll.Any(v => v.Voter == trust.Delegate) ||
            trust.Threshold != (trust.Rule switch
            {
                GovernanceKind.Democratic => trust.Roll.Count / 2 + 1,
                GovernanceKind.CollectiveCouncil => (trust.Roll.Count * 2 + 2) / 3,
                _ => (trust.Roll.Sum(v => v.Weight) + 1) / 2
            }) ||
            trust.Approved() != trust.Deposit.HasValue ||
            (trust.Approved() && world.CurrentDate >= trust.Hearing()) != (trust.Ruling != null) ||
            transfer.Federation is { } direct && (direct.SubmittedOn < trust.Opened ||
                trust.Approved() && (direct.SubmittedOn < trust.Hearing() || trust.Ruling?.Decision == TrustDecision.Seated)))
            throw new InvalidDataException("The club mandate, electorate or effective dates are inconsistent.");

        var index = IndexFor(world);
        var keys = new HashSet<Guid>();
        int e = 0, p = 0;
        bool Note(EventId key, DateOnly on, string kind, string text, Guid[] links, OrganizationId[]? audience)
        {
            if (key.Value == Guid.Empty || !keys.Add(key.Value) || index.History[key].Count != 1 || e >= entries.Length)
                return false;
            var h = entries[e++];
            return h.Id == key && h.Date == on && h.Type == kind && h.Provenance == DataProvenance.Simulated &&
                h.Description == text && h.RelatedEntityIds.SequenceEqual(links) &&
                (audience == null ? h.RestrictedTo == null : h.RestrictedTo?.SequenceEqual(audience) == true);
        }
        bool Cash(Guid? key, DateOnly on, int amount, string from, string to, string kind) =>
            key is { } id && id != Guid.Empty && keys.Add(id) && index.Transactions[id].Count == 1 &&
            p < payments.Length && payments[p++] == new FinancialTransaction(id,on,amount,from,to,kind);

        var group = trust.Founder.Value.ToString();
        if (!Note(trust.Minutes,trust.Opened,SupporterTrust.Ballot,trust.MotionText(),trust.BallotLinks(),[trust.Founder]) ||
            !world.History.TakeWhile(h => h.Id != trust.Minutes).Any(h => h.Id == transfer.TransferId) ||
            trust.Approved() && !Cash(trust.Deposit,trust.Opened,-trust.Pledge(),group,trust.Account(),SupporterTrust.Fund))
            throw new InvalidDataException("The club ballot is missing its transfer or deposit.");
        if (trust.Subscription is { } gift)
        {
            if (!trust.Approved() || trust.Guarantee || gift.PaidOn < trust.Opened || gift.PaidOn > trust.Match ||
                gift.PaidOn > world.CurrentDate || world.Career is not { } actor || actor.CharacterId != gift.Donor ||
                actor.StartedOn > gift.PaidOn || world.Characters[gift.Donor].ClubAffinity != trust.Club ||
                !Cash(gift.Debit,gift.PaidOn,-SupporterTrust.Stake,gift.Donor.Value.ToString(),
                    SupporterTrust.Gift,"Personal: " + SupporterTrust.Gift) ||
                !Note(gift.Receipt,gift.PaidOn,SupporterTrust.PrivatePledge,trust.PrivateText(false),
                    trust.PrivateLinks(gift.Donor,gift.Debit),[]))
                throw new InvalidDataException("The private community subscription cannot be verified.");
        }
        if (trust.Ruling is { } ruling)
        {
            var day = trust.Hearing();
            if (home.Result == null || trust.Evaluate(world) != (ruling.Decision,ruling.Report))
                throw new InvalidDataException("The decision does not follow the recorded attendance and funds.");
            var paid = ruling.Decision == TrustDecision.Seated;
            if (paid)
            {
                if (ruling.ReturnToGroup != null || ruling.ReturnToDonor != null || ruling.PrivateReturn != null ||
                    !Cash(ruling.Licence,day,-SupporterTrust.LicenceCost,trust.Account(),"Federation",SupporterTrust.Licence) ||
                    !Cash(ruling.Share,day,-SupporterTrust.Stake,trust.Account(),"Standbridge Cooperative",SupporterTrust.Equity))
                    throw new InvalidDataException("The licence and cooperative share must be settled exactly once.");
            }
            else
            {
                if (ruling.Licence != null || ruling.Share != null ||
                    !Cash(ruling.ReturnToGroup,day,trust.Pledge(),trust.Account(),group,SupporterTrust.Returned))
                    throw new InvalidDataException("A rejected trust bid must refund its actual group deposit.");
                if (trust.Subscription is { } donor)
                {
                    if (ruling.ReturnToDonor is not { } refund || ruling.PrivateReturn is not { } entry ||
                        !Cash(refund,day,SupporterTrust.Stake,"Personal income",donor.Donor.Value.ToString(),
                            "Personal: " + SupporterTrust.Rebate) ||
                        !Note(entry,day,SupporterTrust.PrivateRefund,trust.PrivateText(true),trust.PrivateLinks(donor.Donor,refund),[]))
                        throw new InvalidDataException("A rejected gift must return to the original donor.");
                }
                else if (ruling.ReturnToDonor != null || ruling.PrivateReturn != null)
                    throw new InvalidDataException("There was no donor to refund.");
            }
            if (!Note(ruling.Record,day,SupporterTrust.Judgement,trust.ResultText(ruling.Decision),trust.ClosingLinks(ruling),null))
                throw new InvalidDataException("The trust decision lacks its original record.");
        }
        if (p != payments.Length || e != entries.Length)
            throw new InvalidDataException("Unmatched club money or minutes.");
        world.ClubTrust = trust;
    }
}

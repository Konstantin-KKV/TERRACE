using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateGateContributions(WorldState world,int version)
    {
        var transfers=world.ClubTransitions.Where(t=>t.Federation?.Gate!=null).ToArray();
        var payments=world.Transactions.Where(t=>t.Category==GateContribution.Category).ToArray();
        if (transfers.Length==0)
        {
            if (version==GateContributionVersion || payments.Length!=0)
                throw new InvalidDataException("A club contribution is missing.");
            return;
        }
        if (version<GateContributionVersion || transfers is not [var transfer] || payments is not [var payment] ||
            transfer.Federation is not { Gate:{ } gate } review || world.ClubTrust?.Ruling?.Record!=gate.Ruling ||
            payment.Id==Guid.Empty || payment.Id!=gate.Payment || payment.Date!=review.SubmittedOn ||
            payment.Source!="Home ticket" || payment.Destination!="Federation" || payment.Amount!=-gate.Amount() ||
            review.DecisionOn.DayNumber-review.SubmittedOn.DayNumber!=2 ||
            !gate.Admissions.SequenceEqual(GateContribution.Eligible(world,transfer,review.SubmittedOn)))
            throw new InvalidDataException("Invalid gate contribution, admissions or date.");
        var index=IndexFor(world);
        if (index.Transactions[payment.Id].Count!=1 ||
            index.Transactions[review.TransactionId] is not [var debit] ||
            debit.Destination!="Stadium and competition offices" || !Guid.TryParse(debit.Source,out var sponsor) ||
            index.History[review.SubmissionId] is not [var note] ||
            note.RestrictedTo!=null || note.Provenance!=DataProvenance.Simulated ||
            !note.RelatedEntityIds.SequenceEqual([transfer.Id.Value,sponsor,debit.Id,gate.Payment,gate.Ruling.Value]))
            throw new InvalidDataException("Invalid licence contribution filing.");
        foreach (var id in gate.Admissions)
        {
            if (world.Career!.Trips.Where(t=>t.TransactionId==id).ToArray() is not [var trip])
                throw new InvalidDataException("A club admission payment was reused.");
            if (index.Transactions[id] is not [var admission] || admission.Amount!=-trip.Cost ||
                admission.Source!=world.Career.CharacterId.Value.ToString() || admission.Date!=trip.BookedOn ||
                admission.Destination!="Home ticket" || admission.Category!="Personal: Home ticket")
                throw new InvalidDataException("A used admission does not match the box office.");
        }
    }
}

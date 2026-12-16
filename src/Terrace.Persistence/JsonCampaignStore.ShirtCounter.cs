using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateShirtCounter(WorldState world, int version)
    {
        static bool Charge(FinancialTransaction t) =>
            t.Category is "Personal: " + ShirtSlip.Research or "Personal: " + ShirtSlip.Payment ||
            t.Destination is ShirtSlip.Research or ShirtSlip.Payment;
        var files = world.History.Count(h => h.Type is ShirtSlip.Bought or ShirtSlip.Checked);
        if (world.Career is not { ShirtSlips: { } slips } career)
        {
            if (version == ShirtFormatVersion || files > 0 || world.Transactions.Any(Charge))
                throw new InvalidDataException("A shirt purchase or inspection has no register.");
            return;
        }

        if (version < ShirtFormatVersion || slips.Count == 0 || files != slips.Count)
            throw new InvalidDataException("Incompatible shirt records.");
        var person = world.Characters[career.CharacterId];
        var account = person.Id.Value.ToString();
        var index = IndexFor(world);
        var tickets = career.TicketStubs(world).ToDictionary(t => t.Id);
        var ordered = tickets.Values.Select(t => t.Stamp).ToHashSet();
        var purchases = new HashSet<Guid>();
        var searches = new Dictionary<Guid,ShirtFinding>();
        var stamped = new HashSet<EventId>();
        var ids = new HashSet<Guid>();
        bool Unique(Guid id) => id != Guid.Empty && ids.Add(id);
        DateOnly? previous = null;
        int cursor = 0;
        foreach (var history in world.History)
        {
            if (cursor >= slips.Count) break;
            if (history.Type is not (ShirtSlip.Bought or ShirtSlip.Checked))
            {
                if (ordered.Contains(history.Id)) stamped.Add(history.Id);
                continue;
            }
            var slip = slips[cursor++];
            if (slip?.Piece is not { } piece || !Enum.IsDefined(piece.Claim) || !Enum.IsDefined(slip.Action) ||
                !tickets.TryGetValue(slip.Ticket,out var ticket) || !stamped.Contains(ticket.Stamp) ||
                slip.Customer != person.Id || person.Age(slip.On) < 18 || slip.On < ticket.Acquired ||
                slip.On < previous || slip.On > world.CurrentDate ||
                piece != ShirtPiece.At(world.RandomSeed,ticket,piece.Claim) ||
                !Unique(slip.Debit) || !Unique(slip.Record.Value) ||
                index.History[slip.Record].Count != 1 || index.Transactions[slip.Debit].Count != 1 ||
                history.Id != slip.Record || history.Type != slip.Kind() || history.Date != slip.On ||
                history.Description != slip.Text() || history.Provenance != DataProvenance.Simulated ||
                history.RestrictedTo is not { Count: 0 } || !history.RelatedEntityIds.SequenceEqual(slip.Links(ticket)))
                throw new InvalidDataException("Invalid match link, private receipt or shirt identity.");
            if (slip.Action == ShirtAction.Trace)
            {
                if (slip.Document != piece.SourceSheet() || !searches.TryAdd(piece.Serial,piece.Assess(slip.Document)))
                    throw new InvalidDataException("The maker record is invalid or has already been retrieved.");
            }
            else if (slip.Document != null || !purchases.Add(piece.Serial) ||
                searches.GetValueOrDefault(piece.Serial) == ShirtFinding.Contradicted)
                throw new InvalidDataException("Duplicate, withdrawn or unsupported shirt transfer.");
            previous = slip.On;
        }

        decimal balance = 0;
        cursor = 0;
        foreach (var t in world.Transactions)
        {
            if (t.Source == account || t.Destination == account) balance += t.Amount;
            if (!Charge(t)) continue;
            if (balance < 0 || cursor >= slips.Count) throw new InvalidDataException("Unfunded shirt debit.");
            var slip = slips[cursor++];
            var wallet = ShirtSlip.Wallet(slip.Action);
            if (t != new FinancialTransaction(slip.Debit,slip.On,-slip.Piece.Due(slip.Action),account,wallet,"Personal: " + wallet))
                throw new InvalidDataException("Wrong wallet, amount or shirt payment order.");
        }
        if (cursor != slips.Count) throw new InvalidDataException("Missing shirt payment.");
    }
}

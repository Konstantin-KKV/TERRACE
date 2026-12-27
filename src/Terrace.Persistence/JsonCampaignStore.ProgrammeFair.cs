using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateProgrammes(WorldState world, int version)
    {
        var receipts = world.History.Where(h=>h.Type==ProgrammeMove.Evidence).ToArray();
        var debits = world.Transactions.Where(t=>t.Category=="Personal: "+ProgrammeMove.Payment).ToArray();
        if (world.Career is not {Programmes:{ } moves} career)
        {
            if (version==ProgrammeVersion || receipts.Length+debits.Length!=0)
                throw new InvalidDataException("A programme receipt requires its title history.");
            return;
        }
        if (version<ProgrammeVersion || moves.Count==0 || receipts.Length!=moves.Count ||
            !world.Characters.TryGetValue(career.CharacterId,out var actor))
            throw new InvalidDataException("Invalid programme register or missing supporter.");

        var events = world.History.Select((h,i)=>(h.Id,i)).ToLookup(a=>a.Id,a=>a.i);
        int At(EventId id) => events[id].Count()==1 ? events[id].First() : -1;
        var ledger = world.Transactions.ToLookup(t=>t.Id);
        var account = actor.Id.Value.ToString();
        decimal balance=0;
        var balances = new Dictionary<Guid,decimal>();
        foreach (var tx in world.Transactions)
        {
            if (tx.Category=="Personal: "+ProgrammeMove.Payment) balances[tx.Id]=balance;
            if (tx.Source==account || tx.Destination==account) balance+=tx.Amount;
        }
        var fixtures = world.Fixtures.ToLookup(f=>f.Id);
        var owned = new Dictionary<Guid,ProgrammeMove>();
        var issued = new HashSet<Guid>();
        int paid=0;
        DateOnly? previous=null;
        foreach (var (move,note) in moves.Zip(receipts))
        {
            if (move?.Item == null || !Enum.IsDefined(move.Action) || move.Actor!=actor.Id || actor.Age(move.On)<18 ||
                move.On<career.StartedOn || move.On>world.CurrentDate || previous>=move.On ||
                move.Record.Value==Guid.Empty || move.Record!=note.Id || At(note.Id)<0 || note.Date!=move.On ||
                note.Provenance!=DataProvenance.Simulated || note.RestrictedTo is not { Count:0 } ||
                note.Description!=move.Caption() || !note.RelatedEntityIds.SequenceEqual(move.References()) ||
                fixtures[move.Item.Fixture].Count()!=1)
                throw new InvalidDataException("Invalid programme owner, date, scope or source.");
            previous=move.On;
            bool buying=move.Action==ProgrammeAction.Purchase, giving=move.Action==ProgrammeAction.Gift;
            bool swapping=move.Action==ProgrammeAction.Exchange, inheriting=move.Action==ProgrammeAction.Inherit;
            if ((swapping || giving)!=move.Outgoing.HasValue || move.Previous.HasValue!=move.Outgoing.HasValue ||
                giving!=move.Recipient.HasValue || inheriting!=(move.Legacy!=null) || buying!=move.Debit.HasValue ||
                !buying && move.Paid!=0)
                throw new InvalidDataException("Unexpected consideration for a programme transfer.");
            var game = fixtures[move.Item.Fixture].Single();
            var club = world.ClubAtEntry(career,move.On,move.Record);
            if ((buying || swapping) && (move.On.DayOfWeek!=DayOfWeek.Saturday ||
                !MatchProgramme.Listed(game,club,move.On) ||
                move.Item!=MatchProgramme.Issue(game,club,ProgrammeSource.Stall)))
                throw new InvalidDataException("The programme was not offered at this fair.");
            if (move.Outgoing is { } serial)
            {
                if (!owned.Remove(serial,out var prior) || prior.Record!=move.Previous ||
                    giving && (prior.Item!=move.Item || !world.Characters.TryGetValue(move.Recipient!.Value,out var reader) ||
                        reader.Id==actor.Id || reader.Age(move.On)<18 || reader.ClubAffinity!=club) ||
                    swapping && !MatchProgramme.CanSwap(prior,move.Item,move.On))
                    throw new InvalidDataException("A programme needs a unique prior owner and eligible recipient.");
            }
            if (move.Legacy is { } legacy && (legacy!=ProgrammeLegacy.For(world,career,move.On) ||
                legacy.Copy!=move.Item || At(legacy.Release)<0 || At(legacy.Release)>=At(note.Id) ||
                At(legacy.Origin)<0 || At(legacy.Origin)>=At(legacy.Release)))
                throw new InvalidDataException("Family papers do not support this bequest.");
            if (move.Debit is { } id && (id==Guid.Empty || paid>=debits.Length || ledger[id].Count()!=1 ||
                move.Paid!=move.Item.Ask(move.On) || debits[paid++]!=new FinancialTransaction(id,move.On,-move.Paid,
                    account,ProgrammeMove.Payment,"Personal: "+ProgrammeMove.Payment) || balances[id]<move.Paid))
                throw new InvalidDataException("Missing, unaffordable or incorrectly priced programme purchase.");
            if (!giving)
            {
                if (!issued.Add(move.Item.Serial)) throw new InvalidDataException("Duplicate printed copy.");
                owned.Add(move.Item.Serial,move);
            }
        }
        if (paid!=debits.Length) throw new InvalidDataException("An orphan programme debit remains.");
    }
}

using Terrace.Core;

namespace Terrace.Simulation;

public enum ShirtBlock { Done, Withdrawn, Adult, Elsewhere, NoTime, Funds }

public sealed record ShirtInspection(TicketStub Ticket, ShirtPiece Piece, DateOnly On, ShirtSlip? Trace,
    ShirtSlip? Purchase, StubSettlement? Market, decimal Balance, int Hours, ShirtBlock? Counter)
{
    public ShirtFinding Finding => Piece.Assess(Trace?.Document);
    public ShirtShelf Shelf { get; init; } = ShirtShelf.Clear;
    public (int Low,int High) Guide
    {
        get
        {
            var (low,high)=Piece.Guide(On,Trace?.Document,Ticket.Decisive,Market);
            return (Shelf.Guide(low),Shelf.Guide(high));
        }
    }
    public ShirtTransfer? Transfer { get; init; }
    public CharacterId? Owner => Transfer==null ? Purchase?.Customer : null;

    public ShirtBlock? Block(ShirtAction action)
    {
        if (!Enum.IsDefined(action)) throw new ArgumentOutOfRangeException(nameof(action));
        if (Transfer!=null) return ShirtBlock.Done;
        if ((action == ShirtAction.Trace ? Trace : Purchase) != null) return ShirtBlock.Done;
        if (action == ShirtAction.Purchase && Finding == ShirtFinding.Contradicted) return ShirtBlock.Withdrawn;
        if (Counter != null) return Counter;
        if (Hours < 1) return ShirtBlock.NoTime;
        if (Piece.Due(action) > Balance) return ShirtBlock.Funds;
        return null;
    }
}

public sealed partial class CampaignSimulator
{
    public ShirtInspection InspectShirt(Guid ticket, ShirtClaim claim)
    {
        var career = ActiveCareer();
        var member = GetCharacter(career.CharacterId);
        var stamp = career.TicketStubs(_world).SingleOrDefault(t => t.Id == ticket)
            ?? throw new InvalidOperationException("The private match admission is missing.");
        var piece = ShirtPiece.At(_world.RandomSeed,stamp,claim);
        var today = _world.CurrentDate;
        ShirtBlock? counter = member.Age(today) < 18 ? ShirtBlock.Adult
            : LocalityOf(member) != _world.Clubs[member.ClubAffinity].City ? ShirtBlock.Elsewhere : null;
        ShirtSlip? Slip(ShirtAction action) =>
            career.ShirtSlips?.Find(s => s.Piece.Serial == piece.Serial && s.Action == action);
        var result = career.Charity?.Auctions.FindLast(a => a.Stub.Id == ticket && a.Result != null)?.Result;
        return new(stamp,piece,today,Slip(ShirtAction.Trace),Slip(ShirtAction.Purchase),result,
            _world.PersonalBalance(career.CharacterId),PersonalFreeHours(today),counter)
        {
            Transfer=career.Transferred(piece.Serial),
            Shelf=career.ShirtTransfers is {Count:>0} transfers ? ShirtShelf.At(piece,today,transfers,
                career.ShirtSlips!.Where(s=>s.Action==ShirtAction.Purchase).ToDictionary(s=>s.Record)) : ShirtShelf.Clear
        };
    }

    // Resolve both sides from the live private ledger. Changing the active
    // profile, selling the comparator or revisiting a guide invalidates a pair.
    public (ShirtInspection Current,ShirtInspection Owned) CompareShirts(ShirtInspection viewed,Guid held)
    {
        var career=ActiveCareer();
        var purchase=career.ShirtSlips?.SingleOrDefault(s=>s.Action==ShirtAction.Purchase && s.Piece.Serial==held);
        if (purchase==null || purchase.Customer!=career.CharacterId || held==viewed.Piece.Serial ||
            career.Transferred(held)!=null)
            throw new InvalidOperationException("Choose a different shirt still in your collection.");
        var current=InspectShirt(viewed.Ticket.Id,viewed.Piece.Claim);
        if (current!=viewed) throw new InvalidOperationException("The selected entry has changed.");
        var other=InspectShirt(purchase.Ticket,purchase.Piece.Claim);
        if (other.Piece.Serial!=held || other.Owner!=career.CharacterId)
            throw new InvalidOperationException("This shirt is no longer available.");
        return (current,other);
    }

    public ShirtSlip ConfirmShirt(ShirtInspection reviewed, ShirtAction action)
    {
        var career = ActiveCareer();
        var current = InspectShirt(reviewed.Ticket.Id,reviewed.Piece.Claim);
        if (current != reviewed || current.Block(action) != null)
            throw new InvalidOperationException("Review the current shirt and wallet before committing.");
        var piece = current.Piece;
        var document = action == ShirtAction.Trace ? piece.SourceSheet() : null;
        var debit = PersonalPayment(career.CharacterId,-piece.Due(action),ShirtSlip.Wallet(action));
        var slip = new ShirtSlip(piece,current.Ticket.Id,career.CharacterId,action,current.On,document,debit,default);
        var record = AddPersonalHistory(slip.Kind(),slip.Text(),slip.Links(current.Ticket));
        slip = slip with { Record = record.Id };
        (career.ShirtSlips ??= []).Add(slip);
        return slip;
    }
}

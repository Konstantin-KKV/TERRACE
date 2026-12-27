using Terrace.Core;

namespace Terrace.Simulation;

public enum ProgrammeBlock { UnderAge, Elsewhere, NoHour, AlreadyVisited, Closed, Short, Away }

public sealed record ProgrammeFair(DateOnly On, string City, CharacterId Actor, decimal Cash, int Hours,
    ProgrammeBlock? Block, bool InTown, IReadOnlyList<MatchProgramme> Listings, IReadOnlyList<ProgrammeMove> Owned,
    ProgrammeLegacy? Legacy, IReadOnlyList<Character> Readers)
{
    public ProgrammeBlock? Access(ProgrammeAction action)
    {
        if (Block != null) return Block;
        if (action is ProgrammeAction.Gift or ProgrammeAction.Inherit) return null;
        if (!InTown) return ProgrammeBlock.Elsewhere;
        return On.DayOfWeek != DayOfWeek.Saturday ? ProgrammeBlock.Closed : null;
    }
}

public sealed record ProgrammeQuote(ProgrammeMove Move, decimal Cash, int Hours, ProgrammeBlock? Block);

public sealed partial class CampaignSimulator
{
    public ProgrammeFair ProgrammeMarket()
    {
        var career = ActiveCareer();
        var actor = GetCharacter(career.CharacterId);
        var club = _world.Clubs[_world.PrimaryClub(actor.Id)];
        var today = _world.CurrentDate;
        var hours = PersonalFreeHours(today);
        var moves = career.Programmes ?? [];
        // Copies deposited at the exchange become reference stock. The fair cannot
        // sell the same serial a second time or buy its own stock for cash.
        var withdrawn = moves.Select(m=>m.Item.Serial).ToHashSet();
        var available = _world.Fixtures.Where(f=>MatchProgramme.Listed(f,club.Id,today))
            .OrderByDescending(f=>f.Date).ThenBy(f=>f.Id.Value)
            .Select(f=>MatchProgramme.Issue(f,club.Id,ProgrammeSource.Stall))
            .Where(item=>!withdrawn.Contains(item.Serial)).ToArray();
        var held = ProgrammeMove.Holdings(moves).Values.OrderByDescending(m=>m.On).ToArray();
        var legacy = moves.Any(m=>m.Action==ProgrammeAction.Inherit) ? null :
            ProgrammeLegacy.For(_world,career,today);
        bool away = ItineraryAt(career,today)!=null || _world.PassportStamps.Any(s=>
            s.Date==today && s.CharacterId==actor.Id && s.Venue==MatchdayVenue.Away);
        ProgrammeBlock? block = actor.Age(today) < 18 ? ProgrammeBlock.UnderAge :
            away ? ProgrammeBlock.Away :
            moves.Any(m=>m.On==today) ? ProgrammeBlock.AlreadyVisited :
            hours < 1 ? ProgrammeBlock.NoHour : null;
        var readers = _world.Characters.Values.Where(p=>p.Id!=actor.Id && p.Age(today)>=18 && p.ClubAffinity==club.Id
            && LocalityOf(p)==LocalityOf(actor) && !_world.PassportStamps.Any(s=>s.CharacterId==p.Id && s.Date==today && s.Venue==MatchdayVenue.Away)).OrderBy(p=>p.Id.Value).ToArray();
        return new(today,club.City,actor.Id,_world.PersonalBalance(actor.Id),hours,block,LocalityOf(actor)==club.City,available,held,legacy,readers);
    }

    public ProgrammeQuote ReviewProgramme(ProgrammeAction action, Guid serial, Guid? exchange = null,
        CharacterId? recipient = null)
    {
        var market = ProgrammeMarket();
        if (!Enum.IsDefined(action) || (action==ProgrammeAction.Exchange) != exchange.HasValue ||
            (action==ProgrammeAction.Gift) != recipient.HasValue)
            throw new InvalidOperationException("Choose the incoming and outgoing copies again.");
        var sent = action == ProgrammeAction.Gift ? serial : exchange;
        var owned = market.Owned.FirstOrDefault(m=>m.Item.Serial==sent);
        var item = action switch
        {
            ProgrammeAction.Gift => owned?.Item,
            ProgrammeAction.Inherit => market.Legacy?.Copy,
            _ => market.Listings.FirstOrDefault(p=>p.Serial==serial)
        };
        if (item == null || item.Serial != serial ||
            action == ProgrammeAction.Gift && !market.Readers.Any(p=>p.Id==recipient) ||
            action == ProgrammeAction.Exchange && (owned == null || !MatchProgramme.CanSwap(owned,item,market.On)))
            throw new InvalidOperationException("The selected programme, recipient or exchange is no longer available.");
        var price = action==ProgrammeAction.Purchase ? item.Ask(market.On) : 0;
        var move = new ProgrammeMove(action,market.On,market.Actor,item,sent,recipient,owned?.Record,
            action==ProgrammeAction.Inherit ? market.Legacy : null,price,null,default);
        return new(move,market.Cash,market.Hours,market.Access(action) ??
            (price>0 && market.Cash<price ? ProgrammeBlock.Short : null));
    }

    public ProgrammeMove ConfirmProgramme(ProgrammeQuote quote)
    {
        var move = quote.Move;
        if (quote.Block != null || quote != ReviewProgramme(move.Action,move.Item.Serial,
            move.Action==ProgrammeAction.Exchange ? move.Outgoing : null,move.Recipient))
            throw new InvalidOperationException("Review current ownership, opening hours and savings.");
        var career = ActiveCareer();
        if (move.Paid > 0) move = move with
            { Debit=PersonalPayment(career.CharacterId,-move.Paid,ProgrammeMove.Payment) };
        var receipt = AddPersonalHistory(ProgrammeMove.Evidence,move.Caption(),move.References());
        move = move with { Record=receipt.Id };
        (career.Programmes ??= []).Add(move);
        return move;
    }
}

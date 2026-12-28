using Terrace.Core;

namespace Terrace.Simulation;

public sealed record HomeBookOffer(CharacterId Person, ClubId Club, SeasonId Season, FixtureId Anchor, DateOnly Day,
    bool Upgrade, decimal Cost, decimal MemberPrice, int BreakEven, bool Affordable, HomePlace[] Places);

public sealed partial class CampaignSimulator
{
    public HomeBookOffer? PreviewHomeBook(FixtureId id)
    {
        if(_world.Career is not {IsPersonalMode:true} career) return null;
        var rules=_world.CircuitOrigin is { } origin ? CircuitRegister.For(origin.Key).Schedule : null;
        if(rules==null && !GroundTransfer.Pilot(_world)) return null;
        var f=GetFixture(id);
        var day=_world.CurrentDate;
        var club=_world.PrimaryClub(career.CharacterId);
        if(f.Kind!=FootballFixtureKind.Club || f.HomeClubId!=club || f.Result!=null || f.Date<=day ||
           !PersonalAccess(career,f) || career.Trips.Any(t=>t.FixtureId==id)) return null;
        var season=_world.Seasons.LastOrDefault(s=>s.CompletedOn==null && HomeBook.Includes(_world,rules,s) &&
            s.Participants.Contains(club) && s.FixtureIds.Contains(id));
        if(season==null) return null;
        var card=career.HomeBooks?.Find(b=>b.Season==season.Id && b.Club==club);
        if(card?.Pass!=null) return null;
        var upgrade=card!=null;
        var booked=career.Trips.Select(t=>t.FixtureId).ToHashSet();
        var dates=HomeBook.Calendar(_world,rules,season,club,day)
            .Where(p=>!booked.Contains(p.Game)).ToArray();
        if(dates.Length<(upgrade ? HomeBook.Required(rules) : 1) || !dates.Any(p=>p.Game==id)) return null;
        var price=HomeBook.Price(_world,club,day,upgrade,dates.Length);
        var economy=_world.EconomyAt(club,day);
        decimal Member(FixtureId game)=>economy.Quote(HomeBook.MemberPrice-_world.HomeReduction(game,day,member:true),false);
        var member=Member(id);
        // Accumulate in fixture order, at today's local exchange rate, including
        // all advertised concessions. Never count future speculative discounts.
        decimal saved=0;
        int even=0;
        foreach(var date in dates)
        {
            var reduced=Member(date.Game);
            saved+=upgrade ? reduced : economy.Quote(HomeBook.Single-_world.HomeReduction(date.Game,day),false)-reduced;
            ++even;
            if(saved>=price) break;
        }
        if(saved<price) even=dates.Length+1;
        return new(career.CharacterId,club,season.Id,id,day,upgrade,price,member,even,
            _world.PersonalBalance(career.CharacterId)>=price,dates);
    }

    public HomeBook BuyHomeBook(HomeBookOffer terms)
    {
        if(!terms.Affordable || PreviewHomeBook(terms.Anchor) is not { } next ||
           next with {Places=terms.Places}!=terms || !next.Places.SequenceEqual(terms.Places))
            throw new InvalidOperationException("The season, wallet or home dates changed.");
        var career=ActiveCareer();
        var books=career.HomeBooks??=[];
        var payment=PersonalPayment(career.CharacterId,-next.Cost,next.Upgrade ? HomeBook.PassPayment : HomeBook.CardPayment);
        var purchase=new SeasonPurchase(next.Day,payment,next.Cost,next.Places);
        HomeBook book;
        if(next.Upgrade)
        {
            int index=books.FindIndex(b=>b.Season==next.Season && b.Club==next.Club);
            book=books[index] with {Pass=purchase};
            books[index]=book;
        }
        else
        {
            book=new(career.CharacterId,next.Club,next.Season,purchase);
            books.Add(book);
        }
        _world.History.Add(book.Evidence(next.Upgrade));
        return book;
    }
}
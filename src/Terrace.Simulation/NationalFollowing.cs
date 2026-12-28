using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public NationalFollowing? NationalOption(ClubId? team)
    {
        if (_world.Career is not {IsPersonalMode:true,National:null} person ||
            _world.InternationalPrograms.FirstOrDefault(p=>p.Kind==InternationalProgramKind.NationalMatch && p.Outcome==null) is not { } agreed ||
            person.Trips.Any(t=>t.FixtureId==agreed.FixtureId || _world.Nations?.Includes(t.FixtureId)==true)) return null;
        var game=GetFixture(agreed.FixtureId);
        if (game.Date<=_world.CurrentDate || game.Result!=null ||
            team!=null && team!=game.HomeClubId && team!=game.AwayClubId &&
            !(_world.Nations?.Opening==game.Id && team==NationsCup.Veyland)) return null;
        return new(game.Id,agreed.AgreementHistoryId,team,_world.CurrentDate,default);
    }

    public NationalFollowing FollowNational(NationalFollowing offer)
    {
        if (offer==null || NationalOption(offer.Team)!=offer || PersonalFreeHours(_world.CurrentDate)<NationalFollowing.Hours)
            throw new InvalidOperationException("Recheck the fixture, your ticket and your free hours.");
        var person=ActiveCareer();
        var note=AddPersonalHistory(NationalFollowing.Evidence,offer.Caption(_world),offer.Sources(person.CharacterId));
        return person.National=offer with {Note=note.Id};
    }

    private bool SharesNationalStand(Organization group,Fixture fixture,CharacterId supporter) =>
        fixture.Kind!=FootballFixtureKind.NationalFriendly || _world.Career is not { National:{ } choice } player ||
        player.CharacterId!=supporter || choice.SharesAllocation(fixture,_world.SupporterVenueOf(group,fixture));
}

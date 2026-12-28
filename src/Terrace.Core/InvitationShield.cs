using System.Globalization;

namespace Terrace.Core;

/// <summary>A single international invitational. An outright home league title
/// earns one entry against an invited foreign host or visitor. The calendar
/// and tickets belong to that same exchange, including a withdrawal.</summary>
public sealed record InvitationShield(SeasonId Qualifier,EventId Table,SeasonId Edition,DateOnly Filed,
    Guid Payment,EventId Entry)
{
    public const decimal Cost=12m;
    public const int Notice=4, Window=90;
    public const string Evidence="InvitationShieldEntry", Account="Invitation shield",
        Title="International Invitation Shield";
    public static readonly CompetitionId League=new(Guid.Parse("50000000-0000-0000-0000-000000000001"));
    public static readonly CompetitionId Competition=new(Guid.Parse("78656100-c001-4903-a812-000000000001"));

    // Reconstruct qualification at the time the exchange was agreed. A later
    // league result never promotes a pre-existing friendly to the shield.
    public static LeagueSeason? Place(WorldState w,InternationalProgram p,Fixture f,DateOnly date)
    {
        if(p.Kind==InternationalProgramKind.NationalMatch || f.Id!=p.FixtureId ||
            f.Kind!=FootballFixtureKind.InternationalClubFriendly || p.AgreedOn>date ||
            f.Date.DayNumber-date.DayNumber<Notice || p.PartnerId is not {} partner ||
            !w.Organizations.TryGetValue(p.OrganizerId,out var owner) ||
            !w.Organizations.TryGetValue(partner,out var other) ||
            w.CountryOf(owner.ClubId) is not {} origin || w.CountryOf(other.ClubId) is not {} guest ||
            origin.Id==guest.Id) return null;
        var season=w.Seasons.Where(s=>s.CompetitionId==League && s.CompletedOn<=p.AgreedOn)
            .MaxBy(s=>s.CompletedOn);
        if(season?.CompletedOn is not {} closed || season.CompletionHistoryId==null ||
            date.DayNumber-closed.DayNumber>Window || !season.Participants.Contains(owner.ClubId)) return null;
        var results=w.Fixtures.Where(g=>season.FixtureIds.Contains(g.Id)).ToList();
        var winners=LeagueTable.Leaders(LeagueTable.Project(season,results));
        return winners.Count==1 && winners[0]==owner.ClubId ? season : null;
    }

    public LeagueSeason Season(Fixture game,LeagueSeason source) =>
        new(Edition,Competition,Title,source.Name,[game.HomeClubId,game.AwayClubId],[game.Id])
            {Provenance=DataProvenance.Simulated};
    public FinancialTransaction Charge(InternationalProgram p) =>
        new(Payment,Filed,-Cost,p.OrganizerId.Value.ToString(),Title,Account);
    public HistoricalEvent Announcement(InternationalProgram p,Fixture f) =>
        new(Entry,Filed,Evidence,string.Create(CultureInfo.InvariantCulture,
            $"International Invitation Shield · league title verified. Final on {f.Date:yyyy-MM-dd}. A draw shares the shield."),
            [p.Id.Value,p.AgreementHistoryId.Value,p.OrganizerId.Value,Qualifier.Value,Table.Value,
             Competition.Value,Edition.Value,f.Id.Value,f.HomeClubId.Value,f.AwayClubId.Value,Payment]);
}

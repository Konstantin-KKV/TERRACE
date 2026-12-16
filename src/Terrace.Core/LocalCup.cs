using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

public enum CupSide { Locals, Depot, Post, Foundry }

/// <summary>Two residents alongside the career player. Their consent is specific to one competition day.</summary>
public sealed record CupPartners(CharacterId First, CharacterId Second)
{
    internal static byte[] Draw(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));

    public static bool Available(Character person, DateOnly day)
    {
        if (person.Age(day) < CourtSlot.MinimumAge) return false;
        string key = FormattableString.Invariant($"terrace/cup/rota/{day.DayNumber}/{person.Id.Value:N}");
        return Draw(key)[0] % 4 != 0;
    }

    public static Guid[] Booking(CharacterId applicant, VenueId venue, CupPartners? partners) =>
        partners == null ? [applicant.Value, venue.Value]
            : [applicant.Value, venue.Value, partners.First.Value, partners.Second.Value];
}

public sealed record LocalCupGame(CupSide Home, CupSide Away, int HomeGoals, int AwayGoals, bool HomeOnPens)
{
    public bool Won() => HomeGoals > AwayGoals || HomeGoals == AwayGoals && HomeOnPens;
    public CupSide Winner() => Won() ? Home : Away;
    public CupSide Loser() => Won() ? Away : Home;
}

public sealed record LocalCupRound(CupPartners Partners, LocalCupGame Ours, LocalCupGame Other, int Place)
{
    public const int RequiredClasses = 2;
    public const int RequiredSkill = 3;

    public static bool ClosedByWeather(int seed, CourtSlot slot) => slot.IsCup &&
        CupPartners.Draw(FormattableString.Invariant(
            $"terrace/cup/weather/v1/{seed}/{slot.Venue.Value:N}/{slot.Day.DayNumber}"))[0] < 12;

    // Two semifinals. One week later the winners play for first and the other teams play for third.
    // Draws never consume a simulation roll. The second round follows the saved first round.
    public static LocalCupRound Play(int seed, CourtSlot slot, CourtCondition form, CupPartners partners, LocalCupRound? qualifier)
    {
        if (slot.Class == CourtClass.CupPlaces && qualifier?.Place != 0 ||
            slot.Class == CourtClass.CupSemi && qualifier != null || !slot.IsCup)
            throw new InvalidDataException("A placement game must follow its own semifinal.");
        var roll = CupPartners.Draw(FormattableString.Invariant(
            $"terrace/cup/result/v1/{seed}/{slot.Venue.Value:N}/{slot.Day.DayNumber}"));
        // Experience and conditioning can improve a close game, but cannot guarantee a win.
        int edge = Math.Min(50, form.FootballSkill + form.Fitness / 4 + form.Motivation * 2);
        LocalCupGame Game(CupSide home, CupSide away, int i)
        {
            int a = roll[i] % 5 + (home == CupSide.Locals && roll[i + 2] % 100 < edge ? 1 : 0);
            int b = roll[i + 1] % 5;
            return new(home, away, a, b, a == b && (roll[i + 3] & 1) == 1);
        }

        if (qualifier == null)
            return new(partners, Game(CupSide.Locals, CupSide.Depot, 0), Game(CupSide.Post, CupSide.Foundry, 4), 0);
        bool final = qualifier.Ours.Won();
        var opponent = final ? qualifier.Other.Winner() : qualifier.Other.Loser();
        var other = final ? qualifier.Other.Loser() : qualifier.Other.Winner();
        var ours = Game(CupSide.Locals, opponent, 0);
        return new(partners, ours, Game(CupSide.Depot, other, 4), (final ? 1 : 3) + (ours.Won() ? 0 : 1));
    }

    public CupSide[] Table() => Place switch
    {
        1 or 2 => [Ours.Winner(), Ours.Loser(), Other.Winner(), Other.Loser()],
        3 or 4 => [Other.Winner(), Other.Loser(), Ours.Winner(), Ours.Loser()],
        _ => []
    };
}

public sealed partial record PersonalCareer
{
    public CourtSession? Qualifier(DateOnly places) =>
        Sport?.FindLast(s => s.Day.DayNumber + 7 == places.DayNumber && s.Round?.Place == 0);

    public int LocalTitles() => Sport?.Count(s => s.Round?.Place == 1) ?? 0;
}

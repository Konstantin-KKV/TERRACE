using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CityRegular(CharacterId Person,int Visits,int Hosted,CityVisit LastTogether);

public sealed partial class CampaignSimulator
{
    // A six-week programme can overlap multiple premises. A move across town
    // should not turn everybody at the print table into a stranger again.
    public const int CircleDays = 42;

    public IReadOnlyList<CityRegular> CityCircle(OrganizationId group,CityActivity activity,DateOnly day)
    {
        var session = PreviewCitySession(group,activity,day);
        return session.Block == null ? RegularsAt(ActiveCareer(),session)
            .Where(r => CanIntroduce(ActiveCareer(), GetOrganization(group), activity, day, r.Person)).ToArray() : [];
    }

    private static IReadOnlyList<CityRegular> RegularsAt(PersonalCareer career,CitySession session)
    {
        if (career.CityVisits is not { Count: >= 2 } visits) return [];
        // Visit dates are strictly increasing. Bound the search by programme
        // length, even when the career spans several decades.
        var here = session.Crew.ToHashSet();
        var shared = new Dictionary<CharacterId,CityRegular>();
        for (int i = visits.Count - 1; i >= 0; --i)
        {
            var receipt = visits[i];
            var age = session.Day.DayNumber - receipt.On.DayNumber;
            if (age > CircleDays) break;
            if (age <= 0 || receipt.Activity != session.Activity || receipt.City != session.City) continue;
            foreach (var other in receipt.Participants)
            {
                if (!here.Contains(other)) continue;
                var earlier = shared.GetValueOrDefault(other);
                shared[other] = new(other,(earlier?.Visits ?? 0) + 1,
                    (earlier?.Hosted ?? 0) + (receipt.Host == other ? 1 : 0),earlier?.LastTogether ?? receipt);
            }
        }
        var met = career.Commitments.Where(c => c.On == session.Day && c.Kind == CareerCommitmentKind.MeetSupporter)
            .Select(c => c.Counterpart).ToHashSet();
        // Seeing a name here never changes a relationship. Only the normal paid
        // two-hour meeting creates a direct introduction, once per person/day.
        return shared.Values.Where(r => r.Visits >= 2 && !met.Contains(r.Person))
            .OrderByDescending(r => r.Visits).ThenByDescending(r => r.Hosted).ThenBy(r => r.Person.Value).ToArray();
    }
}

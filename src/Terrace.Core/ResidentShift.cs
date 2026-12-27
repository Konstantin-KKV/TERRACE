using System.Globalization;

namespace Terrace.Core;

/// <summary>Discretionary allowance for incidentals on the road, separate from the
/// group's coach fare. All amounts are local to the resident. Neither a club expense
/// nor a deposit into the playable character's account.</summary>
public static class ResidentShift
{
    public const string Type="ResidentExtraShift";
    public const int Window=42, PlanningMemory=731;

    public static IEnumerable<PassportStamp> Journeys(IEnumerable<PassportStamp> visits,DateOnly due) =>
        visits.Where(s=>s.Venue==MatchdayVenue.Away && due.DayNumber-s.Date.DayNumber is >0 and <=Window)
            .OrderBy(x=>x.Date).ThenBy(x=>x.HistoryId.Value);

    public static bool Covers(HistoricalEvent h,CharacterId person,DateOnly day) =>
        h.Type==Type && h.Date==day && h.RelatedEntityIds.ElementAt(1)==person.Value;

    public static decimal Credit(HistoricalEvent shift)
    {
        if(shift.Type!=Type || shift.Description.Split('/') is not [_,_,var earned] ||
            !decimal.TryParse(earned,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount) ||
            amount is <=0 or >1000) throw new InvalidDataException("Invalid resident shift.");
        return amount;
    }

    // Only the preceding month's shift can overlap the six-week window. Retain the
    // original prices, even when a crisis later ends or a resident changes jobs.
    public static HistoricalEvent? Choose(CityOuting notice, Character person, EconomyRates rates,
        IEnumerable<PassportStamp> visits,HistoricalEvent? previous,decimal earnedRelief=0m)
    {
        var trips=Journeys(visits,notice.Due).ToArray();
        if(trips.Length==0) return null;
        var baseline=person.Skills.Contains(CharacterSkill.Finance)?12m:10m;
        // Having had to miss a meeting, pack for subsequent trips for up
        // to two seasons. This is the same saving as a practised organiser.
        // Only a recent shift contributes actual spare pay.
        if(previous!=null && (!Covers(previous,person.Id,previous.Date) || previous.Date>=notice.Due))
            throw new InvalidDataException("A previous shift belongs to this resident and predates the meeting.");
        if(previous!=null && notice.Due.DayNumber-previous.Date.DayNumber>PlanningMemory) previous=null;
        var cost=person.Skills.Contains(CharacterSkill.Logistics) || previous!=null ? 5m : 6m;
        var budget=decimal.Round(baseline*rates.HouseholdIncome,2)+earnedRelief;
        if(previous!=null && notice.Due.DayNumber-previous.Date.DayNumber<=Window) budget+=Credit(previous);
        var spent=decimal.Round(cost*trips.Length*rates.Transport,2);
        if(spent<=budget) return null;
        return Entry(notice,person.Id,trips,budget,spent,decimal.Round(6m*rates.HouseholdIncome,2),previous);
    }

    public static HistoricalEvent Entry(CityOuting notice,CharacterId person,PassportStamp[] trips,
        decimal available,decimal spent,decimal earned,HistoricalEvent? previous)
    {
        if(trips.Length==0 || spent<=available || available<0 || earned<=0 ||
            previous!=null && (!Covers(previous,person,previous.Date) ||
                notice.Due.DayNumber-previous.Date.DayNumber is <=0 or >PlanningMemory))
            throw new InvalidDataException("No resident shift needed.");
        var ids=new List<Guid>{notice.Announcement().Id.Value,person.Value};
        ids.AddRange(trips.Select(s=>s.HistoryId.Value));
        if(previous!=null) ids.Add(previous.Id.Value);
        var terms=FormattableString.Invariant($"{available:F2}/{spent:F2}/{earned:F2}");
        var key="terrace/shift/1/"+terms+"/"+string.Join("/",ids.Select(id=>id.ToString("N")));
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),notice.Due,Type,terms,ids)
            { RestrictedTo=[],Provenance=DataProvenance.Simulated };
    }
}

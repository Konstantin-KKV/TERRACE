using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public sealed record DerbyProof(HistoricalEvent Receipt,IReadOnlyList<CharacterId> Signed);

public sealed partial record OralLeaf
{
    public const string DerbyFee="Nicosia derby captions";
    public const int DerbyDeadline=300;

    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public FixtureId? Derby { get; init; }

    // Only the two original desks have this arrangement. Changing address,
    // a new neighbour or a later promotion does not create another derby.
    public static Fixture? NextDerby(WorldState w,OrganizationId group,DateOnly from)
    {
        if(w.CircuitOrigin?.Key!=LeagueCalendar.Mesaoria) return null;
        var a=EditorialRegister.Group(1001);
        var b=EditorialRegister.Group(1002);
        if(group!=a && group!=b ||
            NeighbourhoodVoices.Subject(w,a) is not { } first ||
            NeighbourhoodVoices.Subject(w,b) is not { } second) return null;
        return w.Fixtures.Where(f=>f.Kind==FootballFixtureKind.Club && f.Date>from && f.Date.DayNumber-from.DayNumber<=DerbyDeadline &&
            (f.HomeClubId==first.Club && f.AwayClubId==second.Club ||
             f.HomeClubId==second.Club && f.AwayClubId==first.Club))
            .MinBy(f=>f.Date);
    }

    // Look at the actual attendance for this booking. No inferred publication
    // from a seat forecast, entry on a private ticket or being on a club list.
    public DerbyProof? DerbyReport(WorldState w)
    {
        if(Edition!=OralEdition.DerbyCaptions || Derby is not { } fixture ||
            Partner is not { } partner || w.Fixtures.FirstOrDefault(f=>f.Id==fixture) is not {Result:not null} game)
            return null;
        var plan=w.MatchdayPlans.FirstOrDefault(p=>p.FixtureId==fixture && p.OrganizationId==Group &&
            p.Cancellation==null && p.Outcome!=null);
        var signed=new[]{Host,partner}.Where(id=>plan?.Outcome?.Attendees.Contains(id)==true).ToArray();
        Guid[] ids=[Entry().Id.Value,fixture.Value,
            ..plan?.Outcome is { } day ? new[]{plan.Id.Value,day.HistoryId.Value} : Array.Empty<Guid>(),
            ..signed.Select(id=>id.Value)];
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new{ids,game.Date});
        var receipt=new HistoricalEvent(new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16))),
            game.Date,UseEvidence,Edition.ToString(),ids){RestrictedTo=[],Provenance=DataProvenance.Simulated};
        return new(receipt,signed);
    }
}

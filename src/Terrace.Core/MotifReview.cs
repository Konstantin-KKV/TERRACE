using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum MotifMotion { Submit, AsDrawn, Programme, Charter, Civic }
public enum MotifVerdict { Submitted, Amend, Accepted, Rejected }
public enum MotifPosition { Back, Explain, Remove }
public sealed record MotifVoice(CharacterId Voter,int Weight,MotifPosition Position);
public sealed record MotifReview(OrganizationId Owner,FixtureId Fixture,VenueId Ground,StandDesignId Design,
    int Revision,EventId Artwork,DateOnly Day,MotifMotion Motion,EventId? Previous,GovernanceKind Rule,
    int Required,MotifVoice[] Voices)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReprintExperience? Reprint { get; init; }
    public const string Evidence="LocalPrintHearing";
    [JsonIgnore] public bool Caption => Motion is MotifMotion.Programme or MotifMotion.Charter or MotifMotion.Civic;
    [JsonIgnore] public int Support => Voices.Sum(v=>v.Position==MotifPosition.Back ||
        Caption && v.Position==MotifPosition.Explain ? v.Weight : 0);
    [JsonIgnore] public MotifVerdict Verdict => Motion==MotifMotion.Submit ? MotifVerdict.Submitted
        : Support>=Required ? MotifVerdict.Accepted
        : !Caption && Voices.Where(v=>v.Position!=MotifPosition.Remove).Sum(v=>v.Weight)>=Required ?
            MotifVerdict.Amend : MotifVerdict.Rejected;

    // The receipt binds the rules and electorate at the time of this particular motion.
    // Later elections, personal disclosures and departures must never change those decisions.
    public HistoricalEvent Entry()
    {
        var id=new EventId(new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)).AsSpan(0,16)));
        return new(id,Day,Evidence,FormattableString.Invariant($"r{Revision} · {Motion} · {Verdict} · {Support}/{Required}"),
            [Owner.Value,Fixture.Value,Ground.Value,Design.Value,Artwork.Value,..Previous is { } p ? new[]{p.Value} : []])
            {RestrictedTo=[Owner]};
    }

    public const string Issued="LocalPrintApproved";
    public HistoricalEvent Issuance(EventId receipt,Guid payment,DateOnly date)
    {
        var vote=Entry().Id;
        var id=new EventId(new Guid(SHA256.HashData([..vote.Value.ToByteArray(),..receipt.Value.ToByteArray(),
            ..payment.ToByteArray()]).AsSpan(0,16)));
        return new(id,date,Issued,FormattableString.Invariant($"r{Revision} · {Motion}"),
            [Owner.Value,Fixture.Value,Artwork.Value,vote.Value,receipt.Value,payment]) {RestrictedTo=[Owner]};
    }

    public static SymbolRecord[] Visible(StandDesignRevision cut)
    {
        if (!cut.Layers.Any(l=>!l.Hidden && SymbolRegistry.Resolve(l.StencilId)!=null)) return [];
        var cells=StandDesignGeometry.Compose(cut.Rows,cut.Columns,cut.Layers);
        return cells.Cast<int>().Where(i=>i>=0).Distinct().Select(i=>SymbolRegistry.Resolve(cut.Layers[i].StencilId))
            .OfType<SymbolRecord>().Distinct().ToArray();
    }
    public static bool NeedsVote(SymbolRecord[] marks) =>
        marks.Any(p=>p.Kind==SymbolKind.Country || p.Id==SymbolRegistry.HeritageFlag) ||
        marks.Any(p=>p.Kind is SymbolKind.Historical or SymbolKind.Cultural or SymbolKind.Regional) &&
        marks.Any(p=>p.Kind is SymbolKind.Club or SymbolKind.Organization);

    public static bool Host(WorldState w,OrganizationId owner,Fixture fixture,SymbolRecord[] marks) =>
        fixture.Kind==FootballFixtureKind.Club && w.Organizations[owner].ClubId==fixture.HomeClubId &&
        w.GroundIdOf(fixture) is { } ground && w.Clubs[fixture.HomeClubId].HomeVenueId==ground &&
        marks.All(p=>w.CountryOf(ground)?.Id==p.Country && SymbolRegistry.CanPrint(w,owner,p,fixture.Date));

    public static bool Allows(MotifReview? latest,MotifMotion action,bool charter) => latest?.Verdict switch
    {
        null=>action==MotifMotion.Submit,
        // A defeated appeal can have one cultural alternative on the same revision.
        // A refusal of the underlying artwork stays final.
        MotifVerdict.Rejected when latest.Motion==MotifMotion.Civic => action==MotifMotion.Programme,
        MotifVerdict.Submitted=>action is MotifMotion.Programme or MotifMotion.Civic ||
            (!charter && action is MotifMotion.AsDrawn or MotifMotion.Charter),
        MotifVerdict.Amend=>action is MotifMotion.Programme or MotifMotion.Civic || !charter && action==MotifMotion.Charter,
        _=>false
    };
}

public sealed partial class WorldState
{
    public List<MotifReview> MotifReviews { get; } = [];
    public bool RequiresProgramme(OrganizationId id) => MotifReviews.Any(r=>r.Owner==id &&
        r.Motion==MotifMotion.Charter && r.Verdict==MotifVerdict.Accepted);
    public MotifReview? LastReview(OrganizationId group,FixtureId match,EventId source) =>
        MotifReviews.LastOrDefault(r=>r.Owner==group && r.Fixture==match && r.Artwork==source);
}

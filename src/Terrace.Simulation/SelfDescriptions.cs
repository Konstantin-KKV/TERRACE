using Terrace.Core;

namespace Terrace.Simulation;

// A visitor gets a narrow projection. Earlier disclosures are part of their contemporary decisions,
// never a reason to reveal the holder's current private register, faith, birthplace or opinion scores.
public sealed record PublicIntroduction(string Region, LocalIdentity Belonging, IReadOnlyList<string> Cultures,
    PoliticalLife Politics, IReadOnlyList<(CivicTopic Topic, int Direction)> Views)
{
    public IReadOnlyList<OpenStatement> Statements {get;init;}=[];
    public IReadOnlyList<string> Citizenships {get;init;}=[];
    public IReadOnlyList<string> Languages {get;init;}=[];
    public IReadOnlyList<CareerAim> Interests {get;init;}=[];
}

/// <summary>Individual evidence from a meeting the active organization can actually read.
/// The group decision is separate from the member's earlier declaration.</summary>
public sealed record MemberStatement(string Policy,DateOnly DeclaredOn,PolicyPosition Said,
    DateOnly SettledOn,PolicyPosition Decision,EventId Minutes);

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<MemberStatement> DeclarationsOf(OrganizationId observer,CharacterId person)
    {
        if (!IsPlayerControlled(observer) || !GetOrganization(observer).Members.ContainsKey(person)) return [];
        var result=new List<MemberStatement>();
        var seen=new HashSet<string>();
        for(int i=_world.PolicyDisputes.Count-1;i>=0;i--)
        {
            var item=_world.PolicyDisputes[i];
            if (item.OrganizationId!=observer || item.Status!=PolicyDisputeStatus.Settled ||
                item.SettledHistoryId is not { } record || item.SettledPosition is not { } decision ||
                item.SettledOn is not { } day || seen.Contains(item.PolicyId) ||
                item.DeclaredStances.FirstOrDefault(d=>d.CharacterId==person) is not { } declaration ||
                HistoryTextFor(record,observer)==null) continue;
            result.Add(new(item.PolicyId,declaration.DeclaredOn,declaration.Position,day,decision,record));
            seen.Add(item.PolicyId);
        }
        return result;
    }

    public PublicIntroduction IntroductionOf(CharacterId id)
    {
        _ = GetCharacter(id);
        var career = _world.Career?.CharacterId == id ? _world.Career : null;
        var card = career?.CurrentDescription ?? SelfDescription.Blank;
        if(career==null && NeighbourhoodVoices.Public(_world,id) is { } witness)
            card=card with { Cultures=witness.PublicCultures.ToArray(), ShareCultures=true };
        var statements=Enum.GetValues<CivicTopic>().Select(t=>OpenStatement.Read(_world,id,t)).OfType<OpenStatement>().ToArray();
        var positions=statements.Select(s=>(s.Topic,s.Direction)).ToArray();
        var sharing=career?.Sharing;
        return new(card.SharePlace ? card.Region : "",card.SharePlace ? card.Belonging : LocalIdentity.Unspecified,
            card.ShareCultures ? card.Cultures.ToArray() : sharing?.Cultures?.ToArray()??[],card.SharePolitics ? card.Politics : PoliticalLife.Unspecified,positions)
        {
            Statements=statements,
            Citizenships=sharing?.Citizenships?.ToArray()??[],
            Languages=sharing?.Languages.ToArray()??[],
            Interests=sharing?.Interests.ToArray()??[]
        };
    }

    public void SetProfileSharing(ProfileSharing? selection)
    {
        var career=ActiveCareer();
        if (selection!=null && !selection.ValidFor(career))
            throw new InvalidOperationException("Only current particulars and demonstrated interests may be shared.");
        career.Sharing=selection?.Retain(career.Identity,career.CurrentDescription);
    }

    // Only the book editor replaces the legacy whole-list grant. A change to
    // languages alone must never silently open or close an existing category.
    public void SetBookVisibility(ProfileSharing? selection)
    {
        var career=ActiveCareer();
        var card=career.CurrentDescription;
        if (selection!=null && !selection.ValidFor(career,replacingAll:true))
            throw new InvalidOperationException("Unknown profile item.");
        if (card.ShareCultures)
        {
            if (selection?.Cultures?.Length==card.Cultures.Length)
                selection=selection.Languages.Length+selection.Interests.Length==0 && selection.Citizenships==null
                    ? null : selection with { Cultures=null };
            else DescribeSelf(card with { ShareCultures=false });
        }
        SetProfileSharing(selection);
    }

    public void DescribeSelf(SelfDescription card)
    {
        var career = ActiveCareer();
        if (card == null || !card.ValidFor(GetCharacter(career.CharacterId),career) || career.CurrentDescription.Same(card))
            throw new InvalidOperationException("The self-description is invalid or unchanged.");
        RecordDescription(career,new(career.Descriptions?.Count ?? 0,_world.CurrentDate,
            card with { Cultures=card.Cultures.ToArray(),PreviousHomes=card.PreviousHomes?.ToArray() },null));
        career.Sharing=career.Sharing?.Retain(career.Identity,card);
    }

    public void ReflectOn(Conviction view)
    {
        var career = ActiveCareer();
        if (view == null || !view.Valid() || view == career.PersonalView(view.Topic))
            throw new InvalidOperationException("The view is invalid or unchanged.");
        RecordDescription(career,new(career.Descriptions?.Count ?? 0,_world.CurrentDate,null,view));
    }

    private void RecordDescription(PersonalCareer career,SelfRecord entry)
    {
        var record = entry.Entry(career);
        if (_world.History.Any(e => e.Id == record.Id)) throw new InvalidOperationException("Duplicate reflection.");
        (career.Descriptions ??= []).Add(entry);
        _world.History.Add(record);
    }

    // A public instruction is scoped to one issue. Resolve conflicting
    // commitments by their current intensity, without reading personal origins.
    private int? BallotInstruction(CharacterId holder,bool ticket)
    {
        if (_world.Career is not { IsRetired:false,IsPersonalMode:false } career || career.CharacterId!=holder)
            return null;
        int? Score(CivicTopic topic) => career.PersonalView(topic) is { InstructBallot:true } view && view.CanInstruct()
            ? view.Weight() : null;
        var first=Score(ticket?CivicTopic.Equality:CivicTopic.CommunityOwnership);
        var second=Score(ticket?CivicTopic.Commercialization:CivicTopic.PrivateOwnership);
        int? voice=ticket ? null : Score(CivicTopic.SupporterDemocracy);
        if(first==null && second==null && voice==null) return null;
        return (first??0)+(voice??0)-(second??0);
    }

    private Conviction? RevisedOpinion(CharacterId id,BeliefDimension dimension) =>
        _world.Career?.CharacterId == id && Enum.TryParse<CivicTopic>(dimension.ToString(),out var topic)
            ? _world.Career.PersonalView(topic) : null;
}

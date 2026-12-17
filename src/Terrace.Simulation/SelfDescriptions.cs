using Terrace.Core;

namespace Terrace.Simulation;

// A visitor gets a narrow projection. Earlier disclosures are part of their contemporary decisions,
// never a reason to reveal the holder's current private register, faith, birthplace or opinion scores.
public sealed record PublicIntroduction(string Region, LocalIdentity Belonging, IReadOnlyList<string> Cultures,
    PoliticalLife Politics, IReadOnlyList<(CivicTopic Topic, int Direction)> Views);

public sealed partial class CampaignSimulator
{
    public PublicIntroduction IntroductionOf(CharacterId id)
    {
        _ = GetCharacter(id);
        var career = _world.Career?.CharacterId == id ? _world.Career : null;
        var card = career?.CurrentDescription ?? SelfDescription.Blank;
        if(career==null && NeighbourhoodVoices.Public(_world,id) is { } witness)
            card=card with { Cultures=witness.PublicCultures.ToArray(), ShareCultures=true };
        var positions = new List<(CivicTopic Topic,int Direction)>();
        if (NeighbourhoodVoices.Public(_world,id)?.Autonomy is { } position)
            positions.Add((CivicTopic.RegionalAutonomy,position));
        foreach (var topic in Enum.GetValues<CivicTopic>())
        {
            if (career?.PersonalView(topic) is { } view)
            {
                if (view.Audience == Disclosure.Open) positions.Add((topic,Math.Sign(view.Value)));
            }
            else if (Enum.TryParse<BeliefDimension>(topic.ToString(),out var dimension) &&
                BeliefOf(id,dimension) is { IsDeclared: true } expressed)
                positions.Add((topic, Math.Abs(expressed.Value) >= GovernancePolicy.StanceThreshold ? Math.Sign(expressed.Value) : 0));
        }
        return new(card.SharePlace ? card.Region : "",card.SharePlace ? card.Belonging : LocalIdentity.Unspecified,
            card.ShareCultures ? card.Cultures.ToArray() : [],card.SharePolitics ? card.Politics : PoliticalLife.Unspecified,positions);
    }

    public void DescribeSelf(SelfDescription card)
    {
        var career = ActiveCareer();
        if (card == null || !card.Valid() || career.CurrentDescription.Same(card))
            throw new InvalidOperationException("The self-description is invalid or unchanged.");
        RecordDescription(career,new(career.Descriptions?.Count ?? 0,_world.CurrentDate,
            card with { Cultures = card.Cultures.ToArray() },null));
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

    private Conviction? RevisedOpinion(CharacterId id,BeliefDimension dimension) =>
        _world.Career?.CharacterId == id && Enum.TryParse<CivicTopic>(dimension.ToString(),out var topic)
            ? _world.Career.PersonalView(topic) : null;
}

namespace Terrace.Core;

/// <summary>A live view over a character's own sources, not another register to keep in sync.
/// The simulation may use the underlying position. The public book may only read a statement.</summary>
public readonly struct CivicProfile
{
    private readonly WorldState _world;
    public CharacterId Person { get; }
    public CivicProfile(WorldState world,CharacterId person)
    {
        if (!world.Characters.ContainsKey(person)) throw new KeyNotFoundException("Unknown supporter.");
        _world=world;
        Person=person;
    }

    private PersonalCareer? Holder => _world.Career?.CharacterId==Person ? _world.Career : null;
    public SelfDescription? Description => Holder?.CurrentDescription;
    public SupporterIdentity? Particulars => Holder?.Identity;
    public NeighbourhoodVoice? Interview => NeighbourhoodVoices.Public(_world,Person);
    public ProfileSharing? Shared => Holder?.Sharing;

    public CivicOpinion Opinion(CivicTopic topic)
    {
        if (!Enum.IsDefined(topic)) throw new ArgumentOutOfRangeException(nameof(topic));
        var holder=Holder;
        var last=holder?.Descriptions?.FindLast(r=>r.View?.Topic==topic);
        if (last?.View is { } view)
            return new(topic,view.Weight(),Math.Sign(view.Value),view.Salience,view.Confidence,
                view.Audience,StatementSource.Personal,last.Day);

        // A stand declaration can remain in force in council until revised.
        // Taking over a character never copies those words into a new personal introduction.
        var id=Person;
        if (Dimension(topic) is { } dimension &&
            _world.CharacterBeliefs.FirstOrDefault(b=>b.CharacterId==id && b.Dimension==dimension) is { } belief)
            return new(topic,belief.Value,Math.Abs(belief.Value)>=OpenStatement.Threshold ? Math.Sign(belief.Value) : 0,
                null,null,belief.IsDeclared ? Disclosure.Open : null,StatementSource.Stand,null);

        int? sign=topic switch
        {
            CivicTopic.RegionalAutonomy=>Interview?.Autonomy,
            CivicTopic.PoliticalActivism=>Interview?.Campaigning,
            _=>null
        };
        return sign.HasValue
            ? new(topic,sign.Value*OpenStatement.Threshold,sign,null,null,Disclosure.Open,StatementSource.Interview,null)
            : new(topic,null,null,null,null,null,null,null);
    }

    public OpenStatement? Introduction(CivicTopic topic)
    {
        var opinion=Opinion(topic);
        if (Holder!=null && opinion.Source!=StatementSource.Personal) return null;
        return opinion.Statement();
    }

    public CivicOpinion Council(BeliefDimension dimension) => Opinion(dimension switch
    {
        BeliefDimension.SupporterIndependence=>CivicTopic.SupporterIndependence,
        BeliefDimension.Traditionalism=>CivicTopic.Traditionalism,
        BeliefDimension.InstitutionalTrust=>CivicTopic.InstitutionalTrust,
        BeliefDimension.PoliticalActivism=>CivicTopic.PoliticalActivism,
        _=>throw new ArgumentOutOfRangeException(nameof(dimension))
    });

    private static BeliefDimension? Dimension(CivicTopic topic) => topic switch
    {
        CivicTopic.SupporterIndependence=>BeliefDimension.SupporterIndependence,
        CivicTopic.Traditionalism=>BeliefDimension.Traditionalism,
        CivicTopic.InstitutionalTrust=>BeliefDimension.InstitutionalTrust,
        CivicTopic.PoliticalActivism=>BeliefDimension.PoliticalActivism,
        _=>null
    };
}

/// <summary>Missing, undeclared, private, on request, and an open neutral answer are distinct.
/// Legacy scores do not establish importance, certainty, or consent to speak.</summary>
public readonly record struct CivicOpinion(CivicTopic Topic,int? Weight,int? Direction,
    Importance? Salience,Importance? Confidence,Disclosure? Audience,StatementSource? Source,DateOnly? On)
{
    public OpenStatement? Statement() => Audience==Disclosure.Open && Source is { } source && Direction is { } sign
        ? new(Topic,sign,source,On) : null;
}

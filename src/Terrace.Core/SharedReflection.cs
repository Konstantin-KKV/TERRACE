namespace Terrace.Core;

public enum StatementSource { Stand, Interview, Personal }
/// <summary>Only the declared direction. Undisclosed and missing answers both return null.</summary>
public sealed record OpenStatement(CivicTopic Topic,int Direction,StatementSource Source,DateOnly? On)
{
    public const int Threshold=25;

    public static OpenStatement? Read(WorldState world,CharacterId person,CivicTopic topic) =>
        world.Characters.ContainsKey(person) && Enum.IsDefined(topic)
            ? new CivicProfile(world,person).Introduction(topic) : null;
}

public enum ReflectionChoice { Reconsider, SetAside }
/// <summary>An optional private choice after working together, never a public conversion.</summary>
public sealed record SharedReflection(EventId Visit,EventId Shift,CharacterId Host,OpenStatement Statement,
    ReflectionChoice Choice)
{
    public static bool Relevant(CityActivity activity,CivicTopic topic) => activity switch
    {
        CityActivity.PrintTable or CityActivity.Exhibition => topic is CivicTopic.SupporterIndependence or
            CivicTopic.Traditionalism or CivicTopic.PoliticalActivism or CivicTopic.RegionalAutonomy,
        CityActivity.SupportersPub or CityActivity.Square => topic is CivicTopic.Traditionalism or
            CivicTopic.PoliticalActivism or CivicTopic.RegionalAutonomy,
        _=>false
    };

    public static Conviction? Change(Conviction prior,OpenStatement speaker,bool metBefore,ReflectionChoice choice)
    {
        if (speaker.Direction==0 || speaker.Topic!=prior.Topic || Math.Sign(prior.Value)!=-speaker.Direction ||
            prior.Salience==Importance.Low) return null;
        var draft=prior with {Audience=Disclosure.Private,InstructBallot=false};
        return choice switch
        {
            ReflectionChoice.Reconsider when prior.Confidence!=Importance.High || metBefore =>
                draft with {Value=prior.Value+speaker.Direction},
            ReflectionChoice.SetAside => draft with {Salience=prior.Salience-1},
            _=>null
        };
    }
}

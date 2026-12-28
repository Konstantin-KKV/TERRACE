namespace Terrace.Core;

/// <summary>A paid extra night after entry to the first game. It changes
/// the departure home, never either kickoff, admission or original fare.</summary>
public sealed record MorningReturn(DateOnly Changed,DateOnly TravelOn,int Moved,decimal Lodging,
    Guid Payment,EventId Entry)
{
    public const string Evidence="PrivateMorningReturn",Label="Extra night before return",Category="Personal: "+Label;

    public static decimal Room(EconomyRates rates,DateOnly night)=>
        rates.Quote(night.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 5m : 7m,false);
    public static int HomeHours(PersonalItinerary route)=>(route.Return.Kilometres+149)/150;
    public static Guid[] Links(CharacterId actor,PersonalTrip first,PersonalTrip last,Guid payment)=>
        [actor.Value,first.Id.Value,last.Id.Value,first.OutcomeId!.Value.Value,
            first.BookedId.Value,last.BookedId.Value,last.FixtureId.Value,payment];
}

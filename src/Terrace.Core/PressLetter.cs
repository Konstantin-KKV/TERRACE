using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum PrintReply { Learn, Teach }
public enum PressDelay { Tomorrow, Unavailable, Declined, Duplicated, Time, Rest }
public sealed record PressLetter(FixtureId Fixture,EventId Contest,CharacterId Contact,DateOnly On,
    PrintReply Reply,EventId Shift,EventId Record)
{
    public const string Evidence="PrivatePrintExchange";
    public const int Window=14;
    public CharacterId Student(CharacterId actor) => Reply==PrintReply.Learn ? actor : Contact;
    public string Summary() => Reply==PrintReply.Learn ? "Practised the visiting cut." : "Sent working notes on the print.";
    public Guid[] References(CharacterId actor) =>
        [actor.Value,Contact.Value,Contest.Value,Fixture.Value,Shift.Value,Student(actor).Value];

    // Invitation follows the two actual signatories and their contrasting
    // stencils. Later membership and current office cannot change the pair.
    public static CharacterId? Counterpart(InternationalProgram programme,CharacterId actor)
    {
        if (programme.Festival is not { Kind:FestivalKind.PrintDuel, Result:
                { State:FestivalState.Held, Hosts:[var first], Guests:[var second] } } f ||
            first==second || f.Cut==f.GuestCut(programme)) return null;
        return actor==first ? second : actor==second ? first : null;
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<PressLetter>? PrintLetters { get; set; }
}

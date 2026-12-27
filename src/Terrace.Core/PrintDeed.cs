namespace Terrace.Core;

/// <summary>A signed transfer of the open stall, its equipment and the remainder
/// of the prepaid release. Copyright and paid contributions do not change hands.</summary>
public sealed record PrintDeed(EventId Signature, DateOnly Signed, CharacterId Founder, CharacterId Successor,
    EventId Letter, int Inventory, decimal Settled)
{
    public const string Proceeds = "Personal: Successor stall sales";

    // Live availability is checked separately. Subsequent muting, duties and
    // retirement cannot retroactively invalidate an already signed agreement.
    public static ReaderLetter? Candidate(WorldState world, PersonalCareer career, Dispatch article,
        PrintEntry last, DateOnly day)
    {
        if (last.Fixture != article.Fixture || last.Deed != null || last.Stock <= 0 ||
            last.Action is not (PrintAction.OpeningSale or PrintAction.Markdown) ||
            last.Due == null || last.Due <= day || last.Day > day) return null;
        return SerialIssue.Volunteers(world,career,day).FirstOrDefault(letter =>
            letter.Id == article.Post?.Reply?.Id && letter.Voice == ReaderVoice.SharedEnd);
    }

    public FinancialTransaction? Payment(PersonalCareer career, PrintEntry row)
    {
        if (row.Action != PrintAction.LastSale || row.Revenue <= 0) return null;
        return new(PressBook.Key(career.StartedId,row.Fixture,row.Day,"SuccessorSale").Value,row.Day,
            row.Revenue - row.Royalty,IndependentPublication.Account(career),Successor.Value.ToString(),Proceeds);
    }
}

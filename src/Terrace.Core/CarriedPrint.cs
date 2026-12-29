namespace Terrace.Core;

/// <summary>The floor a voter asked to keep above the football reserve on the day of the order.</summary>
public sealed record HallVoice(CharacterId Voter, decimal Remake)
{
    public bool Supports(SectionPrint print, decimal cost) => print.Treasury - cost - print.FootballReserve >= Remake;
}

/// <summary>A single second trip for an original set of cards. The first delegate keeps custody.</summary>
public sealed record CarriedPrint(EventId Original, IReadOnlyList<HallVoice> Ballot)
{
    public const int Lifetime = 28;
    public static bool Available(SectionPrint first, SectionPrint next) =>
        first.Result == SectionDisplay.Shown && first.Carry == null && first.Owner == next.Owner &&
        first.Volunteer == next.Volunteer && first.Design == next.Design && first.Revision == next.Revision &&
        first.Artwork == next.Artwork && first.Cells == next.Cells && first.Day <= next.Ordered &&
        next.Day.DayNumber - first.Day.DayNumber is >= SectionPrint.Gap and <= Lifetime;

    // Requoting the same order creates a new list. Compare the actual dated voices.
    public bool Equals(CarriedPrint? other) => other != null && Original == other.Original &&
        (ReferenceEquals(Ballot,other.Ballot) || Ballot != null && other.Ballot != null && Ballot.SequenceEqual(other.Ballot));
    public override int GetHashCode() => HashCode.Combine(Original, Ballot?.Count);
}

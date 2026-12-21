using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum WelcomeResult { Released, Returned, StayedAway, Missed, ShortOfTime, Rested, Served }

public sealed record WelcomeEnd(DateOnly Day, WelcomeResult Result, EventId? Source);

/// <summary>One ticket holder works the welcome desk before kickoff. A reservation is never proof of entry.</summary>
public sealed record WelcomeShift(DateOnly Joined, DateOnly MatchDay, WelcomeEnd? End = null)
{
    public const string Signup = "WelcomeDeskBooked", Settlement = "WelcomeDeskClosed";
    public const int Hours = 1, Fatigue = 3, MinimumHealth = 30;

    public int HoursOn(DateOnly day) => day == MatchDay && End is null or { Result:WelcomeResult.Served } ? Hours : 0;

    // Derive both references without advancing the campaign's entity or football streams.
    public HistoricalEvent Evidence(CharacterId person, PersonalTrip ticket, bool closed)
    {
        var final = closed ? End ?? throw new InvalidOperationException("The shift is still open.") : null;
        Guid[] keys = [person.Value, ticket.Id.Value, ticket.FixtureId.Value, ticket.BookedId.Value, ticket.TransactionId];
        if (final?.Source is { } source) keys = [.. keys, source.Value];
        var kind = closed ? Settlement : Signup;
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { kind, keys, Joined, MatchDay, final });
        var id = new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id, final?.Day ?? Joined, kind, final?.Result.ToString() ?? "Welcome desk", keys)
            { RestrictedTo = [] };
    }
}

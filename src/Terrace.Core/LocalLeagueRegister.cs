namespace Terrace.Core;

/// <summary>Stable register for one independently transferable local league.
/// Binding to the pilot is explicit. No path, script or network dependency is resolved.</summary>
public sealed record LocalLeagueRegister(string Namespace,int Version,string Requires,Guid Competition,string FoundingTitle)
{
    internal static LocalLeagueRegister For(SandboxCountry country) =>
        new(FormattableString.Invariant($"terrace.local/1/{country.Number}"),1,
            "pilot-2026",country.Key("competition"),country.League);

    internal void Check(SandboxCountry country)
    {
        if (this with { FoundingTitle = country.League } != For(country) ||
            !SupporterSandbox.ValidName(FoundingTitle)) throw new InvalidDataException("League register");
    }
}

public sealed partial record SupporterSandbox
{
    // Upgrading validates the old input first. In particular a duplicate or missing number
    // must not be repaired by assigning someone else's calendar namespace.
    public SupporterSandbox Upgrade()
    {
        Validate();
        if (Version == 2) return this;
        var current = this with { Version = 2, Countries = Countries.Select(c =>
            c with { Register = LocalLeagueRegister.For(c) }).ToArray() };
        current.Validate();
        return current;
    }

    public SupporterSandbox SingleLeague(int number,int end)
    {
        var current = Upgrade();
        var league = current.Countries.SingleOrDefault(c => c.Number == number)
            ?? throw new InvalidDataException("Country ID");
        var pack = current with { Countries = [league], StartCountry = number, StartEnd = end };
        pack.Validate();
        return pack;
    }

    public SupporterSandbox WithLeague(SupporterSandbox module)
    {
        var current = Upgrade();
        var second = module.Upgrade();
        if (second.Countries.Count != 1) throw new InvalidDataException("One league");
        var other = second.Countries[0];
        if (current.Countries.Any(c => c.Number == other.Number))
            throw new InvalidDataException("League collision");
        if (current.Countries.Count != 1) throw new InvalidDataException("Full world");
        var joined = current with { Countries = [current.Countries[0],other] };
        joined.Validate();
        return joined;
    }
}

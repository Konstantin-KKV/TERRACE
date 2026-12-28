using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum LocalIdentity { Unspecified, City, Region, Country, Several }
public enum PoliticalLife { Unspecified, Neutral, Undecided, Disinterested, AgainstCampaigning, Involved, Independent }
public enum CivicTopic
{
    SupporterIndependence, Traditionalism, InstitutionalTrust, PoliticalActivism,
    RegionalAutonomy, Nationalism, Internationalism, Equality, Commercialization,
    PrivateOwnership, SupporterDemocracy, CommunityOwnership, Boycotts
}
public enum Importance { Low, Medium, High }
public enum Disclosure { Private, OnRequest, Open }

/// <summary>Missing means unspecified. An expressed neutral view has a signed value of zero.</summary>
public sealed record Conviction(CivicTopic Topic, int Value, Importance Salience, Importance Confidence, Disclosure Audience)
{
    // Expressing an opinion alone never authorizes a vote in group mode.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool InstructBallot {get;init;}
    public static bool BallotTopic(CivicTopic topic) => topic is CivicTopic.Commercialization or CivicTopic.Equality or
        CivicTopic.CommunityOwnership or CivicTopic.PrivateOwnership or CivicTopic.SupporterDemocracy;
    public bool CanInstruct() => BallotTopic(Topic) && Audience==Disclosure.Open && Value!=0 && Salience!=Importance.Low;
    public bool Valid() => (!InstructBallot || CanInstruct()) && Enum.IsDefined(Topic) && Value is >= -2 and <= 2 && Enum.IsDefined(Salience)
        && Enum.IsDefined(Confidence) && Enum.IsDefined(Audience);
    public int Weight() => Value * (12 + 11 * (int)Salience + 8 * (int)Confidence);
}

/// <summary>Only the holder supplies these descriptions. None are derived from legal status or location.</summary>
public sealed partial record SelfDescription(string Birthplace, string Nationality, string Ethnicity, string Region,
    string[] Cultures, LocalIdentity Belonging, PoliticalLife Politics, string Affiliation, string Tradition,
    string Practice, bool SharePlace, bool ShareCultures, bool SharePolitics)
{
    // Only an explicit link pins a register entry. Identical free text from
    // older saves remains private text without any inferred civic attributes.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CityId? BirthCity { get; init; }
    public static SelfDescription Blank => new("","","","",[],LocalIdentity.Unspecified,PoliticalLife.Unspecified,
        "","","",false,false,false);
    private static bool ValidPart(string? text) => text is { Length: <= SupporterIdentity.MaximumTerm }
        && text.Trim() == text && !text.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
    public bool Valid() => (PrivateNames?.Valid()??true) && ValidOrigin() && (BirthCity == null || Matchbook.First.Places.Any(p => p.Id == BirthCity && p.Named(Birthplace))) &&
        Enum.IsDefined(Belonging) && Enum.IsDefined(Politics) &&
        new[] { Birthplace,Nationality,Ethnicity,Region,Affiliation,Tradition,Practice }.All(ValidPart) &&
        Cultures is { Length: <= SupporterIdentity.MaximumEntries } && Cultures.All(t => ValidPart(t) &&
            t.Length != 0 && !t.Contains(';')) && Cultures.Distinct(StringComparer.OrdinalIgnoreCase).Count()==Cultures.Length &&
        (!SharePlace || Region.Length > 0 || Belonging!=LocalIdentity.Unspecified) &&
        (!ShareCultures || Cultures.Length > 0) && (!SharePolitics || Politics!=PoliticalLife.Unspecified);
    public bool Same(SelfDescription other) => this with { Cultures=other.Cultures,PreviousHomes=other.PreviousHomes } == other &&
        Cultures.SequenceEqual(other.Cultures) && (PreviousHomes??[]).SequenceEqual(other.PreviousHomes??[]);
}

public sealed record SelfRecord(int Sequence, DateOnly Day, SelfDescription? Description, Conviction? View)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PrivateParticulars? Particulars {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SharedReflection? Reflection {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public FamilyReading? Family {get;init;}

    public const string Evidence = "PersonalSelfRecord";
    public HistoricalEvent Entry(PersonalCareer career)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(this);
        var key = new EventId(new Guid(SHA256.HashData([..career.StartedId.Value.ToByteArray(),..data]).AsSpan(0,16)));
        return new HistoricalEvent(key,Day,Evidence,
            Particulars!=null ? "Private particulars revised." : View == null ? "Self-description revised." : "Personal view revised.",
            [career.CharacterId.Value]) { RestrictedTo = [], Provenance = DataProvenance.Simulated };
    }
}

/// <summary>One opt-in private diary leaf. Closing a series records only its
/// end. No language, address or owner permission is copied to the diary.</summary>
public sealed record PrivateParticulars(string[] Citizenships,string[] Ancestries,bool Closed)
{
    public static PrivateParticulars Capture(SupporterIdentity? profile) =>
        new(profile?.Citizenships.ToArray()??[],profile?.Ancestries.ToArray()??[],false);

    public bool Matches(SupporterIdentity? profile) =>
        Citizenships.SequenceEqual(profile?.Citizenships??[]) && Ancestries.SequenceEqual(profile?.Ancestries??[]);

    public bool Follows(PrivateParticulars? previous)
    {
        if (Citizenships==null || Ancestries==null) return false;
        if (Closed) return previous is {Closed:false} && Citizenships.Length+Ancestries.Length==0;
        var current=new SupporterIdentity(Citizenships,Ancestries,[],"");
        if (Citizenships.Length+Ancestries.Length>0 && !current.IsValid()) return false;
        return previous is {Closed:false} ? !previous.Matches(current) : Citizenships.Length+Ancestries.Length>0;
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore] public PrivateParticulars? LastParticulars =>
        Descriptions?.FindLast(r=>r.Particulars!=null)?.Particulars;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SelfRecord>? Descriptions { get; set; }
    [JsonIgnore] public SelfDescription CurrentDescription =>
        Descriptions?.FindLast(e => e.Description != null)?.Description ?? SelfDescription.Blank;
    public Conviction? PersonalView(CivicTopic topic) => Descriptions?.FindLast(e => e.View?.Topic == topic)?.View;
}

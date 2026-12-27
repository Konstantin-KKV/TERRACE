using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A remembered home, supplied by the holder. Whole calendar years,
/// inclusive. A gap is unknown. This cannot produce an arrival or match stamp.</summary>
public sealed record FormerHome(int From,int Until,string City,string Country)
{
    internal static bool ValidTerm(string? field) => !string.IsNullOrWhiteSpace(field) &&
        field.Length<=SupporterIdentity.MaximumTerm && field==field.Trim() &&
        !field.Any(c=>char.IsControl(c) || char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format);
    internal bool Valid() => From is >0 and <=9999 && Until>=From && Until<=9999 &&
        ValidTerm(City) && ValidTerm(Country);
}

public sealed partial record SelfDescription
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? OriginCountry {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public FormerHome[]? PreviousHomes {get;init;}
    [JsonIgnore] public bool HasOrigins=>OriginCountry!=null || PreviousHomes!=null;

    private bool ValidOrigin()
    {
        if (OriginCountry!=null && !FormerHome.ValidTerm(OriginCountry)) return false;
        if (PreviousHomes==null) return true;
        if (PreviousHomes.Length is 0 or > SupporterIdentity.MaximumEntries) return false;
        var through=0;
        foreach(var home in PreviousHomes)
        {
            if (home==null || !home.Valid() || home.From<=through) return false;
            through=home.Until;
        }
        return true;
    }

    public bool ValidFor(Character person,PersonalCareer career)=>Valid() && (PreviousHomes==null ||
        PreviousHomes[0].From>=person.BirthDate.Year && PreviousHomes[^1].Until<career.StartedOn.Year);
}

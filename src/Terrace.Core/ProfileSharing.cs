using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Present-tense contact details, never a list of former permissions.
/// A language must still match verbatim. Indices would silently grant consent
/// to an entirely different entry when a holder edits the private list.</summary>
public sealed record ProfileSharing(string[] Languages,CareerAim[] Interests)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Citizenships {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Cultures {get;init;}
    [JsonIgnore] public bool HasAffiliations => Citizenships!=null || Cultures!=null;

    private static bool ValidTerms(string[]? choices,IReadOnlyList<string>? source) =>
        choices==null || (choices.Length is >0 and <= SupporterIdentity.MaximumEntries &&
            choices.Distinct(StringComparer.OrdinalIgnoreCase).Count()==choices.Length &&
            choices.All(name=>!string.IsNullOrWhiteSpace(name) && !name.Any(c=>char.IsControl(c) ||
                char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format) &&
                source?.Contains(name,StringComparer.Ordinal)==true));

    public bool ValidFor(PersonalCareer owner,bool replacingAll=false)
    {
        if (Languages is not {Length: <= SupporterIdentity.MaximumEntries} ||
            Interests is not {Length: <= 6} || (!HasAffiliations && Languages.Length+Interests.Length==0) ||
            !ValidTerms(Citizenships,owner.Identity?.Citizenships) ||
            !ValidTerms(Cultures,owner.CurrentDescription.Cultures) ||
            (Cultures!=null && owner.CurrentDescription.ShareCultures && !replacingAll) ||
            Languages.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Languages.Length ||
            Interests.Distinct().Count()!=Interests.Length) return false;
        if (Languages.Length!=0 && !ValidTerms(Languages,owner.Identity?.Languages)) return false;
        if (Interests.Length==0) return true;
        var known=owner.InterestExamples().Select(item=>item.Aim).ToHashSet();
        return Interests.All(i=>InterestSession.Related(i) && known.Contains(i));
    }

    private static string[]? Keep(string[]? choices,IReadOnlyList<string>? source)
    {
        var kept=choices?.Where(t=>source?.Contains(t,StringComparer.Ordinal)==true).ToArray();
        return kept is {Length:>0} ? kept : null;
    }

    public ProfileSharing? Retain(SupporterIdentity? identity,SelfDescription description)
    {
        var kept=new ProfileSharing(Keep(Languages,identity?.Languages)??[],Interests.ToArray())
        {
            Citizenships=Keep(Citizenships,identity?.Citizenships),
            Cultures=description.ShareCultures ? null : Keep(Cultures,description.Cultures)
        };
        return !kept.HasAffiliations && kept.Languages.Length+kept.Interests.Length==0 ? null : kept;
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ProfileSharing? Sharing {get;set;}
}

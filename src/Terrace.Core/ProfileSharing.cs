using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Present-tense contact details, never a list of former permissions.
/// A language must still match verbatim. Indices would silently grant consent
/// to an entirely different entry when a holder edits the private list.</summary>
public sealed record ProfileSharing(string[] Languages,CareerAim[] Interests)
{
    public bool ValidFor(PersonalCareer owner)
    {
        if (Languages is not {Length: <= SupporterIdentity.MaximumEntries} ||
            Interests is not {Length: <= 6} || Languages.Length+Interests.Length==0 ||
            Languages.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Languages.Length ||
            Interests.Distinct().Count()!=Interests.Length) return false;
        if (Languages.Any(name=>string.IsNullOrWhiteSpace(name) || name.Any(c=>char.IsControl(c) ||
                char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format) ||
                owner.Identity?.Languages.Contains(name,StringComparer.Ordinal)!=true)) return false;
        if (Interests.Length==0) return true;
        var known=owner.InterestExamples().Select(item=>item.Aim).ToHashSet();
        return Interests.All(i=>InterestSession.Related(i) && known.Contains(i));
    }

    public ProfileSharing? RetainLanguages(SupporterIdentity? identity)
    {
        var kept=Languages.Where(t=>identity?.Languages.Contains(t,StringComparer.Ordinal)==true).ToArray();
        return kept.Length+Interests.Length==0 ? null : new(kept,Interests);
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ProfileSharing? Sharing {get;set;}
}

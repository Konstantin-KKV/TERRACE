using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Self-supplied names for the private career. The existing cast ID
/// and signed publications are stable. Disclosure uses the separate byline.</summary>
public sealed record PersonalNames(string Given,string Family,string Hometown)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool FamilyFirst {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? InEnglish {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? InRussian {get;init;}
    [JsonIgnore] public bool HasVariants=>FamilyFirst || InEnglish!=null || InRussian!=null;

    // No transliteration from a guessed language. A supplied spelling is a
    // complete form so that particles, ordering and mononyms survive a change of UI.
    public string ForReader(bool russian)=>(russian?InRussian:InEnglish)??Full;

    public static PersonalNames? Optional(string given,string family,string hometown)=>
        (given,family,hometown)==("","","") ? null : new(given,family,hometown);

    private static bool Part(string? value,int limit=36)=>value=="" ||
        !string.IsNullOrWhiteSpace(value) && value==value.Trim() && value.Length<=limit && value.Any(char.IsLetter) &&
        value.All(c=>char.IsLetter(c) || c is ' ' or '-' or '.' or '\'' or '’' or '·' ||
            char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.NonSpacingMark);
    private static bool Spelling(string? name)=>name==null || name.Length!=0 && Part(name,73);
    public bool Valid()=>Part(Given) && Part(Family) && Spelling(InEnglish) && Spelling(InRussian) &&
        (!FamilyFirst || Given.Length!=0 && Family.Length!=0) &&
        (!HasVariants || Given.Length+Family.Length>0) &&
        (Hometown=="" || FormerHome.ValidTerm(Hometown)) &&
        (Given!="" || Family!="" || Hometown!="");
    [JsonIgnore] public string Full=>string.Join(" ",(FamilyFirst ? new[]{Family,Given} : new[]{Given,Family}).Where(n=>n.Length>0));
}

public sealed partial record SelfDescription
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PersonalNames? PrivateNames {get;init;}
}

public sealed partial record PersonalCareer
{
    public string PersonalLabel(Character owner,bool? russian=null)
    {
        if (owner.Id!=CharacterId || CurrentDescription.PrivateNames is not {Full.Length:>0} names) return owner.Name;
        return russian is { } ru ? names.ForReader(ru) : names.Full;
    }
}

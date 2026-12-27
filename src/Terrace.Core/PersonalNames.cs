using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Self-supplied names for the private career. The existing cast ID
/// and signed publications are stable. Disclosure uses the separate byline.</summary>
public sealed record PersonalNames(string Given,string Family,string Hometown)
{
    public static PersonalNames? Optional(string given,string family,string hometown)=>
        (given,family,hometown)==("","","") ? null : new(given,family,hometown);

    private static bool Part(string? value)=>value=="" ||
        FormerHome.ValidTerm(value) && value!.Length<=36 && value.Any(char.IsLetter) &&
        value.All(c=>char.IsLetter(c) || c is ' ' or '-' or '.' or '\'' or '’' or '·' ||
            char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.NonSpacingMark);
    public bool Valid()=>Part(Given) && Part(Family) &&
        (Hometown=="" || FormerHome.ValidTerm(Hometown)) &&
        (Given!="" || Family!="" || Hometown!="");
    [JsonIgnore] public string Full=>string.Join(" ",new[]{Given,Family}.Where(n=>n.Length>0));
}

public sealed partial record SelfDescription
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PersonalNames? PrivateNames {get;init;}
}

public sealed partial record PersonalCareer
{
    public string PersonalLabel(Character owner)=>owner.Id==CharacterId &&
        CurrentDescription.PrivateNames?.Full is {Length:>0} name ? name : owner.Name;
}

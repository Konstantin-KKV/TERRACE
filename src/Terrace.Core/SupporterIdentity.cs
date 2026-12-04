namespace Terrace.Core;

/// <summary>Optional descriptions supplied by the holder. A language, name or residence implies no citizenship or ancestry.</summary>
public sealed record SupporterIdentity(IReadOnlyList<string> Citizenships, IReadOnlyList<string> Ancestries,
    IReadOnlyList<string> Languages, string Appearance)
{
    public const int MaximumEntries = 8;
    public const int MaximumTerm = 60;
    public const int MaximumAppearance = 160;

    public bool IsValid() => ValidTerms(Citizenships) && ValidTerms(Ancestries) && ValidTerms(Languages)
        && Appearance is not null && Appearance.Length <= MaximumAppearance && Appearance == Appearance.Trim()
        && !Appearance.Any(char.IsControl) && (Citizenships.Count + Ancestries.Count + Languages.Count > 0 || Appearance.Length > 0);

    private static bool ValidTerms(IReadOnlyList<string>? terms) => terms is not null && terms.Count <= MaximumEntries
        && terms.All(term => !string.IsNullOrWhiteSpace(term) && term.Length <= MaximumTerm && term == term.Trim() && !term.Any(char.IsControl))
        && terms.Distinct(StringComparer.OrdinalIgnoreCase).Count() == terms.Count;
}

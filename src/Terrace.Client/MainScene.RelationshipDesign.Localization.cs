using System;
using System.Collections.Generic;
using Terrace.Simulation;

public partial class MainScene
{
    /// <summary>
    /// Shell wording for the Relationship Iceberg. Only interface text lives here: subject names, record lines,
    /// claim statements, sources and simulator reasons are player records and are shown as recorded.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> RelationshipText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            // ---- top line ----
            ["subject.lead"] = ("Our standing with", "Отношения с группой"),
            ["subject.hint"] = ("Choose the organization to assess", "Выберите группу для оценки"),

            // ---- tiers: same meanings as RelationshipTierPolicy.Label ----
            ["tier.S"] = ("S · Brotherhood", "S · Братство"),
            ["tier.A"] = ("A · Strong alliance", "A · Крепкий союз"),
            ["tier.B"] = ("B · Sympathy", "B · Симпатия"),
            ["tier.C"] = ("C · Neutrality", "C · Нейтралитет"),
            ["tier.D"] = ("D · Antipathy", "D · Неприязнь"),
            ["tier.E"] = ("E · Active conflict", "E · Открытый конфликт"),
            ["tier.F"] = ("F · Historical hostility", "F · Давняя вражда"),
            ["tier.Unknown"] = ("? · Insufficient information", "? · Недостаточно сведений"),

            // ---- above and below the waterline ----
            ["public.title"] = ("Public record", "Публичные записи"),
            ["private.title"] = ("Below the surface", "Под поверхностью"),
            ["private.scope"] = ("Our group's records", "Записи нашей группы"),
            ["private.tier-reasons"] = ("Basis for the tier", "Основания оценки"),
            ["claims.title"] = ("Claims to check", "Сведения на проверку"),

            // ---- actions ----
            ["action.inquiry"] = ("Make discreet inquiries ({0:0} units)", "Навести справки без огласки ({0:0} ед.)"),
            ["action.meeting"] = ("Hold an open meeting ({0:0} units)", "Провести открытую встречу ({0:0} ед.)"),
            ["action.request"] = ("Open decision · {0}", "Открыть решение · {0}"),
        };

    private string RelationshipUi(string key, params object[] args) => LocalText(RelationshipText, key, args);

    /// <summary>
    /// Localized tier name in the active language, e.g. "B · Sympathy" / "B · Симпатия". Meanings follow
    /// <see cref="RelationshipTierPolicy.Label"/>; use this instead of the policy label wherever a tier is shown.
    /// </summary>
    private string TierName(RelationshipTier tier) => RelationshipUi(tier switch
    {
        RelationshipTier.S => "tier.S",
        RelationshipTier.A => "tier.A",
        RelationshipTier.B => "tier.B",
        RelationshipTier.C => "tier.C",
        RelationshipTier.D => "tier.D",
        RelationshipTier.E => "tier.E",
        RelationshipTier.F => "tier.F",
        _ => "tier.Unknown"
    });

    /// <summary>The short mark for the tier scale: the letter, or "?" when there is not enough to go on.</summary>
    private static string TierMark(RelationshipTier tier) => tier == RelationshipTier.Unknown ? "?" : tier.ToString();
}

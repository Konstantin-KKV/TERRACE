namespace Terrace.Core;

/// <summary>A display reference for the holder's own words. It grants no papers,
/// entry rights, public disclosure, union affiliation or permission to print.</summary>
public sealed record CitizenshipReference(string Entered,CountryId? Country,SymbolRecord? Official);

public static partial class SymbolRegistry
{
    // Match whole country names only. A city, birthplace, language, club,
    // province, federation or a favourite artwork cannot supply citizenship.
    public static CitizenshipReference Citizenship(WorldState world,string entered,DateOnly date)
    {
        var label=entered.Trim();
        var candidates=world.Countries.Values.Where(c=>string.Equals(c.Name,label,StringComparison.OrdinalIgnoreCase))
            .Select(c=>c.Id).ToHashSet();
        foreach(var pack in world.Circuits)
            foreach(var region in pack.Regions)
                if(string.Equals(region.CountryRu,label,StringComparison.OrdinalIgnoreCase))
                    candidates.Add(new CountryId(region.Country));
        switch(label.ToLowerInvariant())
        {
            case "españa": case "espanya": case "espainia": case "spain": case "испания":
                candidates.Add(Spain); break;
            case "belarus": case "беларусь": case "republic of belarus":
            case "республика беларусь": case "рэспубліка беларусь":
                candidates.Add(Belarus); break;
        }
        if(candidates.Count!=1) return new(entered,null,null);
        var country=candidates.Single();
        return new(entered,country,Official(country,date));
    }
}

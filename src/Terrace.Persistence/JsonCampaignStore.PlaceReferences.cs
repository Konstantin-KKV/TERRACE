using Terrace.Core;

namespace Terrace.Persistence;

/// <summary>Safe to show in a recovery notice. Never put user-entered names or paths here.</summary>
public enum CampaignReference { Country, City, Venue, Association, Competition, Residence, PersonalRecord, Symbol }

public sealed partial class JsonCampaignStore
{
    private const string ReferenceKey="Terrace.CampaignReference";
    public static CampaignReference? FailedReference(Exception error) =>
        error.Data[ReferenceKey] is CampaignReference value ? value : null;

    private static InvalidDataException BrokenLink(CampaignReference kind,string reason)
    {
        var error=new InvalidDataException(reason);
        error.Data[ReferenceKey]=kind;
        return error;
    }

    private static void CheckLinks(CampaignReference kind,Action validate)
    {
        try { validate(); }
        catch(InvalidDataException ex)
        {
            ex.Data[ReferenceKey]??=kind;
            throw;
        }
    }

    // Only the edition belonging to the active pack supplies symbols. For
    // example, a sandbox can use an identical country name without acquiring
    // a national emblem. A person's free-form nationality remains their own.
    private static void CheckPlaceSymbols(WorldState world)
    {
        if(world.Circuits.Count==0) return;
        var areas=world.Circuits.SelectMany(c=>c.Regions).ToLookup(r=>new CountryId(r.Country));
        foreach(var item in SymbolRegistry.Plates)
        {
            if(!areas.Contains(item.Country)) continue;
            var regions=areas[item.Country];
            var valid=item.Kind switch
            {
                SymbolKind.Association => regions.Any(r=>r.Association==item.Subject),
                SymbolKind.Regional or SymbolKind.Cultural when item.Country==SymbolRegistry.Spain =>
                    regions.SelectMany(r=>r.Cities.Keys).Any(c=>SymbolRegistry.IbaiArea(new CityId(c))==item.Subject),
                SymbolKind.Regional => regions.Any(r=>r.Id==item.Subject),
                SymbolKind.Club => regions.Any(r=>r.Memberships.Any(m=>m.Club==item.Subject)),
                SymbolKind.Organization => world.Organizations.TryGetValue(new OrganizationId(item.Subject),out var group)
                    && regions.Any(r=>r.Memberships.Any(m=>m.Club==group.ClubId.Value)),
                _ => item.Subject==item.Country.Value
            };
            if(!valid || !world.Countries.ContainsKey(item.Country) || !SymbolRegistry.ReviewOf(item).Matches(item)
                || item.Cut.Length!=SymbolRecord.Width*SymbolRecord.Height || item.Since==default || item.Until<=item.Since)
                throw new InvalidDataException($"Check the country, subject, edition and artwork of {item.Id}.");
        }
    }
}

using System.Text.Json;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

public static class SandboxFactory
{
    // All candidate objects live in a new world, including during validation of the second country.
    public static WorldState Create(SupporterSandbox project, int seed)
    {
        project.Validate();
        var world = CampaignFactory.CreateNewCampaign(seed);
        foreach (var c in project.Countries)
        {
            if (c.Ends.Any(t=>world.Cities.Values.Any(place=>string.Equals(place.Name,t.City,StringComparison.OrdinalIgnoreCase)) ||
                string.Equals(t.City,"Northport",StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("City");
            var country = c.Key("country");
            const string provenance = "fictional";
            var rates = c.Rates();
            var pack = new {
                version = 1, id = $"local-{c.Number}", source = project.Rights,
                countries = new[]{new {id=country, name=c.Name, provenance, simulatedEconomy = new {
                    transport = rates.Transport, materials = rates.Materials,
                    householdIncome = rates.HouseholdIncome, duesRate = rates.DuesRate }}},
                cities = c.Ends.Select(t=>new {id=c.Key("city",t.Number), countryId=country, name=t.City, provenance}),
                venues = c.Ends.Select(t=>new {id=c.Key("ground",t.Number), cityId=c.Key("city",t.Number), name=t.Ground, provenance}),
                clubs = c.Ends.Select(t=>new {id=c.Key("club",t.Number), venueId=c.Key("ground",t.Number), name=t.Club, provenance})
            };
            using var json = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(pack));
            var clubs = FootballContentImporter.Import(world,json);
            foreach (var t in c.Ends)
            {
                Guid Key(string kind) => c.Key(kind,t.Number);
                var club = new ClubId(Key("club"));
                var founder = new CharacterId(Key("founder"));
                var partner = new CharacterId(Key("partner"));
                var group = new Organization(new OrganizationId(Key("group")),t.Group,club,t.Treasury,t.Governance)
                {
                    Locality=t.City, Seat=t.Ground, LeaderId=founder, Provenance=DataProvenance.Fictional
                };
                group.Members.Add(founder,MembershipStatus.Organizer);
                group.Members.Add(partner,MembershipStatus.ActiveMember);
                world.Organizations.Add(group.Id,group);
                world.Characters.Add(founder,new Character(founder,t.Founder,new DateOnly(1992,4,t.Number),club)
                    {Locality=t.City, Skills=[CharacterSkill.Logistics], Provenance=DataProvenance.Fictional});
                world.Characters.Add(partner,new Character(partner,t.Partner,new DateOnly(2002,9,t.Number),club)
                    {Locality=t.City, Skills=[CharacterSkill.CulturalWork], Provenance=DataProvenance.Fictional});
            }
            CampaignSimulator.OpenSandboxLeague(world,c,clubs);
        }
        // The source is supplied by the author. A missing charter does not
        // turn the start of the campaign into a fictional birthday.
        var papers = project.Countries.SelectMany(c => c.Ends.Where(t => t.Charter != null)
            .Select(t => t.Charter!.Paper(c, t))).OrderBy(h => h.Date).ThenBy(h => h.Id.Value);
        world.History.InsertRange(0, papers);
        foreach(var country in project.Countries)
        foreach(var team in country.Ends)
            if(team.Allocation is {} gate) world.History.Add(gate.Paper(country,team));
        world.BindSandbox(project);
        var start=project.Countries.Single(c=>c.Number==project.StartCountry);
        world.SelectOrganization(new OrganizationId(start.Key("group",project.StartEnd)));
        return world;
    }

    public static SupporterSandbox Example() => new(1,"pilot-2026","fictional-local",9001,1,[
        new(9001,"Aldern","Canal League",6,100,[
            new(1,"Gantwick","The Locks","Gantwick Towpath","Lock Four","Lee Fallon","Marie Powell",650,GovernanceKind.Democratic),
            new(2,"Aster","Clay Street","Aster Railway","Wagon End","Ali Flint","Jane Hull",420,GovernanceKind.CollectiveCouncil),
            new(3,"Bram","The Mill","Bram Rovers","Grey Stairs","Robert Hall","John Bell",500,GovernanceKind.SingleLeader),
            new(4,"Smith Quay","North Basin","Quay Works","Far Bank","Lin Croft","Sam Lake",380,GovernanceKind.Democratic)]),
        new(9002,"Soltria","Copa Mar",6,125,[
            new(1,"Puerto Olmo","El Faro","Olmo Unión","Curva Faro","Toni Sol","María Cruz",300,GovernanceKind.CollectiveCouncil),
            new(2,"Río Cobre","El Puente","Cobre Azul","La Orilla","Erika Soler","Julio Gil",520,GovernanceKind.Democratic),
            new(3,"Valdearena","Las Redes","Arena Norte","Fondo Bajo","Inés Roca","Raúl Doval",875,GovernanceKind.Democratic),
            new(4,"Casaluz","El Reloj","Casaluz del Sur","Calle Nueve","Beto Vera","Luz Cruz",400,GovernanceKind.SingleLeader)])
    ]);
}

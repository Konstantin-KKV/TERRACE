using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("Countries","Id")]
    [InlineData("Cities","Id")]
    [InlineData("Venues","Id")]
    [InlineData("Countries","Null")]
    [InlineData("Cities","Null")]
    [InlineData("Venues","Null")]
    [InlineData("Cities","CountryId")]
    [InlineData("Venues","CityId")]
    [InlineData("Countries","Provenance")]
    [InlineData("Cities","Provenance")]
    [InlineData("Venues","Provenance")]
    [InlineData("Countries","Overlap")]
    [InlineData("Cities","Overlap")]
    [InlineData("Venues","Overlap")]
    public void PlaceReference_rejects_an_invalid_unused_location(string section,string field)
    {
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            var world=NorthernCircuitCampaign.Charter(99);
            store.Save(world,path,compress:false);
            var d=JsonNode.Parse(File.ReadAllText(path))!;
            var extra=d[section]![0]!.DeepClone();
            extra["Id"]=Guid.Parse("87ad432e-552d-46de-a31f-000000000001");
            extra["Name"]="Town not used by a club";
            if(field=="Overlap")
                extra["Id"]=d[section=="Cities"?"Venues":"Cities"]![0]!["Id"]!.DeepClone();
            else if(field=="Provenance") extra[field]=777;
            else if(field!="Null") extra[field]=Guid.Empty;
            d[section]!.AsArray().Add(field=="Null"?null:extra);
            var raw=d.ToJsonString();
            File.WriteAllText(path,raw);
            var problem=Assert.Throws<InvalidDataException>(()=>store.Load(path));
            var area=JsonCampaignStore.FailedReference(problem);
            if(field=="Overlap") Assert.NotNull(area);
            else Assert.Equal(section switch
            {
                "Cities"=>CampaignReference.City,
                "Venues"=>CampaignReference.Venue,
                _=>CampaignReference.Country
            },area);
            Assert.Equal(raw,File.ReadAllText(path));
        });
    }

    [Theory]
    [InlineData(CircuitStarts.Belarus)]
    [InlineData(CircuitStarts.Spain)]
    [InlineData(SymbolRegistry.Pilot)]
    public void PlaceReference_private_descriptions_and_workshop_plates_retain_the_correct_context(string key)
    {
        var world=key==SymbolRegistry.Pilot
            ? CircuitStarts.Create(99,false,RegionalCircuitCampaign.CustomsHouseStand)
            : CircuitStarts.CreateCountry(key,99,null);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(world.Organizations[group].Members.Keys.First());
        var sign=SymbolRegistry.Notebook(world,world.CurrentDate).First();
        sim.SetPersonalMark(sign.Id,SymbolContext.Notebook,1);
        var unknown="A family description";
        var words=new SupporterIdentity([unknown],[],[],"");
        sim.SetSupporterIdentity(words);
        var saved=CivicSave(world);
        Assert.Null(SymbolRegistry.Citizenship(saved,unknown,saved.CurrentDate).Official);
        Assert.Equal(unknown,Assert.Single(saved.Career!.Identity!.Citizenships));
        Assert.Equal(sign,saved.Career.PersonalMark(SymbolContext.Notebook,saved.CurrentDate));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(saved,path,compress:false);
            var d=JsonNode.Parse(File.ReadAllText(path))!;
            d["PersonalCareer"]!["SymbolChoices"]![0]!["Plate"]="symbol/missing-edition";
            var damaged=d.ToJsonString();
            File.WriteAllText(path,damaged);
            var problem=Assert.Throws<InvalidDataException>(()=>store.Load(path));
            Assert.Equal(CampaignReference.Symbol,JsonCampaignStore.FailedReference(problem));
            Assert.Equal(damaged,File.ReadAllText(path));
        });
    }
}

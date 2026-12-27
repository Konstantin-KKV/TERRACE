using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CareerOpening.Trainee,false)]
    [InlineData(CareerOpening.Carer,true)]
    [InlineData(CareerOpening.Regular,true)]
    public void Career_application_preserves_a_private_name_and_real_person_behind_a_public_signature(CareerOpening opening,bool share)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var original=world.Characters[Nikita];
        var words=new[]{"English","French"};
        var draft=new CareerApplication(new("Renée","Соколова","Lyon"),new(["France","Brazil"],["A","B"],words,"Blue coat"),
            "Pier",share,CareerAim.Collecting,267,"Salvador","Brazil");
        sim.BeginWithProfile(Nikita,opening,draft);
        words[0]="Other";
        var copy=CivicSave(world);
        var saved=copy.Career!;
        var person=copy.Characters[Nikita];
        Assert.Equal(PersonalCareer.SavingsFor(opening),copy.PersonalBalance(Nikita));
        Assert.Equal(PersonalCareer.OpeningJob(opening),saved.Employment);
        Assert.Equal(original.Id,person.Id);
        Assert.Equal(original.Name,person.Name);
        Assert.Equal(original.BirthDate,person.BirthDate);
        Assert.Equal(original.ClubAffinity,person.ClubAffinity);
        Assert.Equal(original.Locality,person.Locality);
        Assert.Equal("Renée Соколова",saved.PersonalLabel(person));
        Assert.Equal(copy.Characters[Mikhail].Name,saved.PersonalLabel(copy.Characters[Mikhail]));
        Assert.Equal(share?"Pier":person.Name,saved.Signature(person));
        Assert.Equal(["English","French"],saved.Identity!.Languages);
        Assert.Equal("Lyon",saved.CurrentDescription.PrivateNames!.Hometown);
        Assert.Equal(267,saved.PortraitNumber);
        Assert.Equal(CareerAim.Collecting,saved.Aims!.Single().Aim);
        Assert.Empty(saved.Commitments);
        var restored=CampaignSimulator.ForLivePilot(copy);
        var diary=restored.BiographyOf(Nikita);
        Assert.Null(diary[saved.StartedId].Names);
        Assert.Equal(draft.Names,diary[saved.Aims!.Single().Record].Names);
        Assert.Empty(restored.IntroductionOf(Nikita).Languages);
        Assert.Empty(restored.IntroductionOf(Nikita).Interests);
        Assert.DoesNotContain(copy.History,e=>e.Description!=null && e.Description.Contains("Renée"));
        restored.DescribeSelf(saved.CurrentDescription with {PrivateNames=null});
        var revised=CivicSave(copy).Career!;
        Assert.Equal(person.Name,revised.PersonalLabel(person));
        Assert.Equal(draft.Names,revised.Descriptions!.First().Description!.PrivateNames);
    }

    [Fact]
    public void Career_application_fails_before_any_debit_and_an_empty_draft_matches_the_classic_start()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var history=world.History.Count;
        var ledger=world.Transactions.Count;
        var invalid=new CareerApplication[]
        {
            new(Names:new("123","Smith","")),
            new(Identity:new([],[],["A","a"],"")),
            new(Nickname:"",Public:true),
            new(Nickname:"?"),
            new(OriginCountry:" "),
            new(Aim:(CareerAim)999),
            new(Portrait:264)
        };
        foreach(var bad in invalid)
        {
            Assert.Throws<InvalidOperationException>(()=>sim.BeginWithProfile(Nikita,CareerOpening.Regular,bad));
            Assert.Null(world.Career);
            Assert.Equal(history,world.History.Count);
            Assert.Equal(ledger,world.Transactions.Count);
        }
        sim.BeginWithProfile(Nikita,CareerOpening.Regular,new());
        var other=CampaignFactory.CreateNewCampaign(99);
        CampaignSimulator.ForLivePilot(other).BeginPersonalCareer(Nikita);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(other,path);
            var classic=File.ReadAllText(path);
            store.Save(world,path);
            Assert.Equal(classic,File.ReadAllText(path));
        });
    }
}

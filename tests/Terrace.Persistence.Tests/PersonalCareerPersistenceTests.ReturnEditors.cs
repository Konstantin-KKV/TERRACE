using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static void ReaderRule(WorldState world,OrganizationId desk,PolicyPosition choice)
    {
        world.SelectOrganization(desk);
        var group=world.Organizations[desk];
        var leader=group.LeaderId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        foreach (var member in group.Members.Keys)
        {
            CampaignPosition(world,member,choice==PolicyPosition.For ? -65 : 65);
            if(member!=leader) sim.SetRelationship(new(member,leader,70,10,true));
        }
        sim.RaisePolicyQuestion(desk,TerraceMandate.Id);
        sim.CallLeadershipReview(desk);
        Assert.True(sim.NegotiateLeadership(desk,new(leader,choice,null)));
        Assert.Equal(choice,world.Decision(desk)!.SettledPosition);
    }

    private static WorldState TwoReadings(int after=14)
    {
        var world=CivicPilot.Create(56,coast:CoastStart.Suspended);
        var home=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var first=sim.PublishTogether(sim.EditionOffer(home,NorthLetter)!,PressCredit.Separate);
        sim.AdvanceTo(first.On.AddDays(14));
        Assert.Null(sim.CorrespondentOffer(home,NorthLetter));
        sim.AdvanceTo(first.On.AddDays(28));
        var second=sim.PublishTogether(sim.EditionOffer(home,NorthLetter)!,PressCredit.Shared);
        sim.AdvanceTo(second.On.AddDays(after));
        Assert.Equal(first.Home.Editor,second.Home.Editor);
        Assert.Equal(first.Guest.Editor,second.Guest.Editor);
        Assert.True(PressLink.From(world.TwinEditions,world.CurrentDate).Friends);
        return ReopenMotion(world);
    }

    [Theory]
    [InlineData("matching")]
    [InlineData("different")]
    [InlineData("unspecified")]
    public void ReturnEditors_cooperation_uses_the_mandate_in_effect_and_never_grants_a_travel_agreement(string branch)
    {
        var world=TwoReadings();
        var home=world.SelectedOrganizationId!.Value;
        var guest=NorthLetter;
        if(branch!="unspecified")
        {
            ReaderRule(world,home,PolicyPosition.For);
            ReaderRule(world,guest,branch=="matching"? PolicyPosition.For:PolicyPosition.Against);
            world.SelectOrganization(home);
        }
        var sim=CampaignSimulator.ForLivePilot(world);
        Assert.Null(sim.EditionOffer(home,guest));
        var offer=sim.CorrespondentOffer(home,guest);
        Assert.NotNull(offer);
        var proof=Assert.IsType<EditorsReturn>(offer.Return);
        Assert.Equal(branch=="matching"? EditorialAccord.Matching :
            branch=="different"? EditorialAccord.Different:EditorialAccord.Unspecified,proof.Accord);
        Assert.Equal(world.TwinEditions.First().Receipt,proof.Earlier);
        Assert.Equal(branch=="matching",offer.SharedAllowed);
        Assert.Equal(world.CurrentDate.AddDays(3),offer.On);
        var h=world.Organizations[home].Cash;
        var g=world.Organizations[guest].Cash;
        if(!offer.SharedAllowed)
            Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(offer,PressCredit.Shared));
        var before=ReopenMotion(world);
        MotionSlot(before,"call-"+branch);
        var credit=offer.SharedAllowed?PressCredit.Shared:PressCredit.Separate;
        var paid=sim.PublishTogether(offer,credit);
        Assert.Equal(h-35m,world.Organizations[home].Cash);
        Assert.Equal(g-35m,world.Organizations[guest].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(offer,credit));
        Assert.Null(sim.CorrespondentOffer(home,guest));
        var booked=ReopenMotion(world);
        var next=CampaignSimulator.ForLivePilot(booked);
        next.AdvanceTo(paid.On);
        Assert.Equal(ReadingResult.Exchanged,booked.TwinEditions.Last().Result);
        Assert.Equal(offer.SharedAllowed?10:8,next.OrganizationRelationshipBetween(home,guest)!.Trust);
        var record=booked.TwinEditions.Last().Receipt!.Value;
        var line=Assert.Single(next.ViewIceberg(home,guest).BelowSurface,e=>e.Record==record);
        Assert.True(line.Met);
        Assert.Equal(proof.Accord,Assert.IsType<EditorialAccord>(line.WordingValues.Last()));
        Assert.Equal(3,next.ViewIceberg(home,guest).BelowSurface.Count(e=>e.WordingKey=="letters-done"));
        var outside=booked.Organizations.Keys.First(id=>id!=home && id!=guest);
        Assert.DoesNotContain(next.ViewIceberg(outside,guest).BelowSurface,e=>e.Record==record);
        Assert.Equal(CoastAgreement.Frozen,next.PreviewInternationalProgram(home,InternationalProgramKind.VisitAbroad).UnavailableReason);
        Assert.Empty(booked.InternationalPrograms);
        next.AdvanceTo(paid.On.AddDays(14));
        Assert.Null(next.CorrespondentOffer(home,guest));
        next.AdvanceTo(paid.On.AddDays(28));
        Assert.Null(next.CorrespondentOffer(home,guest)!.Return);
        var original=booked.TwinEditions.ToArray();
        next.AdvanceTo(paid.On.AddYears(5));
        var reopened=ReopenMotion(booked);
        Assert.Equal(original,reopened.TwinEditions.Take(original.Length));
        var old=Assert.Single(CampaignSimulator.ForLivePilot(reopened).ViewIceberg(home,guest).BelowSurface,e=>e.Record==record);
        Assert.Equal(proof.Accord,Assert.IsType<EditorialAccord>(old.WordingValues.Last()));
        Console.WriteLine($"EDITORS {branch} {offer.Booked:yyyy-MM-dd} => {offer.On:yyyy-MM-dd} {proof.Accord} {credit}");
    }

    [Fact]
    public void ReturnEditors_keep_personal_contact_and_group_friendship_distinct()
    {
        var w=TwoReadings(13);
        var group=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        Assert.Null(sim.CorrespondentOffer(group,NorthLetter));
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        var valid=sim.CorrespondentOffer(group,NorthLetter)!;
        var first=w.TwinEditions[0];
        var old=w.Transactions.Count;
        sim.SetRelationship(new(first.Guest.Editor,first.Home.Editor,0,0,true));
        Assert.True(PressLink.From(w.TwinEditions,w.CurrentDate).Friends);
        Assert.Null(sim.CorrespondentOffer(group,NorthLetter));
        Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(valid,PressCredit.Separate));
        Assert.Equal(old,w.Transactions.Count);
        sim.SetRelationship(new(first.Guest.Editor,first.Home.Editor,8,6,true));
        var cash=w.Organizations[group].Cash;
        w.Organizations[group]=w.Organizations[group] with {Cash=34.99m};
        var poor=sim.CorrespondentOffer(group,NorthLetter)!;
        Assert.False(poor.CanPay);
        Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(poor,PressCredit.Separate));
        Assert.Equal(old,w.Transactions.Count);
        w.Organizations[group]=w.Organizations[group] with {Cash=cash};
        sim.AdvanceTo(w.CurrentDate.AddDays(11));
        Assert.Null(sim.CorrespondentOffer(group,NorthLetter));
        sim.AdvanceTo(w.CurrentDate.AddDays(3));
        Assert.Null(sim.CorrespondentOffer(group,NorthLetter)!.Return);
    }

    [Fact]
    public void ReturnEditors_require_original_links_no_downgrade_and_a_real_delivery()
    {
        var w=TwoReadings();
        var group=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        var issue=sim.PublishTogether(sim.CorrespondentOffer(group,NorthLetter)!,PressCredit.Separate);
        void Refuse(Action<JsonNode> edit)=>Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,edit,305));
        JsonNode Item(JsonNode j)=>j["TwinEditions"]![2]!;
        Refuse(j=>j["FormatVersion"]=304);
        Refuse(j=>Item(j)["Return"]=null);
        Refuse(j=>Item(j)["Return"]!["Earlier"]!["Value"]=Guid.Empty);
        Refuse(j=>Item(j)["Return"]!["Accord"]=1);
        Refuse(j=>Item(j)["Return"]!["HomeRule"]=Item(j)["Previous"]!.DeepClone());
        Refuse(j=>Item(j)["Credit"]=(int)PressCredit.Shared);
        w.Organizations[group].Members[issue.Home.Editor]=MembershipStatus.InactiveMember;
        sim.AdvanceTo(issue.On);
        var failed=ReopenMotion(w);
        Assert.Equal(ReadingResult.HomeMissed,failed.TwinEditions.Last().Result);
        Assert.True(PressLink.From(failed.TwinEditions,failed.CurrentDate).Friends);
        Assert.Equal(6,sim.OrganizationRelationshipBetween(group,NorthLetter)!.Trust);
    }
}

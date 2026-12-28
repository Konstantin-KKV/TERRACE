using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState CityCorrespondents(StandReply action=StandReply.Accept,bool both=true)
    {
        var (w,a,b,_)=ColumnsWorld(false,both:both);
        var sim=CampaignSimulator.ForLivePilot(w);
        Assert.DoesNotContain(b,sim.EditionPartners(a));
        sim.ReplyToProgramme(Assert.Single(sim.ProgrammeReplies(a,b)));
        var sent=sim.ReplyToProgramme(Assert.Single(sim.ProgrammeReplies(a,b),e=>e.Reply==action)).Latest();
        if (sent.Due!=null) sim.AdvanceTo(sent.Due.Value);
        Assert.DoesNotContain(b,sim.EditionPartners(a));
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        return CivicSave(w);
    }

    [Theory]
    [InlineData(StandReply.Accept,false,false)]
    [InlineData(StandReply.Accept,true,true)]
    [InlineData(StandReply.Mediate,false,true)]
    [InlineData(StandReply.Discuss,true,false)]
    [InlineData(StandReply.Decline,true,false)]
    public void City_reading_needs_two_accounts_or_successful_mediation(StandReply action,bool both,bool allowed)
    {
        var w=CityCorrespondents(action,both);
        var file=w.StandDebates.Single();
        var sim=CampaignSimulator.ForLivePilot(w);
        Assert.Equal(allowed,sim.EditionPartners(file.Owner).Contains(file.Other));
        var option=sim.EditionOffer(file.Owner,file.Other);
        if (!allowed) {Assert.Null(option);return;}
        var source=ColumnLetter.Source(w,file.Owner,file.Other,w.CurrentDate);
        Assert.NotNull(source);
        Assert.Equal(file.Latest().Record,source.Record);
        Assert.Equal(file.Column!.Fixture,source.Fixture);
        var cutoff=file.Latest().On.AddDays(90);
        Assert.Equal(source,ColumnLetter.Source(w,file.Other,file.Owner,cutoff));
        Assert.Null(ColumnLetter.Source(w,file.Other,file.Owner,cutoff.AddDays(1)));
        var pair=FindReading(w,file);
        Assert.False(pair.SharedAllowed);
        Assert.Contains(pair.Home.Editor,file.Latest().People);
        Assert.Contains(pair.Guest.Editor,file.Latest().People);
        Assert.Equal(source,pair.Column);
        Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(pair with {Column=null},PressCredit.Separate));
        Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(pair,PressCredit.Shared));
        SavePriorities(w,action==StandReply.Accept?"derby":"mediated");
        var receipts=w.Transactions.Count;
        var edition=sim.PublishTogether(pair,PressCredit.Separate);
        var copy=CivicSave(w);
        Assert.Equal(receipts+2,copy.Transactions.Count);
        Assert.Equal(source,copy.TwinEditions.Single().Column);
        var live=CampaignSimulator.ForLivePilot(copy);
        live.AdvanceTo(edition.On);
        var printed=CivicSave(copy);
        Assert.Equal(ReadingResult.Exchanged,printed.TwinEditions.Single().Result);
    }

    [Fact]
    public void City_reading_never_borrows_a_source_or_claims_a_missing_signatory_delivered()
    {
        var w=CityCorrespondents();
        var d=Assert.Single(w.StandDebates);
        var pair=FindReading(w,d);
        var sim=CampaignSimulator.ForLivePilot(w);
        var paid=sim.PublishTogether(pair,PressCredit.Separate);
        var column=paid.Column!;
        foreach(var bad in new ColumnLetter?[]{null,column with {Fixture=default},
            column with {Record=d.Meeting},column with {Delivery=d.Latest().Record}})
        {
            var tampered=CivicSave(w);
            tampered.TwinEditions[0]=paid with {Column=bad};
            Assert.Throws<InvalidDataException>(()=>CivicSave(tampered));
        }
        var guest=paid.Guest;
        w.Organizations[guest.Group].Members[guest.Editor]=MembershipStatus.InactiveMember;
        sim.AdvanceTo(paid.On);
        var copy=CivicSave(w);
        var missed=Assert.Single(copy.TwinEditions);
        Assert.Equal(ReadingResult.GuestMissed,missed.Result);
        Assert.DoesNotContain(copy.Relationships,r=>r.From==guest.Editor && r.To==paid.Home.Editor && r.Trust>0);
        Assert.Null(ColumnLetter.Source(copy,d.Owner,d.Other,paid.On.AddDays(90)));
    }

    private static EditionPitch FindReading(WorldState w,StandDebate d)
    {
        var sim=CampaignSimulator.ForLivePilot(w);
        var end=w.CurrentDate.AddDays(75);
        while(w.CurrentDate<end)
        {
            foreach(var owner in new[]{d.Owner,d.Other})
            {
                var other=owner==d.Owner ? d.Other : d.Owner;
                w.SelectOrganization(owner);
                if (sim.EditionOffer(owner,other) is {CanPay:true} option)
                {
                    Console.WriteLine($"CITY ISSUE {w.CurrentDate} -> {option.On} {w.Organizations[owner].Name} {option.HomeName} + {option.GuestName} shared={option.SharedAllowed} cost={option.HomeCost}/{option.GuestCost}");
                    return option;
                }
            }
            w.SelectOrganization(d.Owner);
            sim.AdvanceTo(w.CurrentDate.AddDays(1));
        }
        throw new InvalidOperationException($"No eligible day by {end}. Budgets {w.Organizations[d.Owner].Cash}, {w.Organizations[d.Other].Cash}.");
    }

    [Fact]
    public void City_reading_shared_title_needs_the_same_two_editors_and_both_directions_of_trust()
    {
        var w=CityCorrespondents();
        var d=w.StandDebates.Single();
        var sim=CampaignSimulator.ForLivePilot(w);
        var one=FindReading(w,d);
        var first=sim.PublishTogether(one,PressCredit.Separate);
        sim.AdvanceTo(first.On.AddDays(27));
        Assert.Null(sim.EditionOffer(one.Home.Group,one.Guest.Group));
        sim.AdvanceTo(first.On.AddDays(28));
        var second=FindReading(w,d);
        Assert.True(second.SharedAllowed);
        Assert.Equal(w.TwinEditions.Single().Receipt,second.Column!.Delivery);
        SavePriorities(CivicSave(w),"return");
        var index=w.Relationships.FindIndex(r=>r.From==second.Guest.Editor && r.To==second.Home.Editor);
        var prior=w.Relationships[index];
        w.Relationships[index]=prior with {Trust=-1};
        Assert.False(sim.EditionOffer(second.Home.Group,second.Guest.Group)!.SharedAllowed);
        Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(second,PressCredit.Shared));
        w.Relationships[index]=prior;
        var paid=sim.PublishTogether(second,PressCredit.Shared);
        sim.AdvanceTo(paid.On);
        var again=CivicSave(w);
        var back=CampaignSimulator.ForLivePilot(again);
        var graph=again.Relationships.Single(r=>r.From==prior.From && r.To==prior.To);
        Assert.Equal(prior.Trust+4,graph.Trust);
        Assert.True(PressLink.From(again.TwinEditions,again.CurrentDate).Friends);
        back.AdvanceTo(again.CurrentDate.AddYears(5));
        var old=CivicSave(again);
        Assert.Contains(old.Relationships,r=>r.From==prior.From && r.To==prior.To && r.Trust>0 && r.IsKnown);
        Assert.Equal(paid.Agreement,old.TwinEditions.Last().Agreement);
        var a=old.Organizations[d.Owner].ClubId;
        var b=old.Organizations[d.Other].ClubId;
        var matches=old.Fixtures.Where(f=>f.Date>paid.On && f.Result!=null &&
            (f.HomeClubId==a && f.AwayClubId==b || f.HomeClubId==b && f.AwayClubId==a)).ToList();
        Assert.Contains(matches,f=>f.Result!.Value.HomeGoals!=f.Result.Value.AwayGoals);
        Console.WriteLine($"CITY RETURN {matches.Count} later meetings, trust {prior.Trust} -> {graph.Trust}");
        SavePriorities(old,"friends");
        Assert.Null(CampaignSimulator.ForLivePilot(old).EditionOffer(second.Home.Group,second.Guest.Group));
    }
}

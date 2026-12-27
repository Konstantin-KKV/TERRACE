using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static void PartnerRule(WorldState world,OrganizationId guest,bool neutral)
    {
        world.SelectOrganization(guest);
        var group=world.Organizations[guest];
        var chair=group.LeaderId!.Value;
        var deputy=group.Members.Keys.Single(k=>k!=chair);
        var game=new CampaignSimulator(world);
        foreach (var member in group.Members.Keys) CampaignPosition(world,member,neutral ? -70 : 70);
        game.SetRelationship(new(deputy,chair,64,10,true));
        game.RaisePolicyQuestion(guest,TerraceMandate.Id);
        game.CallLeadershipReview(guest);
        var rule=neutral ? PolicyPosition.For : PolicyPosition.Against;
        Assert.True(game.NegotiateLeadership(guest,new(chair,rule,null)));
        Assert.Equal(rule,world.Decision(guest)!.SettledPosition);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Joint_scope_dated_club_cooperation_survives_different_policies_and_later_rules(bool prior)
    {
        var (world,host,_)=NeutralStand();
        var guest=world.Organizations.Keys.Single(id=>id!=host);
        if (prior) PartnerRule(world,guest,false);
        world.SelectOrganization(host);
        var game=CampaignSimulator.ForLivePilot(world);
        var fixture=game.UpcomingMatchdays(host).First();
        var layout=ChoreographyCatalog.CoordinatedFlags;
        var terms=game.DisplayScope(host,guest,fixture.Id,layout);
        Assert.Equal(new JointDisplayScope(PolicyPosition.For,prior ? PolicyPosition.Against : null,false),terms);
        if (prior) SavePriorities(CivicSave(world),"club");
        var cash=world.Organizations[host].Cash;
        var partnerCash=world.Organizations[guest].Cash;
        var proposal=game.ProposeJointChoreography(host,fixture.Id,layout,guest);
        Assert.Equal(ProposalResponse.Accepted,proposal.Response);
        Assert.Equal(cash-40,world.Organizations[host].Cash);
        Assert.Equal(partnerCash-20,world.Organizations[guest].Cash);
        if (!prior) PartnerRule(world,guest,false);
        world.SelectOrganization(host);
        var restored=CivicSave(world);
        var live=CampaignSimulator.ForLivePilot(restored);
        Assert.Equal(terms,live.DisplayScopeAt(Assert.Single(restored.ChoreographyProposals)));
        Assert.Equal(PolicyPosition.Against,live.DisplayScope(host,guest,fixture.Id,layout).Guest);
        live.AdvanceTo(fixture.Date);
        var saved=CivicSave(restored);
        var result=Assert.Single(saved.Choreographies).Outcome!;
        Assert.NotEmpty(result.OrganizerParticipants);
        Assert.NotEmpty(result.PartnerParticipants);
        Assert.Equal(ChoreographyResult.Complete,result.Result);
        foreach(var side in new[]{(host,guest),(guest,host)})
            Assert.True(saved.OrganizationRelationships.Single(e=>e.From==side.Item1 && e.To==side.Item2).Trust>0);
        Assert.Equal(PolicyPosition.For,saved.Decision(host)!.SettledPosition);
        Assert.Equal(PolicyPosition.Against,saved.Decision(guest)!.SettledPosition);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Joint_scope_neutral_partner_can_decline_a_caption_but_fund_flags(bool neutral)
    {
        var (world,game,design,home)=Hearing();
        ResolveMandate(world,game,false);
        foreach(var motion in new[]{MotifMotion.Submit,MotifMotion.Civic})
            game.HoldMotifVote(game.ProposeMotif(design.Id,1,home.Id,motion)!);
        // Controlled second association on this ground. No changes to shipped rosters.
        var guest=new OrganizationId(world.NextDeterministicGuid());
        var chair=new CharacterId(world.NextDeterministicGuid());
        var deputy=new CharacterId(world.NextDeterministicGuid());
        world.Characters[chair]=new(chair,"Rebeca Aguilar",new(1990,2,7),home.HomeClubId);
        world.Characters[deputy]=new(deputy,"Jaime Pardo",new(1989,10,26),home.HomeClubId);
        world.Organizations[guest]=new(guest,"Peña del Andén",home.HomeClubId,600m,GovernanceKind.Democratic)
        {
            LeaderId=chair,Seat="Andén",Members={[chair]=MembershipStatus.Organizer,[deputy]=MembershipStatus.ActiveMember}
        };
        PartnerRule(world,guest,neutral);
        world.SelectOrganization(PrintGroup);
        var layout=StandDesignCatalog.LayoutIdFor(design.Id,1);
        var terms=game.DisplayScope(PrintGroup,guest,home.Id,layout);
        Assert.True(terms.Appeal);
        Assert.Equal(neutral,terms.GuestDeclinesAppeal);
        if (neutral) SavePriorities(CivicSave(world),"appeal");
        var initial=world.Transactions.Count;
        var reply=game.ProposeJointChoreography(PrintGroup,home.Id,layout,guest);
        if(neutral)
        {
            Assert.Equal(ProposalResponse.Declined,reply.Response);
            Assert.Equal(CampaignSimulator.NeutralDisplayRefusal,reply.DeclineReason);
            Assert.Equal(initial,world.Transactions.Count);
            Assert.Empty(world.Choreographies);
            Assert.Throws<InvalidOperationException>(()=>game.ProposeJointChoreography(PrintGroup,home.Id,layout,guest));
            var copy=CivicSave(world);
            var next=CampaignSimulator.ForLivePilot(copy);
            Assert.Equal(terms,next.DisplayScopeAt(Assert.Single(copy.ChoreographyProposals)));
            var other=next.ProposeJointChoreography(PrintGroup,home.Id,ChoreographyCatalog.CoordinatedFlags,guest);
            Assert.Equal(ProposalResponse.Accepted,other.Response);
            Assert.Equal(initial+2,copy.Transactions.Count);
            Assert.Equal(2,CivicSave(copy).ChoreographyProposals.Count);
        }
        else
        {
            Assert.Equal(ProposalResponse.Accepted,reply.Response);
            Assert.Equal(initial+2,world.Transactions.Count);
            Assert.Equal(guest,Assert.Single(CivicSave(world).Choreographies).Partner!.OrganizationId);
        }
    }
}

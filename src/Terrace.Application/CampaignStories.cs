using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

/// <summary>Playable, fictional handovers through the same scheduler as a new game.</summary>
public static class CampaignStories
{
    public static WorldState Create(int seed,OpeningKind kind)
    {
        WorldState world;
        EventId? source=null;
        switch(kind)
        {
            case OpeningKind.Lock:
            case OpeningKind.FirstSeason:
                var charter=StandCompact.Charters.Values.Single(c=>c.Slot==(kind==OpeningKind.Lock ? 302 : 305));
                world=CircuitStarts.CreateCountry(CircuitStarts.Belarus,seed,charter.Group);
                source=world.ActivityAtStand(charter.Group)!.Evidence;
                break;
            case OpeningKind.Berlin:
                var home=ArchiveLetter.Home.Group;
                world=CircuitStarts.CreateCountry(CircuitStarts.Belarus,seed,home);
                var post=CampaignSimulator.ForLivePilot(world);
                for(int i=0;i<2;i++)
                {
                    var date=post.NextStandEvening(home)!.Date;
                    post.ScheduleCommunityEvent(home,CommunityEventKind.Culture,CommunityEventScale.Local,date,null);
                    post.AdvanceTo(date.AddDays(14));
                    post.PostArchiveLetter(home,post.NextArchiveLetter(home)!);
                    post.ReviewStand(home,StandMotion.Archive);
                }
                if(!post.FoundBranch(home,ArchiveLetter.Site,ArchiveLetter.Curator,BranchAutonomy.SelfGoverning))
                    throw new InvalidOperationException("The Berlin branch was not approved.");
                var branch=world.OverseasRoom()!;
                post.AllocateBranchBudget(home,branch.BranchOrganizationId,35,null);
                world.SelectOrganization(branch.BranchOrganizationId);
                source=branch.FoundingHistoryId;
                break;
            case OpeningKind.Pause:
                world=CampaignFactory.CreateNewCampaign(seed);
                var room=CampaignSimulator.ForLivePilot(world);
                var owner=world.SelectedOrganizationId!.Value;
                var neighbour=new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002"));
                var road=room.UpcomingMatchdays(owner).First(f=>f.AwayClubId==world.Organizations[owner].ClubId);
                room.ConfirmMatchdayPlan(owner,road.Id,MatchdayPlanCatalog.AwayRail);
                room.HoldOpenMeeting(owner,neighbour);
                source=room.ReplyToProgramme(room.ProgrammeReplies(owner,neighbour).Single(r=>r.Reply==StandReply.Invite)).Latest().Record;
                break;
            case OpeningKind.NorthBank:
                world=CampaignFactory.CreateNewCampaign(seed);
                var desk=CampaignSimulator.ForLivePilot(world);
                var group=world.SelectedOrganizationId!.Value;
                var first=desk.UpcomingMatchdays(group).First();
                var stripe=new DesignElement(DesignElementKind.Cards,0,0,1,12,DesignColour.Red,DesignMaterial.Card)
                    { SecondaryColour=DesignColour.White,LayerId=world.NextDeterministicGuid() };
                var print=desk.SaveStandDesign(group,null,"North Bank",StandSurface.LowerId,[stripe]);
                desk.ConfirmChoreography(group,first.Id,StandDesignCatalog.LayoutIdFor(print.Id,1));
                desk.ConfirmMatchdayPlan(group,first.Id,MatchdayPlanCatalog.HomeBanner);
                desk.AdvanceTo(first.Date);
                source=desk.FileEnd(desk.ReviewEnd(group,HeritageGoal.PreserveGate,true)!).Notice;
                break;
            case OpeningKind.Drummers:
                world=CampaignFactory.CreateTwoDivisionCampaign(seed);
                var small=CampaignFactory.TanneryCloseDrummersId;
                world.SelectOrganization(small);
                // Scenario endowment, before any dues or payment. A story evening is
                // affordable, but neither a group rail trip nor a home display is.
                world.Organizations[small]=world.Organizations[small] with { Cash=64m };
                break;
            case OpeningKind.Tidegate:
                world=CampaignFactory.CreateTwoDivisionCampaign(seed);
                world.SelectOrganization(CampaignFactory.TidegateRopeCrewId);
                AddRopeWorkers(world);
                source=world.History.Last().Id;
                break;
            default: throw new ArgumentOutOfRangeException(nameof(kind));
        }
        var opening=CampaignOpening.Take(world,kind,source);
        if(opening.Active==0 || !world.Fixtures.Any(f=>f.Date>opening.Day &&
            (f.HomeClubId==opening.Club || f.AwayClubId==opening.Club)))
            throw new InvalidOperationException("The opening has no roster or future fixtures.");
        world.Opening=opening;
        world.History.Add(opening.Paper());
        return world;
    }

    private static void AddRopeWorkers(WorldState world)
    {
        // Original fictional port roster. The twelve people on leave still exist,
        // with ordinary membership transitions, but stop paying dues and travelling.
        var group=world.Organizations[CampaignFactory.TidegateRopeCrewId];
        (string Name,int Year,CharacterSkill Skill,bool Out)[] workers=[
            ("Valery Senin",1979,CharacterSkill.Finance,true),
            ("Olga Akimova",1993,CharacterSkill.CommunityWork,false),
            ("Anna Krutova",1999,CharacterSkill.Logistics,true),
            ("Lev Gusev",1975,CharacterSkill.Mentorship,true),
            ("Tamara Markina",1968,CharacterSkill.CulturalWork,false),
            ("Anton Klimenko",2001,CharacterSkill.Strategy,false),
            ("Filipp Galkin",1990,CharacterSkill.CulturalWork,true),
            ("Nikolay Kalin",1988,CharacterSkill.Logistics,true),
            ("Dina Panova",1983,CharacterSkill.CommunityWork,true),
            ("Raisa Andreeva",1974,CharacterSkill.Strategy,false),
            ("Yuri Karasev",1998,CharacterSkill.Logistics,false),
            ("Sergey Borin",1982,CharacterSkill.Finance,false),
            ("Galina Rakitina",1992,CharacterSkill.Mentorship,true),
            ("Marta Voronina",2003,CharacterSkill.CulturalWork,false),
            ("Semyon Platov",1996,CharacterSkill.Finance,false),
            ("Sofya Kotova",1994,CharacterSkill.Strategy,true),
            ("Petr Vetrov",1971,CharacterSkill.Logistics,false),
            ("Lidia Shilova",1986,CharacterSkill.Mentorship,false),
            ("Artem Zimin",1995,CharacterSkill.CommunityWork,true),
            ("Vadim Zhilin",2004,CharacterSkill.CulturalWork,true),
            ("Alevtina Titova",1990,CharacterSkill.CommunityWork,false),
            ("Roman Dolin",1987,CharacterSkill.CulturalWork,true),
            ("Oksana Belova",2006,CharacterSkill.Logistics,false),
            ("Ilya Terekhov",1979,CharacterSkill.Mentorship,false),
            ("Nelli Lebedeva",1985,CharacterSkill.Finance,false),
            ("Anatoly Zakharov",1966,CharacterSkill.Strategy,true),
            ("Zhanna Vetkina",1997,CharacterSkill.Logistics,false),
            ("Denis Sergeev",2002,CharacterSkill.CommunityWork,false)
        ];
        var sim=CampaignSimulator.ForLivePilot(world);
        for(int i=0;i<workers.Length;i++)
        {
            var (name,year,skill,leave)=workers[i];
            var id=new CharacterId(Guid.Parse($"7a180000-0000-0241-0000-{i+1:x12}"));
            world.Characters.Add(id,new Character(id,name,new DateOnly(year,1+i*7%12,1+i*11%28),group.ClubId)
                { Provenance=DataProvenance.Fictional,Skills=[skill] });
            group.Members.Add(id,MembershipStatus.RegularMember);
            if(leave) sim.ChangeMembershipStatus(group.Id,id,MembershipStatus.InactiveMember);
        }
    }
}

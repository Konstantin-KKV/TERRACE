using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class PrintResidencyTests
{
    private static WorldState Load(WorldState world,bool reject=false)
    {
        var dir=Directory.CreateTempSubdirectory("terrace-table-");
        try
        {
            var store=new JsonCampaignStore();
            var path=Path.Combine(dir.FullName,"case.json");
            store.Save(world,path,compress:true);
            if (reject)
            {
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
                return world;
            }
            var restored=store.Load(path);
            var copy=Path.Combine(dir.FullName,"restored.json");
            store.Save(restored,copy,compress:true);
            Assert.Equal(File.ReadAllBytes(path),File.ReadAllBytes(copy));
            return restored;
        }
        finally {dir.Delete(recursive:true);}
    }

    private static WorldState Cross(bool travel=true,CoastStart contact=CoastStart.Partnership,int seed=15)
    {
        var world=CivicPilot.Create(seed,coast:contact);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var offer=sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        Assert.Null(sim.PrintStayOffer(group));
        if (travel) sim.ConfirmMatchdayPlan(group,offer.FixtureId,MatchdayPlanCatalog.InternationalRail);
        var date=world.Fixtures.Single(f=>f.Id==offer.FixtureId).Date;
        sim.AdvanceTo(date.AddDays(6));
        Assert.Null(sim.PrintStayOffer(group));
        sim.AdvanceTo(date.AddDays(7));
        return Load(world);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void The_artist_decides_from_two_separate_shared_evenings_not_the_accommodation_payment(int nights)
    {
        var world=Cross();
        var sim=CampaignSimulator.ForLivePilot(world);
        var host=world.SelectedOrganizationId!.Value;
        var initial=world.Organizations[host];
        var guest=PrintResidency.Guest;
        var place=sim.PrintStayOffer(host)!;
        Assert.NotNull(place);
        Assert.Throws<InvalidOperationException>(()=>sim.HostPrintGuest(place with { Crossing=default }));
        var stay=sim.HostPrintGuest(place);
        Assert.Equal(initial.Cash-90,world.Organizations[host].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.HostPrintGuest(place));
        Assert.Equal("Moscow",world.Characters[guest].Locality);
        Assert.Equal((0,1),ResidenceRegister.Read(world).Changes(PrintResidency.Port));
        Assert.Empty(stay.Work(world));
        for (int i=0;i<nights;i++)
        {
            world=Load(world);
            sim=CampaignSimulator.ForLivePilot(world);
            var next=sim.NextSharedEvening(host)!;
            Assert.NotNull(next);
            Assert.Equal(3,next.ExpectedParticipants);
            var booking=sim.ScheduleCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,next.Date,null);
            Assert.Equal(35,booking.Cost);
            Assert.Null(sim.NextSharedEvening(host));
            sim.AdvanceTo(next.Date);
            var dinner=stay.Work(world).Last();
            Assert.Equal(next.EstimatedImpact,dinner.Outcome!.Impact);
            Assert.Contains(guest,dinner.Outcome.Participants);
            Assert.Equal(3,dinner.Outcome.Participants.Count);
            Assert.NotNull(dinner.Outcome.CollectibleId);
            if (i==0)
            {
                var soon=sim.PreviewCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,next.Date.AddDays(2));
                Assert.Equal(2,soon.ExpectedParticipants);
                Assert.Equal(3,next.EstimatedImpact-soon.EstimatedImpact);
            }
        }
        sim.AdvanceTo(stay.ReviewOn().AddDays(-1));
        Assert.Null(world.PrintStay!.Decision);
        world=Load(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(stay.ReviewOn());
        world=Load(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var settled=nights==2;
        Assert.Equal(settled,world.PrintStay!.Settled);
        Assert.Equal(settled ? "Moscow":null,world.Characters[guest].Locality);
        Assert.Equal(PrintResidency.Athletic,world.Characters[guest].ClubAffinity);
        Assert.DoesNotContain(guest,world.Organizations[host].Members.Keys);
        Assert.Contains(guest,world.Organizations[PrintResidency.Assembly].Members.Keys);
        Assert.Equal(settled ? (0,1):(1,1),ResidenceRegister.Read(world).Changes(PrintResidency.Port));
        var end=Assert.Single(world.History,h=>h.Type==(settled ? PrintResidency.Stayed:PrintResidency.Left));
        Assert.Equal(nights+3,end.RelatedEntityIds.Count);
        Assert.Single(world.Transactions,t=>t.Category==PrintResidency.Account);
        Assert.Null(sim.PrintStayOffer(host));
        if (settled)
        {
            var next=sim.NextSharedEvening(host)!;
            sim.ScheduleCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,next.Date,null);
            sim.AdvanceTo(next.Date);
            Assert.Null(sim.NextSharedEvening(host));
            Assert.Equal(3,stay.Work(Load(world)).Length);
        }
        else Assert.Null(sim.NextSharedEvening(host));
    }

    [Fact]
    public void Neither_an_empty_visit_nor_a_short_term_permit_entitles_a_group_to_house_a_guest()
    {
        foreach (var world in new[]{Cross(false),Cross(true,CoastStart.Application)})
        {
            Assert.Null(CampaignSimulator.ForLivePilot(world).PrintStayOffer(world.SelectedOrganizationId!.Value));
            Assert.Null(world.PrintStay);
            Assert.Null(world.Characters[PrintResidency.Guest].Locality);
        }
    }

    [Fact]
    public void A_grant_cannot_be_forged_extended_or_converted_to_early_settlement()
    {
        var world=Cross();
        var run=CampaignSimulator.ForLivePilot(world);
        var host=world.SelectedOrganizationId!.Value;
        var stay=run.HostPrintGuest(run.PrintStayOffer(host)!);
        foreach (var fake in new[]{stay with { Crossing=default },stay with { Settled=true },stay with { Arrival=stay.Arrival.AddDays(1) },
            stay with { Charge=Guid.Empty },stay with { Accord=default }})
        {
            world.PrintStay=fake;
            Load(world,true);
        }
        world.PrintStay=stay;
        run.AdvanceTo(stay.ReviewOn());
        world.History.RemoveAll(h=>h.Type==PrintResidency.Left);
        Load(world,true);
    }
    private static WorldState SettledTable(int seed=15)
    {
        var world=Cross(seed:seed);
        var host=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var stay=sim.HostPrintGuest(sim.PrintStayOffer(host)!);
        for (int i=0;i<2;i++)
        {
            var next=sim.NextSharedEvening(host)!;
            sim.ScheduleCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,next.Date,null);
            sim.AdvanceTo(next.Date);
        }
        sim.AdvanceTo(stay.ReviewOn());
        Assert.Null(sim.NextOpenPrintEvening(host));
        sim.AdvanceTo(new DateOnly(2027,9,1));
        return Load(world);
    }

    private static WorldState Teach(WorldState world)
    {
        var sim=CampaignSimulator.ForLivePilot(world);
        var host=world.SelectedOrganizationId!.Value;
        var before=world.PrintLessons.Count;
        var proposal=sim.NextOpenPrintEvening(host);
        Assert.NotNull(proposal);
        var pupil=proposal.Pupil;
        var cash=world.Organizations[host].Cash;
        Assert.DoesNotContain(CharacterSkill.CulturalWork,world.Characters[pupil].Skills);
        Assert.Equal(4,proposal.Preview.ExpectedParticipants);
        var work=sim.ScheduleCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Open,proposal.Preview.Date,null);
        Assert.Equal(cash-52.5m,world.Organizations[host].Cash);
        Assert.Null(sim.NextOpenPrintEvening(host));
        Assert.Equal(before,world.PrintLessons.Count);
        world=Load(world);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(work.EventDate);
        world=Load(world);
        var lesson=world.PrintLessons.Last();
        Assert.Equal(before+1,world.PrintLessons.Count);
        Assert.Equal(proposal.Teacher,lesson.Teacher);
        Assert.Equal(pupil,lesson.Pupil);
        Assert.Equal(proposal.Captions,lesson.Captions);
        var outcome=world.CommunityEvents.Single(e=>e.Id==work.Id).Outcome!;
        Assert.Equal(proposal.Preview.EstimatedImpact,outcome.Impact);
        Assert.Equal(lesson.Teacher,outcome.Participants[^1]);
        Assert.Equal(pupil,outcome.Participants[^2]);
        Assert.Contains(CharacterSkill.CulturalWork,world.Characters[pupil].Skills);
        Assert.Equal(DepotPlacement.Club,world.Characters[pupil].ClubAffinity);
        Assert.DoesNotContain(pupil,world.Organizations[host].Members.Keys);
        Assert.Contains(world.Relationships,r=>r.From==pupil && r.To==lesson.Teacher && r.Trust>0);
        Assert.Contains(world.Relationships,r=>r.From==lesson.Teacher && r.To==pupil && r.Trust>0);
        return world;
    }

    [Fact]
    public void The_open_edition_requires_real_work_and_the_editor_can_return_without_the_teacher()
    {
        var world=Teach(SettledTable());
        var host=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var lesson=Assert.Single(world.PrintLessons);
        Assert.Null(sim.NextOpenPrintEvening(host));
        var independent=sim.NextSharedEvening(host)!;
        Assert.True(independent.Date.DayNumber-lesson.On.DayNumber>=7);
        var evening=sim.ScheduleCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,independent.Date,null);
        sim.AdvanceTo(evening.EventDate);
        var participants=world.CommunityEvents.Single(e=>e.Id==evening.Id).Outcome!.Participants;
        Assert.Contains(lesson.Pupil,participants);
        Assert.DoesNotContain(lesson.Teacher,participants);
        Assert.Null(sim.NextSharedEvening(host));
        Assert.Equal(lesson,Assert.Single(Load(world).PrintLessons));
    }

    [Fact]
    public void An_ordinary_evening_does_not_award_an_absent_editor_the_skill()
    {
        var world=SettledTable();
        var sim=CampaignSimulator.ForLivePilot(world);
        var host=world.SelectedOrganizationId!.Value;
        var offer=sim.NextOpenPrintEvening(host)!;
        var day=offer.Preview.Date;
        var evening=sim.ScheduleCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        sim.AdvanceTo(day);
        Assert.Equal(35,evening.Cost);
        Assert.DoesNotContain(offer.Pupil,world.CommunityEvents.Single(e=>e.Id==evening.Id).Outcome!.Participants);
        Assert.Empty(Load(world).PrintLessons);
        Assert.DoesNotContain(CharacterSkill.CulturalWork,world.Characters[offer.Pupil].Skills);
        Assert.Null(sim.NextOpenPrintEvening(host));
    }

    [Fact]
    public void Credits_cannot_be_reassigned_backdated_or_detached_from_the_receipt()
    {
        var world=Teach(SettledTable());
        var entry=world.PrintLessons[0];
        foreach (var fake in new[]{entry with { Captions=!entry.Captions },entry with { Session=default },
            entry with { On=entry.On.AddDays(1) },entry with { Teacher=entry.Pupil },entry with { Intake=default }})
        {
            world.PrintLessons[0]=fake;
            Load(world,true);
        }
        world.PrintLessons.Clear();
        Load(world,true);
    }

    [Fact]
    public void A_later_generation_can_credit_a_new_editor_and_preserve_the_original_edition()
    {
        var world=Teach(SettledTable());
        var first=world.PrintLessons[0];
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2047,9,1));
        world=Teach(Load(world));
        Assert.Equal(first,world.PrintLessons[0]);
        Assert.Equal(first.Pupil,world.PrintLessons[1].Teacher);
        Assert.True(world.Characters[world.PrintLessons[1].Pupil].BirthDate>=first.On);
        var second=world.PrintLessons[1];
        Assert.Contains(first.Credit.Value,world.History.Single(h=>h.Id==second.Credit).RelatedEntityIds);
    }

    [Fact]
    public void The_editor_keeps_an_autonomous_membership_and_respects_a_dispute_between_groups()
    {
        var world=Teach(SettledTable());
        var host=world.SelectedOrganizationId!.Value;
        var editor=world.PrintLessons[0].Pupil;
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2047,9,1));
        var owner=Assert.Single(world.Organizations.Values.Where(o=>o.Members.ContainsKey(editor)));
        Assert.NotEqual(host,owner.Id);
        Assert.NotNull(sim.NextOpenPrintEvening(host));
        var role=owner.Members[editor];
        world.OrganizationRelationships.RemoveAll(r=>r.From==host && r.To==owner.Id);
        world.OrganizationRelationships.Add(new OrganizationRelationship(host,owner.Id,-10,0,0));
        Assert.Null(sim.NextOpenPrintEvening(host));
        Assert.Equal(role,owner.Members[editor]);
        Assert.DoesNotContain(editor,world.Organizations[host].Members.Keys);
        Assert.Single(world.PrintLessons);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(99)]
    public void Paid_open_editions_leave_a_connected_record_after_a_century(int seed)
    {
        var world=SettledTable(seed);
        var host=world.SelectedOrganizationId!.Value;
        var initial=world.PrintStay!;
        var start=new DateOnly(2026,9,1);
        var folder=Directory.CreateTempSubdirectory("terrace-pressline-");
        try
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var saved=new JsonCampaignStore();
            var path=Path.Combine(folder.FullName,"press.json");
            var earlier=new List<PrintLesson>();
            var sim=CampaignSimulator.ForLivePilot(world);
            for (var year=1;year<=100;year++)
            {
                sim.AdvanceTo(start.AddYears(year));
                if (year%20==1 && sim.NextOpenPrintEvening(host) is { } open &&
                    open.Preview.Funding[0].UnavailableReason==null)
                {
                    sim.ScheduleCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Open,open.Preview.Date,null);
                    sim.AdvanceTo(open.Preview.Date);
                }
                if (year is not (1 or 5 or 10 or 25 or 50 or 100)) continue;
                var step=clock.Elapsed.TotalMilliseconds;
                saved.Save(world,path,compress:true);
                var people=world.Characters.Count;
                var entries=world.History.Count;
                var credits=world.PrintLessons.ToArray();
                var bytes=new FileInfo(path).Length;
                world=saved.Load(path);
                Assert.Equal(initial,world.PrintStay);
                Assert.Equal((0,1),ResidenceRegister.Read(world).Changes(PrintResidency.Port));
                Assert.Equal(entries,world.History.Count);
                Assert.Equal(people,world.Characters.Count);
                Assert.Equal(credits,world.PrintLessons);
                Assert.Equal(earlier,world.PrintLessons.Take(earlier.Count));
                earlier=world.PrintLessons.ToList();
                Assert.Equal(earlier.Count,world.History.Count(h=>h.Type==PrintLesson.Type));
                Assert.Equal(earlier.Count,world.CommunityEvents.Count(e=>e.OrganizationId==host && e.Scale==CommunityEventScale.Open));
                Assert.Equal(earlier.Count,earlier.Select(e=>e.Pupil).Distinct().Count());
                Assert.Equal(PrintResidency.Athletic,world.Characters[PrintResidency.Guest].ClubAffinity);
                Assert.All(earlier,e=>Assert.Equal(DepotPlacement.Club,world.Characters[e.Pupil].ClubAffinity));
                var variants=string.Concat(earlier.Select(e=>e.Captions?'C':'L'));
                Console.WriteLine(FormattableString.Invariant($"PRESSLINE seed={seed} y={year} people={people} groups={world.Organizations.Count} entries={entries} editions={variants} bytes={bytes} ms={step:F2}"));
                sim=CampaignSimulator.ForLivePilot(world);
                clock.Restart();
            }
            Assert.InRange(earlier.Count,2,5);
            Assert.All(initial.Work(world),e=>Assert.True(world.Characters[PrintResidency.Guest].Age(e.EventDate)<65));
            Assert.False(initial.CanHelp(world,world.CurrentDate,new[]{world.Organizations[host].LeaderId!.Value}));
            Assert.Contains(world.History,h=>h.Id==initial.Decision);
            Assert.Contains(world.History,h=>h.Id==earlier.First().Credit);
        }
        finally {folder.Delete(recursive:true);}
    }

    [Fact]
    public void The_archive_survives_even_if_the_group_never_funds_another_edition()
    {
        var world=Teach(SettledTable());
        var first=Assert.Single(world.PrintLessons);
        var host=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2077,9,1));
        world=Load(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.True(world.Characters[first.Pupil].Age(world.CurrentDate)>=65);
        Assert.Null(sim.NextOpenPrintEvening(host));
        Assert.Null(sim.NextSharedEvening(host));
        Assert.Equal(first,Assert.Single(world.PrintLessons));
        Assert.Contains(world.History,h=>h.Id==first.Credit);
        Assert.Single(world.CommunityEvents.Where(e=>e.OrganizationId==host && e.Scale==CommunityEventScale.Open));
    }

    [Theory]
    [InlineData(15,true)]
    [InlineData(99,false)]
    public void An_additional_affiliation_only_blocks_the_editor_who_chose_it(int seed,bool captions)
    {
        var world=Teach(SettledTable(seed));
        var host=world.SelectedOrganizationId!.Value;
        var pupil=Assert.Single(world.PrintLessons);
        Assert.Equal(captions,pupil.Captions);
        var sim=CampaignSimulator.ForLivePilot(world);
        var date=sim.NextSharedEvening(host)!.Date;
        var other=world.Clubs.Keys.First(k=>k!=DepotPlacement.Club && k!=PrintResidency.Athletic);
        // Calendar collision only. No ticket, attendance or outcome is injected.
        world.Fixtures.Add(new Fixture(new FixtureId(world.NextDeterministicGuid()),other,PrintResidency.Athletic,date));
        var preview=sim.PreviewCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,date);
        Assert.Equal(captions ? 2 : 3,preview.ExpectedParticipants);
        Assert.Equal(captions,sim.NextSharedEvening(host)!.Date>date);
        Assert.Equal(DepotPlacement.Club,world.Characters[pupil.Pupil].ClubAffinity);
    }

    [Fact]
    public void A_returning_editor_already_on_the_host_roll_takes_only_one_seat()
    {
        var world=Teach(SettledTable());
        var host=world.SelectedOrganizationId!.Value;
        var pupil=Assert.Single(world.PrintLessons).Pupil;
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2047,9,1));
        // Compare the same editor in the host's roster with the visiting case.
        foreach (var group in world.Organizations.Values) group.Members.Remove(pupil);
        world.Organizations[host].Members.Add(pupil,MembershipStatus.RegularMember);
        var proposal=sim.NextOpenPrintEvening(host)!;
        Assert.Equal(4,proposal.Preview.ExpectedParticipants);
        sim.ScheduleCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Open,proposal.Preview.Date,null);
        sim.AdvanceTo(proposal.Preview.Date);
        var edition=world.CommunityEvents.Single(e=>e.Id==world.PrintLessons.Last().Session);
        Assert.Equal(4,edition.Outcome!.Participants.Distinct().Count());
        Assert.Equal(pupil,edition.Outcome.Participants[^1]);
    }
}

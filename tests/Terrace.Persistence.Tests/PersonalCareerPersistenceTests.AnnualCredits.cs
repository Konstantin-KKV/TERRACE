using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Annual_credits_a_designer_and_coauthor_only_on_the_original_performed_revision()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        var artist = sim.CareerChoices().Single(c => c.Name == "Yuri Gromov").Id;
        sim.BeginPersonalCareer(artist);
        var terms = sim.DesignOffer(false,true)!;
        var job = sim.AnswerDesignOffer(terms,true);
        var motif = new ArtCut("White band",10,DesignColour.Red,DesignColour.White,
            ArtMotif.Band,DesignMaterial.Paper,0);
        sim.SubmitArtwork(job.Brief,sim.PreviewArtwork(motif).Study!,true);
        var design = Assert.Single(world.StandDesigns);
        Assert.Empty(SupporterYearbook.ForCareer(world,artist).Contributions(2026));
        sim.SetPersonalMode(false);
        world.SelectOrganization(terms.Client);
        sim.ConfirmChoreography(terms.Client,terms.Fixture,StandDesignCatalog.LayoutIdFor(design.Id,1));
        sim.SetPersonalMode(true);
        var date = world.Fixtures.Single(f => f.Id == terms.Fixture).Date;
        sim.AdvanceTo(date);
        var played = Assert.Single(world.Choreographies);
        Assert.Equal(ChoreographyResult.Complete,played.Outcome!.Result);
        var year = SupporterYearbook.ForCareer(world,artist);
        var proof = Assert.Single(year.Contributions(2026));
        Assert.Equal(AnnualRole.Artwork,proof.Role);
        Assert.Equal(terms.Contributor,Assert.Single(proof.Partners));
        Assert.Equal(played.Outcome.HistoryId,proof.Display);
        Assert.Null(proof.Award);
        Assert.Equal(1,year.Review(2026).Projects);
        Assert.Equal(1,year.Review(2026).ClubProjects);
        var entrant = Assert.Single(year.Edition(2026,HonoursScope.National).Where(n => n.Category == Distinction.SmallCrew));
        Assert.Null(entrant.Contributor);
        Assert.False(entrant.Awarded);
        Assert.Equal(played.Outcome.Quality,entrant.Merit);
        Assert.Equal(played.MinimumParticipants,Assert.Single(entrant.Evidence).Crew);
        sim.AdvanceTo(new DateOnly(2027,1,1));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            var annual = SupporterYearbook.ForCareer(active,artist);
            Assert.Empty(annual.Contributions(2027));
            var award = Assert.Single(annual.Contributions(2026));
            Assert.Equal(HonoursScope.National,award.Award);
            Assert.Equal(job.Brief,award.Source);
            var helper = terms.Contributor!.Value;
            var resumed = CampaignSimulator.ForLivePilot(active);
            resumed.SetPersonalMode(false);
            active.SelectOrganization(terms.Client);
            var review = SupporterYearbook.ForGroup(active,terms.Client);
            Assert.Empty(review.Contributions(2026));
            var credits = review.Edition(2026,HonoursScope.Members).Where(n => n.Category == Distinction.Creator).ToArray();
            Assert.Equal(2,credits.Length);
            Assert.All(credits,n => Assert.True(n.Awarded));
            Assert.Contains(credits,n => n.Contributor == artist);
            Assert.Contains(credits,n => n.Contributor == helper);
            Assert.DoesNotContain(credits,n => n.Contributor == terms.Reviewer);
            active.Characters[helper] = active.Characters[helper] with { Provenance = DataProvenance.Verified };
            Assert.DoesNotContain(SupporterYearbook.ForGroup(active,terms.Client).Edition(2026,HonoursScope.Members),
                n => n.Contributor == helper);
            resumed.SetPersonalMode(true);
            Assert.Empty(SupporterYearbook.ForCareer(active,artist).Contributions(2026));
        });
    }

    [Fact]
    public void Annual_private_cup_credit_needs_a_ranked_finish_and_both_teammates()
    {
        var (world,sim,entry) = EnterCup(99);
        sim.AdvanceTo(entry.Day);
        Assert.Empty(SupporterYearbook.ForCareer(world,Nikita).Contributions(2026));
        var place = sim.RegisterForCourt(sim.CourtCalendar().Single(s => s.Slot.Class == CourtClass.CupPlaces));
        sim.AdvanceTo(place.Day);
        var record = world.Career!.Sport![^1];
        var credit = Assert.Single(SupporterYearbook.ForCareer(world,Nikita).Contributions(2026));
        Assert.Equal(AnnualRole.Cup,credit.Role);
        Assert.Equal(record.Record,credit.Source);
        Assert.Equal(record.Round!.Place,credit.Place);
        var starters = world.Career.Sport.Single(g => g.Reservation == entry.Reservation).Round!.Partners;
        var finishers = new[]{record.Round.Partners.First,record.Round.Partners.Second};
        Assert.Equal(finishers,credit.Partners);
        var earlier = new[]{starters.First,starters.Second}.Except(finishers).ToArray();
        Assert.NotEmpty(earlier);
        Assert.Equal(earlier,credit.Qualifiers);
        sim.SetPersonalMode(false);
        var book = SupporterYearbook.ForGroup(world,world.SelectedOrganizationId!.Value);
        Assert.Empty(book.Contributions(2026));
        Assert.DoesNotContain(book.Edition(2026,HonoursScope.Members),n => n.Contributor == Nikita);
    }

    [Fact]
    public void Annual_volunteering_is_an_attended_shift_in_the_supporters_own_book()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var shift = sim.RegisterForCourt(ShiftOn(sim,7));
        Assert.Empty(SupporterYearbook.ForCareer(world,Nikita).Contributions(2026));
        sim.AdvanceTo(shift.Day);
        var credit = Assert.Single(SupporterYearbook.ForCareer(world,Nikita).Contributions(2026));
        Assert.Equal(AnnualRole.Organizer,credit.Role);
        Assert.Equal(shift.Shift!.Volunteers.People(),credit.Partners);
        Assert.Equal(world.Career!.Sport![0].Record,credit.Source);
    }

    [Fact]
    public void Annual_donation_is_private_and_needs_both_sides_of_the_handover()
    {
        var (world,sim,ticket,group) = MemberTicket();
        Assert.Empty(SupporterYearbook.ForCareer(world,ticket.FirstOwner).Contributions(2026));
        var gift = sim.DonateTicket(ticket.Id,group);
        var credit = Assert.Single(SupporterYearbook.ForCareer(world,ticket.FirstOwner).Contributions(2026));
        Assert.Equal(AnnualRole.Donor,credit.Role);
        Assert.Equal(gift.Receipt,credit.Source);
        sim.SetPersonalMode(false);
        var annual = SupporterYearbook.ForGroup(world,group);
        Assert.Empty(annual.Contributions(2026));
        Assert.DoesNotContain(annual.Scopes.SelectMany(s => annual.Edition(2026,s)),n =>
            n.Evidence.Any(p => p.Source == gift.Receipt || p.Source == gift.Accession));
        sim.SetPersonalMode(true);
        int row = world.History.FindIndex(h => h.Id == gift.Accession);
        world.History[row] = world.History[row] with { RestrictedTo = null };
        Assert.Empty(SupporterYearbook.ForCareer(world,ticket.FirstOwner).Contributions(2026));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Annual_exchange_only_credits_the_actual_delegation(bool travel)
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var visit = sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad,PilotWorldGeography.NorthportAssembly);
        var day = world.Fixtures.Single(f => f.Id == visit.FixtureId).Date;
        if (travel) sim.ConfirmMatchdayPlan(group,visit.FixtureId,MatchdayPlanCatalog.InternationalRail);
        sim.AdvanceTo(day);
        var book = SupporterYearbook.ForGroup(world,group);
        var rows = book.Edition(day.Year,HonoursScope.National).Where(n => n.Category == Distinction.Exchange).ToList();
        if (!travel) { Assert.Empty(rows); return; }
        var nomination = Assert.Single(rows);
        Assert.Equal(group,nomination.Group);
        Assert.Equal(world.InternationalPrograms[0].Outcome!.HistoryId,Assert.Single(nomination.Evidence).Source);
        Assert.All(book.Edition(day.Year,HonoursScope.International),n => Assert.False(n.Awarded));
    }

    [Fact]
    public void Annual_revival_has_a_public_founder_and_only_one_new_performance()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var sim = new CampaignSimulator(world,recurringPilotSeasons:true,boundRecurringAgenda:true);
        var pair = sim.UpcomingMatchdays(group).Take(2).ToArray();
        foreach (var f in pair)
        {
            sim.ConfirmMatchdayPlan(group,f.Id,f == pair[0] ? MatchdayPlanCatalog.HomeBanner : MatchdayPlanCatalog.AwayRail);
            sim.PrepareChant(group,f.Id,ChantCatalog.NorthBankPulse);
        }
        sim.AdvanceTo(new DateOnly(2029,7,1));
        var back = sim.UpcomingMatchdays(group).First(f => f.HomeClubId == world.Organizations[group].ClubId);
        sim.ConfirmMatchdayPlan(group,back.Id,MatchdayPlanCatalog.HomeBanner);
        sim.PrepareChant(group,back.Id,ChantCatalog.NorthBankPulse);
        sim.AdvanceTo(back.Date);
        var year = SupporterYearbook.ForGroup(world,group);
        var revival = Assert.Single(year.Edition(2029,HonoursScope.National).Where(n => n.Category == Distinction.Revival));
        Assert.Equal(pair[1].Date,Assert.Single(revival.Evidence).Established);
        Assert.Equal(1,year.Review(2029).Projects);
        Assert.Equal(1,year.Review(2029).ClubProjects);
        var row = world.History.FindIndex(h => h.Type == "ChantTraditionEstablished");
        world.History[row] = world.History[row] with { RestrictedTo = [group] };
        Assert.DoesNotContain(SupporterYearbook.ForGroup(world,group).Edition(2029,HonoursScope.Local),
            n => n.Category == Distinction.Revival);
    }

    [Fact]
    public void Annual_compares_the_historical_design_quality_of_small_and_large_groups_on_the_same_budget_of_hands()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var small = world.SelectedOrganizationId!.Value;
        var club = world.Organizations[small].ClubId;
        var larger = world.Organizations.Values.First(c => c.ClubId == club && c.Id != small);
        foreach (var id in world.Characters.Values.Where(c => c.ClubAffinity == club &&
                     !world.Organizations.Values.Any(g => g.Members.ContainsKey(c.Id))).Take(2).Select(c => c.Id))
            larger.Members.Add(id,MembershipStatus.RegularMember);
        Assert.True(larger.Members.Count > world.Organizations[small].Members.Count);
        var game = sim.UpcomingMatchdays(small).First();
        foreach (var group in new[] { small,larger.Id })
        {
            world.SelectOrganization(group);
            var layer = new DesignElement(DesignElementKind.Cards,0,0,2,6,DesignColour.Red,
                group == small ? DesignMaterial.Foil : DesignMaterial.Paper);
            var design = sim.SaveStandDesign(group,null,"Red strip",StandSurface.LowerId,[layer]);
            sim.ConfirmChoreography(group,game.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        }
        sim.AdvanceTo(new DateOnly(2027,1,1));
        var year = SupporterYearbook.ForGroup(world,larger.Id);
        var entries = year.Edition(2026,HonoursScope.National).Where(n => n.Category == Distinction.SmallCrew).ToList();
        Assert.Equal(2,entries.Count);
        Assert.Equal(small,Assert.Single(entries.Where(n => n.Awarded)).Group);
        Assert.Equal(larger.Id,Assert.Single(entries.Where(n => !n.Awarded)).Group);
        Assert.True(entries[0].Merit > entries[1].Merit);
        Assert.Equal(entries[0].Evidence[0].Crew,entries[1].Evidence[0].Crew);
        Assert.Equal(2,year.Review(2026).ClubProjects);
        Assert.Equal(1,year.Review(2026).Projects);
    }
}

using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("papers")]
    [InlineData("private")]
    [InlineData("permit")]
    [InlineData("room")]
    [InlineData("no-trip")]
    public void CoastMove_a_paid_exchange_opens_a_print_table_but_never_assigns_citizenship(string route)
    {
        var (w,game)=PassageStart(route=="permit"?CoastStart.Application:CoastStart.Partnership);
        var who=w.Career!.CharacterId;
        var owner=w.SelectedOrganizationId!.Value;
        var host=PrintResidency.Assembly;
        var sim=CampaignSimulator.ForLivePilot(w);
        var card=new SupporterIdentity(["Serrandia","Лорвенн"],["Old port","Old town"],["English","Русский"],"");
        if (route=="papers")
        {
            sim.DescribeSelf(SelfDescription.Blank with {Birthplace="Mostar"});
            sim.SetSupporterIdentity(card);
            sim.KeepPrivateParticulars(true);
        }
        if (route!="no-trip") sim.BookPersonalTrip(game.Id,PersonalTravel.AwayRail);
        sim.AdvanceTo(new DateOnly(2026,8,5));
        sim.SignLease(route=="room"?LivingArrangement.NearWork:LivingArrangement.SharedRoom);
        Assert.Null(sim.PreviewHouseholdMove());
        sim.AdvanceTo(new DateOnly(2026,8,12));
        var world=AddressReload(w);
        var run=CampaignSimulator.ForLivePilot(world);
        Assert.Empty(run.LocalHosts("Northport"));
        var offer=run.PreviewHouseholdMove();
        if (route is "no-trip" or "room" or "permit")
        {
            Assert.Null(offer);
            Assert.Null(world.Career!.Moves);
            SavePriorities(world,"stay-"+route);
            return;
        }
        Assert.NotNull(offer);
        var trip=Assert.Single(world.Career!.Trips);
        Assert.Equal(trip.OutcomeId,offer.Reason);
        Assert.Equal(46m,offer.Price);
        var club=world.PrimaryClub(who);
        var cash=world.PersonalBalance(who);
        var funds=world.Organizations[owner].Cash;
        var hours=run.PersonalFreeHours(world.CurrentDate);
        Assert.Throws<InvalidOperationException>(()=>run.MoveHousehold(offer with {Price=0}));
        SavePriorities(world,"cross-"+route);
        var moved=run.MoveHousehold(offer);
        Assert.Equal(cash-46,world.PersonalBalance(who));
        Assert.Equal(funds,world.Organizations[owner].Cash);
        Assert.Equal(hours-4,run.PersonalFreeHours(world.CurrentDate));
        Assert.Null(run.HistoryTextFor(moved.Record,owner));
        Assert.Null(run.HistoryTextFor(moved.Record,host));
        Assert.Equal((1,0),ResidenceRegister.Read(world).Changes(PrintResidency.Port));
        Assert.Equal(club,world.PrimaryClub(who));
        Assert.Equal("Northport",world.Characters[who].Locality);
        Assert.Empty(run.IntroductionOf(who).Citizenships);
        Assert.Equal(host,Assert.Single(run.LocalHosts("Northport")).Id);
        Assert.Equal(CityBlock.WrongCity,run.PreviewCitySession(owner,CityActivity.PrintTable,world.CurrentDate).Block);
        Assert.Equal(CityBlock.WrongCity,run.PreviewCitySession(host,CityActivity.Training,world.CurrentDate).Block);
        var local=run.CityCalendar(host,14).First(c=>c.Block==null);
        Assert.Equal(CityActivity.PrintTable,local.Activity);
        run.AdvanceTo(local.Day);
        var session=run.PreviewCitySession(host,CityActivity.PrintTable,local.Day);
        Assert.Null(session.Block);
        Assert.Throws<InvalidOperationException>(()=>run.DoCareerChoice(CareerCommitmentKind.MeetSupporter,host,session.Host));
        SavePriorities(world,"desk-"+route);
        var work=run.AttendCitySession(session);
        Assert.Equal("Northport",work.City);
        var tie=world.Relationships.Single(e=>e.From==who && e.To==work.Host);
        Assert.True(tie.IsKnown);
        Assert.True(tie.Trust>0);
        if (route=="papers")
        {
            Assert.Equal("Mostar",world.Career.CurrentDescription.Birthplace);
            Assert.Equal(card.Citizenships,world.Career.Identity!.Citizenships);
            Assert.Equal(card.Ancestries,world.Career.Identity.Ancestries);
            Assert.Equal(card.Languages,world.Career.Identity.Languages);
            run.SetSupporterIdentity(card with {Citizenships=["Лорвенн"]});
        }
        else Assert.Null(world.Career.Identity);
        var copy=AddressReload(world);
        var play=CampaignSimulator.ForLivePilot(copy);
        var end=copy.Career!.Leases!.Single().End;
        play.AdvanceTo(end);
        Assert.Null(play.PreviewHouseholdMove());
        play.DoPersonalActivity(PersonalActionKind.Family);
        play.AdvanceTo(end.AddDays(1));
        var back=play.PreviewHouseholdMove();
        Assert.NotNull(back);
        SavePriorities(copy,"back-"+route);
        var returned=play.MoveHousehold(back);
        Assert.Equal(moved.Record,returned.Previous);
        Assert.Null(play.PreviewHouseholdMove());
        Assert.Empty(play.LocalHosts("Northport"));
        Assert.Equal((1,1),ResidenceRegister.Read(copy).Changes(PrintResidency.Port));
        Assert.Equal(club,copy.PrimaryClub(who));
        Assert.Equal(tie.Trust,copy.Relationships.Single(e=>e.From==who && e.To==work.Host).Trust);
        Assert.Equal("Moscow",copy.Characters[who].Locality);
        play.AdvanceTo(new DateOnly(2031,12,30));
        var last=AddressReload(copy);
        var later=CampaignSimulator.ForLivePilot(last);
        var pages=later.BiographyOf(who);
        Assert.Equal("Moscow",pages[last.Career!.StartedId].Residence);
        Assert.Equal("Northport",pages[moved.Record].Residence);
        Assert.Equal("Moscow",pages[returned.Record].Residence);
        Assert.Equal(work.Receipt,Assert.Single(last.Career.CityVisits!).Receipt);
        Assert.Null(later.PrivateProfileAt(Mikhail,pages[moved.Record]));
        if (route=="papers")
        {
            Assert.Equal("Mostar",last.Career.CurrentDescription.Birthplace);
            Assert.Equal(card.Languages,last.Career.Identity!.Languages);
            Assert.Equal(card.Ancestries,last.Career.Identity.Ancestries);
            foreach (var address in new[]{moved.Record,returned.Record})
            {
                var history=later.PrivateProfileAt(who,pages[address])!.Legal!.Particulars!;
                Assert.Equal(card.Ancestries,history.Ancestries);
            }
            Assert.Equal(card.Citizenships,later.PrivateProfileAt(who,pages[moved.Record])!.Legal!.Particulars!.Citizenships);
            Assert.Equal(["Лорвенн"],later.PrivateProfileAt(who,pages[returned.Record])!.Legal!.Particulars!.Citizenships);
        }
        else Assert.Null(last.Career.Identity);
        SavePriorities(last,"after-"+route);
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(last,j=>j["FormatVersion"]=294,295));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(last,j=>j["PersonalCareer"]!["Moves"]![0]!["Reason"]!["Value"]=trip.BookedId.Value,295));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(last,j=>j["PersonalCareer"]!["Moves"]![1]!["To"]!["Value"]=PrintResidency.Port.Value,295));
    }
}

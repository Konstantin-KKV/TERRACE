using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState PrintCalendar(ProgrammeTheme type)
    {
        if (type is ProgrammeTheme.Break or ProgrammeTheme.Opening)
        {
            var (serbia,live,_) = QuaySociety(personal:false);
            if (type == ProgrammeTheme.Break) live.AdvanceTo(new DateOnly(2026,12,20));
            return CivicSave(serbia);
        }
        if (type == ProgrammeTheme.DoubleRound)
        {
            var entry = CircuitStarts.FindStarts(CircuitStarts.CountryOptions(CircuitStarts.NorthernIreland),"Belfast").First();
            var belfast = CircuitStarts.CreateCountry(CircuitStarts.NorthernIreland,99,entry.Group);
            CampaignSimulator.ForLivePilot(belfast).AdvanceTo(new DateOnly(2026,10,14));
            return CivicSave(belfast);
        }
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        if (type == ProgrammeTheme.International)
            sim.ArrangeInternationalProgram(owner,InternationalProgramKind.NationalMatch);
        else
        {
            var last = sim.UpcomingMatchdays(owner).Max(f => f.Date);
            sim.AdvanceTo(last.AddDays(1));
        }
        return CivicSave(world);
    }

    [Theory]
    [InlineData(ProgrammeTheme.Opening,5,3)]
    [InlineData(ProgrammeTheme.DoubleRound,11,3)]
    [InlineData(ProgrammeTheme.Break,4,4)]
    [InlineData(ProgrammeTheme.International,9,5)]
    [InlineData(ProgrammeTheme.Review,8,6)]
    public void SeasonSheet_follows_the_actual_local_dates_and_spends_only_after_signing(ProgrammeTheme theme,
        int extra, int stories)
    {
        var world=PrintCalendar(theme);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var baseTerms=Assert.IsType<PreparedMeeting>(sim.FindPreparedMeeting(owner,CommunityEventKind.Culture,
            CommunityEventScale.Local,world.CurrentDate.AddDays(4),null));
        var comparison=CivicSave(world);
        var ordinary=CampaignSimulator.ForLivePilot(comparison);
        var regular=ordinary.BookPreparedMeeting(baseTerms);
        ordinary.AdvanceTo(regular.EventDate);
        var standard=comparison.CommunityEvents.Single(e=>e.Id==regular.Id).Outcome!;
        var before=(world.IdentifierSequence,world.History.Count,Debits:world.Transactions.Count);
        var quote=Assert.IsType<PreparedMeeting>(sim.WithSeasonSheet(baseTerms));
        var supplement=Assert.IsType<SeasonSheet>(quote.First.Supplement);
        Assert.Equal(theme,supplement.Theme);
        Assert.Equal(extra,baseTerms.OrdinaryAfter-quote.OrdinaryAfter);
        Assert.Equal(stories,supplement.Stories());
        Assert.Equal(baseTerms.First.Worker,quote.First.Worker);
        var changed=quote with { First=quote.First with { Supplement=supplement with { First=default } } };
        Assert.Throws<InvalidOperationException>(()=>sim.BookPreparedMeeting(changed));
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
        SavePriorities(world,theme.ToString());
        var paid=sim.BookPreparedMeeting(quote);
        Assert.Throws<InvalidOperationException>(()=>sim.BookPreparedMeeting(quote));
        Assert.Equal(before.Debits+3,world.Transactions.Count);
        Assert.Equal(quote.OrdinaryAfter,world.Organizations[owner].Cash);
        var loaded=CivicSave(world);
        var next=CampaignSimulator.ForLivePilot(loaded);
        next.AdvanceTo(quote.Day);
        var after=CivicSave(loaded);
        var earned=after.CommunityEvents.Single(e=>e.Id==paid.Id);
        Assert.Equal(CommunityEventResult.Completed,earned.Outcome!.Result);
        Assert.Equal(standard.Participants,earned.Outcome.Participants);
        Assert.Equal(standard.Impact+stories,earned.Outcome.Impact);
        Assert.Equal(supplement,earned.Team!.Jobs[0].Supplement);
        Assert.Equal(comparison.Organizations[owner].Cash-extra,after.Organizations[owner].Cash);
        Assert.Equal(comparison.Fixtures,after.Fixtures);
        Console.WriteLine($"SHEET {theme} {quote.Day:yyyy-MM-dd} paid {extra} impact {standard.Impact} to {earned.Outcome.Impact}");
        CampaignSimulator.ForLivePilot(after).AdvanceTo(after.CurrentDate.AddYears(2));
        var later=CivicSave(after);
        Assert.Equal(supplement,later.CommunityEvents.Single(e=>e.Id==paid.Id).Team!.Jobs[0].Supplement);
    }

    [Fact]
    public void SeasonSheet_no_window_on_a_routine_fortnight_and_no_output_if_the_artist_stays_home()
    {
        var w=CampaignFactory.CreateNewCampaign(99);
        var owner=w.SelectedOrganizationId!.Value;
        var play=CampaignSimulator.ForLivePilot(w);
        var ordinary=play.PreparedFor(owner,CommunityEventKind.Culture,CommunityEventScale.Local,
            w.CurrentDate.AddDays(4),null)!;
        var quote=play.WithSeasonSheet(ordinary)!;
        var evening=play.BookPreparedMeeting(quote);
        var debit=w.Organizations[owner].Cash;
        play.ChangeMembershipStatus(owner,quote.First.Worker,MembershipStatus.FormerMember);
        play.AdvanceTo(evening.EventDate);
        var loaded=CivicSave(w);
        Assert.Equal(debit,loaded.Organizations[owner].Cash);
        Assert.Equal(0,loaded.CommunityEvents.Single(e=>e.Id==evening.Id).Outcome!.Impact);
        var date=new DateOnly(2026,7,15);
        Assert.Empty(SeasonSheet.Available(loaded,owner,date.AddDays(-4),date));
    }

    [Fact]
    public void SeasonSheet_reserves_rent_and_cannot_charge_twice_for_one_window()
    {
        var world=PrintCalendar(ProgrammeTheme.Break);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var basic=sim.PreparedFor(owner,CommunityEventKind.Culture,CommunityEventScale.Local,
            world.CurrentDate.AddDays(4),null)!;
        var terms=sim.WithSeasonSheet(basic)!;
        var isolated=CivicSave(world);
        var min=basic.Fee+terms.Supplies+terms.Committed;
        isolated.Organizations[owner]=isolated.Organizations[owner] with { Cash=min-1 };
        var desk=CampaignSimulator.ForLivePilot(isolated);
        var regular=desk.PreparedFor(owner,basic.Kind,basic.Scale,basic.Day,null)!;
        var costly=desk.WithSeasonSheet(regular)!;
        var snapshot=(isolated.IdentifierSequence,isolated.Transactions.Count,isolated.History.Count);
        Assert.Equal(regular.Committed-1,costly.OrdinaryAfter);
        Assert.Throws<InvalidOperationException>(()=>desk.BookPreparedMeeting(costly));
        Assert.Equal(snapshot,(isolated.IdentifierSequence,isolated.Transactions.Count,isolated.History.Count));
        Assert.Equal(min-1,isolated.Organizations[owner].Cash);
        desk.BookPreparedMeeting(regular);
        Assert.Equal(regular.OrdinaryAfter,isolated.Organizations[owner].Cash);

        var order=sim.BookPreparedMeeting(terms);
        Assert.Throws<InvalidOperationException>(()=>sim.BookPreparedMeeting(terms));
        sim.AdvanceTo(order.EventDate.AddDays(8));
        var again=Assert.IsType<PreparedMeeting>(sim.FindPreparedMeeting(owner,basic.Kind,basic.Scale,
            world.CurrentDate.AddDays(4),null));
        Assert.Contains(terms.First.Supplement!,SeasonSheet.Available(world,owner,world.CurrentDate,again.Day));
        Assert.Null(sim.WithSeasonSheet(again));
        Assert.Single(CivicSave(world).CommunityEvents.Where(e=>e.OrganizationId==owner && e.Team?.Jobs.Any(j=>j.Supplement!=null)==true));
    }

    [Fact]
    public void SeasonSheet_rejects_replaced_fixture_theme_source_or_format()
    {
        var world=PrintCalendar(ProgrammeTheme.Review);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var basic=sim.FindPreparedMeeting(owner,CommunityEventKind.Culture,CommunityEventScale.Local,
            world.CurrentDate.AddDays(4),null)!;
        sim.BookPreparedMeeting(sim.WithSeasonSheet(basic)!);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var baseline=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var data=JsonNode.Parse(baseline)!;
                var job=data["CommunityEvents"]!.AsArray().Last()!["Team"]!["Jobs"]![0]!;
                change(data,job);
                File.WriteAllText(path,data.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((d,_)=>d["FormatVersion"]=274);
            Reject((_,j)=>j["Supplement"]=null);
            Reject((_,j)=>j["Supplement"]!["Theme"]=777);
            Reject((_,j)=>j["Supplement"]!["First"]=j["Supplement"]!["Second"]!.DeepClone());
            Reject((_,j)=>j["Supplement"]!["Source"]=null);
            Reject((_,j)=>j["Supplement"]!["Season"]=null);
            Reject((_,j)=>j["Supplement"]!["Second"]=null);
        });
    }
}

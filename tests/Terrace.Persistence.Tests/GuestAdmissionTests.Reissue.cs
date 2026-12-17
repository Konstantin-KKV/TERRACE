using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GuestAdmissionTests
{
    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    public void Reissue_paid_charter_honours_the_recipient_once_with_an_independent_ticket(bool withdrawn,bool gone)
    {
        var (w,sim,g,other,f,_)=Start(first:7);
        var plan=Pay(w,sim,g,f);
        sim.BookPersonalTrip(f.Id,PersonalTravel.AwayRail);
        Assert.Empty(sim.GuestChanges(g,f.Id));
        sim.SetPersonalMode(false);
        var names=sim.GuestChanges(g,f.Id);
        Assert.Equal(2,names.Count);
        var use=names[^1];
        var earlier=sim.ProjectedMatchdayMembers(g,f.Id);
        Assert.Equal(5,earlier.Count);
        Assert.Contains(use.Previous,earlier);
        Assert.DoesNotContain(use.Recipient,earlier);
        var old=w.Transactions.Count;
        var issued=sim.GuestTickets(f.Id,g);
        Assert.Throws<InvalidOperationException>(()=>sim.ChangeGuestName(use with {Recipient=w.Career!.CharacterId}));
        var slip=sim.ChangeGuestName(use);
        Assert.Equal(use.Previous,slip.Previous());
        Assert.Equal(old,w.Transactions.Count);
        Assert.Equal(issued,sim.GuestTickets(f.Id,g));
        Assert.Empty(sim.GuestChanges(g,f.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.ChangeGuestName(names[0]));
        var after=Reload(w);
        var live=CampaignSimulator.ForLivePilot(after);
        Assert.Contains(use.Recipient,live.ProjectedMatchdayMembers(g,f.Id));
        Assert.DoesNotContain(use.Previous,live.ProjectedMatchdayMembers(g,f.Id));
        if(gone) after.Organizations[g].Members[use.Recipient]=MembershipStatus.InactiveMember;
        if(withdrawn) live.CancelAwayTravel(g,f.Id);
        live.AdvanceTo(f.Date);
        var end=Reload(after);
        var stamps=end.PassportStamps.Where(x=>x.FixtureId==f.Id).ToArray();
        Assert.Equal(6,stamps.Length);
        Assert.Equal(withdrawn ? 0 : 5,stamps.Count(s=>s.OrganizationId==g));
        Assert.Equal(withdrawn ? 5 : 0,stamps.Count(s=>s.OrganizationId==other));
        if(withdrawn)
        {
            var alternative=end.MatchdayPlans.Single(p=>p.FixtureId==f.Id && p.OrganizationId==other);
            Assert.Single(end.Transactions,t=>t.Id==alternative.TransactionId && t.Amount==-alternative.Cost);
        }
        Assert.Single(stamps,s=>s.PersonalTripId!=null);
        Assert.Equal(!withdrawn && !gone,stamps.Any(s=>s.CharacterId==use.Recipient));
        Assert.Equal(!withdrawn && gone,stamps.Any(s=>s.CharacterId==use.Previous));
        Assert.Single(end.Transactions,t=>t.Id==plan.TransactionId);
        Assert.Single(end.History,h=>h.Type==GuestReissue.EvidenceType && h.RestrictedTo!.Single()==g);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reissue_brazil_party_gate_expansion_can_admit_both_without_losing_the_original_list(bool extra)
    {
        var g=EditorialRegister.Group(1505);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,g);
        var team=w.Organizations[g];
        var f=w.Fixtures.Where(t=>t.AwayClubId==team.ClubId).OrderBy(t=>t.Date).First();
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(f.Date.AddDays(-6));
        var paid=sim.ConfirmMatchdayPlan(g,f.Id,MatchdayPlanCatalog.AwayCharter);
        var choices=sim.GuestChanges(g,f.Id);
        Assert.Equal(2,choices.Count);
        var ask=choices.Last();
        sim.ChangeGuestName(ask);
        if(extra) sim.PutGuestMotion(sim.PreviewGuestMotion(g,f.Id,1)!);
        var copy=Reload(w);
        var play=CampaignSimulator.ForLivePilot(copy);
        play.AdvanceTo(f.Date);
        var end=Reload(copy);
        var result=end.MatchdayPlans.Single(p=>p.Id==paid.Id).Outcome!;
        Assert.Contains(ask.Recipient,result.Attendees);
        Assert.Equal(extra,result.Attendees.Contains(ask.Previous));
        Assert.Equal(extra ? 7 : 6,result.Attendance);
        Assert.Single(end.Transactions,t=>t.Id==paid.TransactionId);
        var actor=w.Characters[ask.Recipient].Name;
        Console.WriteLine($"REISSUE {actor} replaces {w.Characters[ask.Previous].Name} extra={extra} entries={result.Attendance}");
        CampaignSimulator.ForLivePilot(end).AdvanceTo(f.Date.AddYears(5));
        var later=Reload(end);
        Assert.Equal(result.Attendees,later.MatchdayPlans.Single(p=>p.Id==paid.Id).Outcome!.Attendees);
        Assert.Single(later.History,h=>h.Id==ask.Evidence);
    }

    [Fact]
    public void Reissue_declines_unpaid_unrestricted_late_and_stale_changes()
    {
        var (w,sim,g,b,f,_)=Start(first:7);
        sim.SetPersonalMode(false);
        Assert.Empty(sim.GuestChanges(g,f.Id));
        Pay(w,sim,g,f);
        sim.SetPersonalMode(false);
        Assert.Empty(sim.GuestChanges(b,f.Id));
        var first=sim.GuestChanges(g,f.Id).Last();
        sim.AdvanceTo(f.Date.AddDays(-2));
        Assert.Throws<InvalidOperationException>(()=>sim.ChangeGuestName(first));
        Assert.NotEmpty(sim.GuestChanges(g,f.Id));
        sim.AdvanceTo(f.Date.AddDays(-1));
        Assert.Empty(sim.GuestChanges(g,f.Id));
        var (world,small,id,_,game,_)=Start();
        Pay(world,small,id,game);
        small.SetPersonalMode(false);
        Assert.Empty(small.GuestChanges(id,game.Id));
    }

    [Fact]
    public void Reissue_rejects_replaced_identity_unpaid_manifest_or_removed_receipt()
    {
        var (w,sim,g,_,f,_)=Start(first:7);
        Pay(w,sim,g,f);
        sim.SetPersonalMode(false);
        sim.ChangeGuestName(sim.GuestChanges(g,f.Id).Last());
        JsonNode Order(JsonNode j)=>j["GuestSectors"]![0]!["Orders"]![0]!;
        JsonNode Note(JsonNode j)=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==GuestReissue.EvidenceType)!;
        foreach(Action<JsonNode> edit in new Action<JsonNode>[]{
            j=>j["FormatVersion"]=158,
            j=>Order(j)["Change"]=null,
            j=>Order(j)["Change"]!["Filed"]="2026-07-01",
            j=>Order(j)["Change"]!["Recipient"]!["Value"]=w.Career!.CharacterId.Value,
            j=>Order(j)["Change"]!["Quota"]=6,
            j=>Order(j)["Change"]!["Roster"]=null,
            j=>Note(j)["RestrictedTo"]=null,
            j=>Note(j)["RelatedEntityIds"]![2]=Guid.Empty,
            j=>{var note=Note(j);var a=j["History"]!.AsArray();a.Remove(note);a.Insert(0,note);}})
            Assert.Throws<InvalidDataException>(()=>Reload(w,edit,159));
    }
}

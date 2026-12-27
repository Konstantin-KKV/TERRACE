using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false,-30,10)]
    [InlineData(false,true,0,0)]
    [InlineData(false,true,-20,35)]
    public void Contact_evidence_is_separate_from_private_or_ambivalent_current_feelings(
        bool edit,bool known,int affinity,int trust)
    {
        var (w,sim,q)=SecondWitnessPage(true);
        sim.FileWitnessPage(sim.WitnessInvitation()!,true);
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        var folio=sim.BindWitnessFolio(sim.FolioOffer()!,edit);
        var first=sim.ReadContactBook(Mikhail,q.Reader)!;
        var index=w.Relationships.FindIndex(e=>e.From==Mikhail && e.To==q.Reader);
        w.Relationships[index]=new(Mikhail,q.Reader,trust,affinity,known);
        var loaded=CoastsLoad(w);
        var game=CampaignSimulator.ForLivePilot(loaded);
        var book=game.ReadContactBook(Mikhail,q.Reader)!;
        Assert.Equal(known,book.Assessed);
        Assert.Equal(known?trust:null,book.Trust);
        Assert.Equal(known?affinity:null,book.Friendship);
        Assert.Equal(first.Sources,book.Sources);
        Assert.Equal(0,book.Disagreements);
        Assert.Equal(2,book.Sources.Count(e=>e.Reason==ContactSource.SharedSignature));
        Assert.DoesNotContain(book.Sources,e=>e.Reason==ContactSource.Endorsement);
        var fact=Assert.Single(book.Sources.Where(e=>e.Reason==ContactSource.Editor));
        Assert.Equal(folio.Entry(loaded.Career!).Id,fact.Source);
        Assert.Equal(edit,fact.CreditedOwner);
        Assert.Equal(!edit,fact.CreditedPeer);
        Assert.Null(game.ReadContactBook(q.Reader,Mikhail));
        if((!known || affinity==0) && Environment.GetEnvironmentVariable("TERRACE_QA_CONTACT_OUT") is {Length:>0} directory)
        {
            Assert.True(Path.IsPathFullyQualified(directory) && Directory.Exists(directory));
            var path=Path.Combine(directory,known?"neutral.json.gz":"unknown.json.gz");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(loaded,path,compress:true);
        }
    }

    [Fact]
    public void City_contacts_depend_on_actual_plans_and_relationships_without_reading_private_identity()
    {
        var (world,sim,notice)=OpenTown();
        var copy=CoastsLoad(world);
        var alt=CampaignSimulator.ForLivePilot(copy);
        alt.SetSupporterIdentity(new(["France","Brazil"],["A","B"],["English","French"],"Private"));
        sim.AdvanceTo(notice.Due.AddDays(1));
        alt.AdvanceTo(copy.CurrentDate.AddDays(8));
        var control=sim.NeighbourhoodBulletin()!;
        var same=alt.NeighbourhoodBulletin()!;
        Assert.Equal(control.Present!,same.Present!);
        Assert.Equal(control.Contact,same.Contact);
        Assert.Equal(control.Group,same.Group);
        var volunteer=same.Contact!.Value;
        Assert.Null(alt.ReadContactBook(Nikita,volunteer));
        // A private life choice cannot create a meeting. An actual refusal
        // changes the available host and invalidates the displayed invitation.
        var index=copy.Relationships.FindIndex(r=>r.From==volunteer && r.To==Nikita);
        var objection=new Relationship(volunteer,Nikita,-20,0,true);
        if(index<0) copy.Relationships.Add(objection); else copy.Relationships[index]=objection;
        Assert.NotEqual(volunteer,alt.NeighbourhoodBulletin()!.Contact);
        Assert.Throws<InvalidOperationException>(()=>alt.MeetCityContributor(same));
        Assert.Empty(copy.Career!.Commitments);
        sim.MeetCityContributor(control);
        var active=CoastsLoad(world);
        var journal=CampaignSimulator.ForLivePilot(active);
        var fact=Assert.Single(journal.ReadContactBook(Nikita,volunteer)!.Sources);
        Assert.Equal(ContactSource.Meeting,fact.Reason);
        Assert.Contains(journal.PersonalHistory(Nikita),e=>e.Id==fact.Source);
        alt.AdvanceTo(notice.Due.AddDays(8));
        Assert.Null(alt.NeighbourhoodBulletin()!.Contact);
        Assert.Null(alt.ReadContactBook(Nikita,volunteer));
        Assert.Empty(CoastsLoad(copy).Career!.Commitments);
    }
}

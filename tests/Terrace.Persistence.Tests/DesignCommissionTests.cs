using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class DesignCommissionTests
{
    private static readonly ArtCut Motif = new("Белый ромб",10,DesignColour.Red,DesignColour.White,
        ArtMotif.Band,DesignMaterial.Paper,0);

    private static (WorldState World, CampaignSimulator Sim, CharacterId Artist) Start()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        var artist = sim.CareerChoices().Single(c => c.Name == "Yuri Gromov").Id;
        sim.BeginPersonalCareer(artist);
        Assert.DoesNotContain(world.Organizations.Values,g => g.Members.ContainsKey(artist) || g.LeaderId == artist);
        return (world,sim,artist);
    }

    private static WorldState Reload(WorldState world, Action<JsonObject>? alter = null)
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: alter == null);
            if (alter != null)
            {
                var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                alter(node);
                File.WriteAllText(path, node.ToJsonString());
            }
            return store.Load(path);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Independent_artist_works_to_feedback_then_client_pays_for_actual_use()
    {
        var (world,sim,artist) = Start();
        var original = world.IdentifierSequence;
        var offer = sim.DesignOffer(false,true)!;
        Assert.NotNull(offer);
        Assert.Equal(12,offer.ArtistPay);
        Assert.Equal(4,offer.ContributorPay);
        Assert.Equal(10,offer.Width);
        var balance = world.PersonalBalance(artist);
        var treasury = world.Organizations[offer.Client].Cash;
        var free = sim.PersonalFreeHours(world.CurrentDate);
        Assert.Throws<InvalidOperationException>(() => sim.AnswerDesignOffer(offer with { Reputation=90 },true));
        Assert.Equal(original,world.IdentifierSequence);
        var job = sim.AnswerDesignOffer(offer,true);
        Assert.Equal(treasury-16,world.Organizations[offer.Client].Cash);
        Assert.Null(sim.DesignOffer(true,false));
        Assert.False(sim.IsPlayerControlled(offer.Client));
        Assert.Throws<InvalidOperationException>(() => sim.SaveStandDesign(offer.Client,null,Motif.Title,StandSurface.LowerId,
            Motif.Layers(job.Brief,offer.Contributor),artist));
        var rejected = sim.PreviewArtwork(Motif with { Ink=DesignColour.Blue }).Study!;
        Assert.Equal(ArtVerdict.Contrast,rejected.Verdict);
        Assert.Throws<InvalidOperationException>(() => sim.SubmitArtwork(job.Brief,rejected,false));
        var revision = sim.SubmitArtwork(job.Brief,rejected,true);
        Assert.True(revision.Open);
        Assert.Equal(free-2,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Empty(world.StandDesigns);
        Assert.Equal(balance,world.PersonalBalance(artist));
        var loaded = Reload(world);
        var resumed = CampaignSimulator.ForLivePilot(loaded);
        Assert.Equal(ArtBlock.Unchanged,resumed.PreviewArtwork(rejected.Cut with { Title="Other" }).Block);
        var final = resumed.PreviewArtwork(Motif).Study!;
        Assert.Equal(1,final.Hours);
        Assert.Throws<InvalidOperationException>(() => resumed.SubmitArtwork(job.Brief,final with { Quality=95 },true));
        var delivery = resumed.SubmitArtwork(job.Brief,final,true);
        Assert.Throws<InvalidOperationException>(() => resumed.SubmitArtwork(job.Brief,final,true));
        Assert.Equal(free-3,resumed.PersonalFreeHours(loaded.CurrentDate));
        Assert.Equal(ArtResult.Accepted,delivery.Closure!.Result);
        Assert.Equal(balance+12,loaded.PersonalBalance(artist));
        Assert.Equal(4,loaded.PersonalBalance(offer.Contributor!.Value));
        var design = Assert.Single(loaded.StandDesigns);
        Assert.Equal(artist,design.DesignerId);
        Assert.Equal(offer.Client,design.OwnerId);
        Assert.Equal(3,design.Latest.Layers.Count);
        Assert.Empty(loaded.Choreographies);
        Assert.True(loaded.Career!.ArtistStanding > 0);
        resumed.SetPersonalMode(false);
        loaded.SelectOrganization(offer.Client);
        resumed.ConfirmChoreography(offer.Client,offer.Fixture,StandDesignCatalog.LayoutIdFor(design.Id,1));
        resumed.SaveStandDesign(offer.Client,design.Id,design.Name,StandSurface.LowerId,
            (Motif with { Ground=DesignColour.Blue }).Layers(job.Brief,offer.Contributor));
        resumed.SetPersonalMode(true);
        resumed.AdvanceTo(loaded.Fixtures.Single(f => f.Id == offer.Fixture).Date);
        var played = Reload(loaded);
        Assert.NotNull(Assert.Single(played.Choreographies).Outcome);
        Assert.Equal(1,Assert.Single(CampaignSimulator.ForLivePilot(played).StandDesignUses(design.Id)).Revision);
        Assert.Equal(2,Assert.Single(played.StandDesigns).Latest.Number);
        Assert.Equal(offer.Contributor,Assert.Single(played.Career!.DesignCommissions!).Terms.Contributor);
        Assert.DoesNotContain(played.Organizations.Values,g => g.Members.ContainsKey(artist));
        played.Organizations[offer.Client].Members[offer.Contributor.Value] = MembershipStatus.FormerMember;
        var retained = Reload(played);
        Assert.Equal(offer.Contributor,Assert.Single(retained.Career!.DesignCommissions!).Terms.Contributor);
    }

    [Fact]
    public void Joint_credit_and_delivered_pieces_follow_the_approved_edition_without_exposing_private_stock()
    {
        var (world, sim, _) = Start();
        var offer = sim.DesignOffer(false, true)!;
        var job = sim.AnswerDesignOffer(offer, true);
        sim.SubmitArtwork(job.Brief, sim.PreviewArtwork(Motif).Study!, true);
        var design = Assert.Single(world.StandDesigns);
        var credit = new RevisionCredit(offer.Reviewer, offer.Contributor);
        var earned = world.Career!.ArtistStanding;
        Assert.NotNull(credit.Contributor);
        Assert.Equal(credit, sim.CommissionCredit(design.Id, 1));
        sim.SetPersonalMode(false);
        world.SelectOrganization(offer.Client);
        var proof = new GoodsProof(design.Id, 1, GoodsKind.Patch, false,
            DesignColour.Red, DesignColour.White, "North", offer.Reviewer);
        var order = sim.CommissionGoods(sim.QuoteGoods(offer.Client, proof, 3), true);
        Assert.Equal(0, sim.ReadRevisionUse(design.Id, 1).Inventory!.Runs);
        sim.SaveStandDesign(offer.Client, design.Id, design.Name, StandSurface.LowerId,
            (Motif with { Ground = DesignColour.Blue }).Layers(job.Brief, offer.Contributor));
        sim.AdvanceTo(order.Ready);
        var loaded = Reload(world);
        var resumed = CampaignSimulator.ForLivePilot(loaded);
        var sequence = loaded.IdentifierSequence;
        Assert.Equal(credit, resumed.CommissionCredit(design.Id, 1));
        Assert.Null(resumed.CommissionCredit(design.Id, 2));
        Assert.Equal(new RevisionInventory(0, 1, 3, 3, 0), resumed.ReadRevisionUse(design.Id, 1).Inventory);
        Assert.Equal(new RevisionInventory(0, 0, 0, 0, 0), resumed.ReadRevisionUse(design.Id, 2).Inventory);
        resumed.SetPersonalMode(true);
        var personal = resumed.ReadRevisionUse(design.Id, 1);
        Assert.Null(personal.Inventory);
        Assert.Equal(0, personal.CounterRuns);
        Assert.Equal(0, personal.Shown);
        Assert.Equal(earned, loaded.Career!.ArtistStanding);
        Assert.Equal(sequence, loaded.IdentifierSequence);
    }

    [Fact]
    public void Four_two_row_motifs_are_visually_distinct_and_a_private_draft_is_free()
    {
        var (world, sim, _) = Start();
        var job = sim.AnswerDesignOffer(sim.DesignOffer(false,false)!,true);
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        var seq = world.IdentifierSequence;
        foreach (var size in new[]{6,10})
        {
            var patterns = Enum.GetValues<ArtMotif>().Select(shape => (Motif with { Shape=shape,Width=size }).Layers(job.Brief,null))
                .Select(layers => string.Join("/",StandDesignGeometry.Pattern(4,12,layers))).ToArray();
            Assert.Equal(4,patterns.Distinct().Count());
        }
        sim.KeepArtDraft(job.Brief,Motif);
        var loaded = Reload(world);
        Assert.Equal(Motif,loaded.Career!.CurrentCommission!.Draft);
        Assert.Equal(hours,CampaignSimulator.ForLivePilot(loaded).PersonalFreeHours(loaded.CurrentDate));
        Assert.Equal(seq,world.IdentifierSequence);
        Assert.Empty(loaded.StandDesigns);
    }

    [Fact]
    public void A_client_requests_a_new_pattern_instead_of_paying_twice_for_the_same_print()
    {
        var (world,sim,_) = Start();
        var first = sim.AnswerDesignOffer(sim.DesignOffer(true,false)!,true);
        var print = Motif with { Width=6 };
        sim.SubmitArtwork(first.Brief,sim.PreviewArtwork(print).Study!,true);
        for (int i=0;i<80;i++)
        {
            sim.AdvanceTo(world.CurrentDate.AddDays(7));
            var offer = sim.DesignOffer(true,false);
            if (offer == null) continue;
            if (offer.Client != first.Terms.Client) { sim.AnswerDesignOffer(offer,false); continue; }
            var next = sim.AnswerDesignOffer(offer,true);
            var same = sim.PreviewArtwork(print with { Title="Copy",Stock=DesignMaterial.Card }).Study!;
            Assert.Equal(ArtVerdict.Repeat,same.Verdict);
            sim.SubmitArtwork(next.Brief,same,true);
            Assert.Single(Reload(world).StandDesigns);
            return;
        }
        Assert.Fail("No repeat client.");
    }

    [Fact]
    public void Family_and_course_time_delay_a_solo_proof_until_tomorrow()
    {
        var (world, sim, _) = Start();
        var job = sim.AnswerDesignOffer(sim.DesignOffer(false,false)!,true);
        var checkedWork = sim.PreviewArtwork(Motif).Study!;
        sim.DoPersonalActivity(PersonalActionKind.Family);
        sim.DoPersonalActivity(PersonalActionKind.Study);
        Assert.Equal(ArtBlock.Hours,sim.PreviewArtwork(Motif).Block);
        Assert.Throws<InvalidOperationException>(() => sim.SubmitArtwork(job.Brief,checkedWork,true));
        sim.KeepArtDraft(job.Brief,Motif);
        var resumed = Reload(world);
        var game = CampaignSimulator.ForLivePilot(resumed);
        game.AdvanceTo(resumed.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(() => game.SubmitArtwork(job.Brief,checkedWork,true));
        var today = game.PreviewArtwork(resumed.Career!.CurrentCommission!.Draft!);
        Assert.Null(today.Block);
        game.SubmitArtwork(job.Brief,today.Study!,true);
        var final = Reload(resumed);
        Assert.Equal(3,final.Career!.StudioHours(final.CurrentDate));
        Assert.Null(Assert.Single(final.Career.DesignCommissions!).Draft);
    }

    [Fact]
    public void Declining_commits_no_funds_and_observer_cannot_accept()
    {
        var (world,sim,artist) = Start();
        Reload(world,j => Assert.False(j["PersonalCareer"]!.AsObject().ContainsKey("DesignCommissions")));
        var offer = sim.DesignOffer(true,false)!;
        var before = world.Transactions.ToArray();
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(() => sim.AnswerDesignOffer(offer,true));
        sim.SetPersonalMode(true);
        var job = sim.AnswerDesignOffer(offer,false);
        Assert.False(job.Open);
        Assert.Null(job.Reserve);
        Assert.NotEqual(offer.Fixture,sim.DesignOffer(true,false)?.Fixture);
        Assert.Throws<InvalidOperationException>(() => sim.AnswerDesignOffer(offer,true));
        Assert.Equal(before,Reload(world).Transactions);
        Assert.Equal(0,world.Career!.ArtistStanding);
        Assert.Contains(sim.PersonalHistory(artist),h => h.Id == job.Brief);
    }

    [Theory]
    [InlineData(ArtResult.Withdrawn)]
    [InlineData(ArtResult.Rejected)]
    [InlineData(ArtResult.Late)]
    [InlineData(ArtResult.ClientCancelled)]
    public void Failed_brief_releases_exactly_one_reserve(ArtResult expected)
    {
        var (world,sim,artist) = Start();
        var offer = sim.DesignOffer(true,true)!;
        var active = sim.AnswerDesignOffer(offer,true);
        var loaded = Reload(world);
        var resumed = CampaignSimulator.ForLivePilot(loaded);
        if (expected == ArtResult.ClientCancelled)
        {
            loaded.Organizations[offer.Client].Members[offer.Contributor!.Value] = MembershipStatus.FormerMember;
            resumed.AdvanceTo(loaded.CurrentDate.AddDays(1));
        }
        else if (expected == ArtResult.Late)
        {
            resumed.SetPersonalMode(false);
            resumed.AdvanceTo(offer.Deadline);
            Assert.NotNull(loaded.Career!.CurrentCommission);
            resumed.AdvanceTo(offer.Deadline.AddDays(1));
            resumed.SetPersonalMode(true);
        }
        else if (expected == ArtResult.Withdrawn) resumed.WithdrawArtwork(active.Brief);
        else
        {
            var first = resumed.PreviewArtwork(Motif).Study!;
            Assert.Equal(ArtVerdict.Width,first.Verdict);
            resumed.SubmitArtwork(active.Brief,first,true);
            var heavy = resumed.PreviewArtwork(Motif with { Width=6,Stock=DesignMaterial.Foil,Shape=ArtMotif.Block }).Study!;
            Assert.Equal(ArtVerdict.Materials,heavy.Verdict);
            resumed.SubmitArtwork(active.Brief,heavy,true);
        }
        Assert.Throws<InvalidOperationException>(() => resumed.WithdrawArtwork(active.Brief));
        var final = Reload(loaded);
        Assert.Equal(expected,Assert.Single(final.Career!.DesignCommissions!).Closure!.Result);
        Assert.Equal(offer.Budget,Assert.Single(final.Transactions.Where(t => t.Category==ArtCommission.Returned)).Amount);
        Assert.DoesNotContain(final.Transactions,t => t.Category=="Personal: "+ArtCommission.Fee);
        Assert.Empty(final.StandDesigns);
    }

    [Fact]
    public void Several_seasons_of_nonmember_studio_work_are_replayable()
    {
        var (world,sim,artist) = Start();
        var start = world.CurrentDate;
        foreach (var year in new[]{0,1,2,5,10,25})
        {
            sim.AdvanceTo(start.AddYears(year));
            for (int i=0; i<52 && (sim.DesignOffer(true,false) == null || sim.PersonalFreeHours(world.CurrentDate)<2); i++)
                sim.AdvanceTo(world.CurrentDate.AddDays(7));
            var offer = sim.DesignOffer(true,false);
            Assert.NotNull(offer);
            var signed = sim.AnswerDesignOffer(offer,true);
            var cut = Motif with { Title=$"Season {year}",Width=6,Position=year%3-1 };
            sim.SubmitArtwork(signed.Brief,sim.PreviewArtwork(cut).Study!,true);
            Assert.True(world.Career!.ArtistStanding>0);
            world = Reload(world);
            sim = CampaignSimulator.ForLivePilot(world);
        }
        Assert.True(world.Career!.DesignCommissions!.Last().Terms.Budget > 10);
        Assert.True(sim.CareerPractice().HasWorkshopRoutine);
        Assert.Equal(6,world.StandDesigns.Count);
        Assert.DoesNotContain(world.Organizations.Values,g => g.Members.ContainsKey(artist) || g.LeaderId==artist);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reclassified_adjustments_cannot_reopen_a_closed_or_declined_reserve(bool sign)
    {
        var (world, sim, artist) = Start();
        var job = sim.AnswerDesignOffer(sim.DesignOffer(true,false)!,sign);
        if (sign) sim.WithdrawArtwork(job.Brief);
        Reload(world);
        world.Transactions.Add(new(world.NextDeterministicGuid(),world.CurrentDate,job.Terms.Budget,
            job.Account,artist.Value.ToString(),"Personal: Adjustment"));
        Assert.Throws<InvalidDataException>(() => Reload(world));
    }

    [Theory]
    [InlineData("origin")]
    [InlineData("history")]
    [InlineData("transfer")]
    public void Same_day_compact_order_requires_ordered_debit_feedback_issue_and_receipt(string altered)
    {
        var (world, sim, _) = Start();
        var quote = sim.DesignOffer(true,false)!;
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(() => sim.AnswerDesignOffer(quote,true));
        var fresh = sim.DesignOffer(true,false)!;
        var job = sim.AnswerDesignOffer(fresh,true);
        Assert.Throws<InvalidOperationException>(() => sim.AnswerDesignOffer(fresh,true));
        var checkedArt = sim.PreviewArtwork(Motif with { Width=6 }).Study!;
        var signed = sim.SubmitArtwork(job.Brief,checkedArt,true);
        var before = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(() => sim.SubmitArtwork(job.Brief,checkedArt,true));
        Assert.Throws<InvalidOperationException>(() => sim.WithdrawArtwork(job.Brief));
        Assert.Equal(before,world.IdentifierSequence);
        var loaded = Reload(world);
        Assert.Equal(10,Assert.Single(loaded.Transactions.Where(t => t.Category=="Personal: "+ArtCommission.Fee)).Amount);
        if (altered == "origin")
        {
            Assert.Throws<InvalidDataException>(() => Reload(world,j =>
                j["StandDesigns"]![0]!["Revisions"]![0]!["HistoryId"] = signed.Studies[0].Review.Value));
            return;
        }
        if (altered == "transfer")
        {
            int debit = world.Transactions.FindIndex(t => t.Id == job.Reserve);
            int credit = world.Transactions.FindIndex(t => t.Id == signed.Closure!.Payment);
            (world.Transactions[debit],world.Transactions[credit]) = (world.Transactions[credit],world.Transactions[debit]);
        }
        else
        {
            int review = world.History.FindIndex(e => e.Id == signed.Studies[0].Review);
            int receipt = world.History.FindIndex(e => e.Id == signed.Closure!.Receipt);
            (world.History[review],world.History[receipt]) = (world.History[receipt],world.History[review]);
        }
        Assert.Throws<InvalidDataException>(() => Reload(world));
    }

    [Fact]
    public void A_receipt_cannot_be_separated_from_its_contributors_payment_or_approved_art()
    {
        var (world,sim,_) = Start();
        var signed = sim.AnswerDesignOffer(sim.DesignOffer(false,true)!,true);
        sim.SubmitArtwork(signed.Brief,sim.PreviewArtwork(Motif).Study!,true);
        void Fail(Action<JsonObject> change) => Assert.Throws<InvalidDataException>(() => Reload(world,change));
        JsonNode Job(JsonObject j) => j["PersonalCareer"]!["DesignCommissions"]![0]!;
        Fail(j => j["FormatVersion"]=60);
        Fail(j => j["PersonalCareer"]!.AsObject().Remove("DesignCommissions"));
        Fail(j => Job(j)["Terms"]!["Contributor"]=null);
        Fail(j => Job(j)["Studies"]![0]!["Hours"]=0);
        Fail(j => Job(j)["Studies"]![0]!["Quality"]=88);
        Fail(j => Job(j)["Closure"]!["Share"]=null);
        Fail(j => j["StandDesigns"]![0]!["Revisions"]![0]!["Layers"]![0]!["Column"]=0);
        Fail(j => j["Transactions"]!.AsArray().RemoveAt(j["Transactions"]!.AsArray().Count-1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pitch_changes_the_same_nonmember_artists_real_time_and_pay(bool ownIdea)
    {
        var (world, sim, artist) = Start();
        var board = sim.DesignOffer(true,true)!;
        var pitch = sim.DesignPitch(ArtMotif.Band,true,true)!;
        Assert.Null(board.Pitch);
        Assert.Equal(ArtMotif.Band,pitch.Pitch);
        Assert.NotEqual(board.Fixture,pitch.Fixture);
        Assert.Equal(board.Client,pitch.Client);
        Assert.Equal(board.Contributor,pitch.Contributor);
        Assert.Equal(board.ArtistPay+3m,pitch.ArtistPay);
        Assert.Equal(board.Hours+1,pitch.Hours);
        var matchDay = world.Fixtures.Single(f=>f.Id==pitch.Fixture).Date;
        Assert.InRange(matchDay.DayNumber-pitch.Offered.DayNumber,46,90);

        // Equal household obligations leave exactly one hour on this working day.
        sim.DoPersonalActivity(PersonalActionKind.Family);
        sim.DoPersonalActivity(PersonalActionKind.Study);
        Assert.Equal(1,sim.PersonalFreeHours(world.CurrentDate));
        var terms = ownIdea ? pitch : board;
        var cash = world.Organizations[terms.Client].Cash;
        var wallet = world.PersonalBalance(artist);
        var partner = terms.Contributor!.Value;
        var other = world.PersonalBalance(partner);
        var job = sim.AnswerDesignOffer(terms,true);
        Assert.False(sim.IsPlayerControlled(terms.Client));
        Assert.Equal(cash-terms.Budget,world.Organizations[terms.Client].Cash);
        Assert.Equal(-terms.Budget,Assert.Single(world.Transactions.Where(t=>t.Id==job.Reserve)).Amount);
        Assert.Equal(wallet,world.PersonalBalance(artist));
        var cut = Motif with { Width=6 };
        var first = sim.PreviewArtwork(cut);
        if (ownIdea)
        {
            Assert.Equal(ArtBlock.Hours,first.Block);
            Assert.Throws<InvalidOperationException>(()=>sim.SubmitArtwork(job.Brief,first.Study!,true));
            sim.KeepArtDraft(job.Brief,cut);
            world = Reload(world,j=>Assert.Equal(174,j["FormatVersion"]!.GetValue<int>()));
            sim = CampaignSimulator.ForLivePilot(world);
            Assert.Equal(terms,world.Career!.CurrentCommission!.Terms);
            Assert.Equal(cut,world.Career.CurrentCommission.Draft);
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
            Assert.Throws<InvalidOperationException>(()=>sim.SubmitArtwork(job.Brief,first.Study!,true));
        }
        else Assert.Null(first.Block);
        var review = sim.PreviewArtwork(cut);
        Assert.Null(review.Block);
        Assert.Equal(ArtVerdict.Approved,review.Study!.Verdict);
        var closed = sim.SubmitArtwork(job.Brief,review.Study,true);
        Assert.Equal(ArtResult.Accepted,closed.Closure!.Result);
        Assert.Throws<InvalidOperationException>(()=>sim.SubmitArtwork(job.Brief,review.Study,true));
        var saved = Reload(world);
        Assert.Equal(ownIdea ? 2 : 1,saved.Career!.StudioHours(saved.CurrentDate));
        Assert.Equal(wallet+(ownIdea ? 9m : 6m),saved.PersonalBalance(artist));
        Assert.Equal(other+4m,saved.PersonalBalance(partner));
        Assert.Equal(artist,Assert.Single(saved.StandDesigns).DesignerId);
        Assert.DoesNotContain(saved.Organizations.Values,g=>g.Members.ContainsKey(artist) || g.LeaderId==artist);
        Assert.Single(saved.Transactions.Where(t=>t.Category=="Personal: "+ArtCommission.Fee));
        Assert.Single(saved.Transactions.Where(t=>t.Category==ArtCommission.Share));
        if (ownIdea)
            Assert.Equal(board.Fixture,CampaignSimulator.ForLivePilot(saved).DesignOffer(true,true)!.Fixture);
    }

    [Fact]
    public void Pitch_preview_dismissal_observer_and_stale_terms_never_consume_a_notice_or_cash()
    {
        var (world, sim, _) = Start();
        var before = world.IdentifierSequence;
        var history = world.History.Count;
        var money = world.Transactions.Count;
        var board = sim.DesignOffer(true,false)!;
        var quote = sim.DesignPitch(ArtMotif.Block,true,false)!;
        Assert.Null(sim.DesignPitch((ArtMotif)99,true,false));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerDesignOffer(quote,false));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerDesignOffer(quote with { Pitch=(ArtMotif)99 },true));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerDesignOffer(quote with { Reputation=30 },true));
        Assert.Equal(before,world.IdentifierSequence);
        Assert.Equal(history,world.History.Count);
        Assert.Equal(money,world.Transactions.Count);
        Assert.Null(world.Career!.DesignCommissions);
        Assert.Equal(board,sim.DesignOffer(true,false));
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerDesignOffer(quote,true));
        sim.SetPersonalMode(true);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var next = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerDesignOffer(quote,true));
        Assert.Equal(next,world.IdentifierSequence);
        Assert.DoesNotContain(world.Transactions,t=>t.Category==ArtCommission.Held);
        var ordinary = sim.AnswerDesignOffer(sim.DesignOffer(true,false)!,false);
        Assert.Equal(board.Fixture,ordinary.Terms.Fixture);
        Assert.Null(ordinary.Reserve);
        Reload(world,j=>Assert.False(j["PersonalCareer"]!["DesignCommissions"]![0]!["Terms"]!.AsObject().ContainsKey("Pitch")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pitch_review_requires_the_promised_motif_and_settles_only_once(bool correct)
    {
        var (world, sim, artist) = Start();
        var terms = sim.DesignPitch(ArtMotif.Band,true,false)!;
        var opening = world.Organizations[terms.Client].Cash;
        var wallet = world.PersonalBalance(artist);
        var job = sim.AnswerDesignOffer(terms,true);
        Assert.Null(sim.DesignOffer(true,false));
        Assert.Null(sim.DesignPitch(ArtMotif.Wedge,true,false));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerDesignOffer(terms,true));
        var first = sim.PreviewArtwork(Motif with { Width=6, Shape=ArtMotif.Wedge }).Study!;
        Assert.Equal(ArtVerdict.Motif,first.Verdict);
        Assert.Equal(3,first.Hours);
        Assert.True(sim.SubmitArtwork(job.Brief,first,true).Open);
        world = Reload(world);
        sim = CampaignSimulator.ForLivePilot(world);
        Assert.Empty(world.StandDesigns);
        Assert.Equal(wallet,world.PersonalBalance(artist));
        var revised = sim.PreviewArtwork(Motif with { Width=6, Shape=correct ? ArtMotif.Band : ArtMotif.Block }).Study!;
        Assert.Equal(1,revised.Hours);
        Assert.Equal(correct ? ArtVerdict.Approved : ArtVerdict.Motif,revised.Verdict);
        var answer = sim.SubmitArtwork(job.Brief,revised,true);
        Assert.Equal(correct ? ArtResult.Accepted : ArtResult.Rejected,answer.Closure!.Result);
        Assert.Throws<InvalidOperationException>(()=>sim.WithdrawArtwork(job.Brief));
        var saved = Reload(world);
        Assert.Equal(4,saved.Career!.StudioHours(saved.CurrentDate));
        Assert.Equal(wallet+(correct ? 13m : 0m),saved.PersonalBalance(artist));
        Assert.Equal(opening-(correct ? 13m : 0m),saved.Organizations[terms.Client].Cash);
        Assert.Equal(correct ? 1 : 0,saved.StandDesigns.Count);
        var transfer = Assert.Single(saved.Transactions.Where(t=>t.Source==job.Account));
        Assert.Equal(correct ? "Personal: "+ArtCommission.Fee : ArtCommission.Returned,transfer.Category);
        Assert.Equal(13m,transfer.Amount);
    }

    [Fact]
    public void Pitch_ties_up_the_desk_while_nearer_notices_expire_naturally()
    {
        var (world, sim, _) = Start();
        var near = sim.DesignOffer(true,false)!;
        var later = sim.DesignPitch(ArtMotif.Band,true,false)!;
        var job = sim.AnswerDesignOffer(later,true);
        sim.AdvanceTo(world.Fixtures.Single(f=>f.Id==near.Fixture).Date.AddDays(1));
        Assert.Equal(job.Brief,world.Career!.CurrentCommission!.Brief);
        Assert.Null(sim.DesignOffer(true,false));
        sim.WithdrawArtwork(job.Brief);
        var resumed = Reload(world);
        var next = CampaignSimulator.ForLivePilot(resumed).DesignOffer(true,false);
        Assert.NotNull(next);
        Assert.NotEqual(near.Fixture,next!.Fixture);
        Assert.NotEqual(later.Fixture,next.Fixture);
        Assert.Equal(ArtResult.Withdrawn,Assert.Single(resumed.Career!.DesignCommissions!).Closure!.Result);
        Assert.DoesNotContain(resumed.History,h=>h.Type==ArtCommission.Declined);
        Assert.Equal(later.Budget,Assert.Single(resumed.Transactions.Where(t=>t.Category==ArtCommission.Returned)).Amount);
    }

    [Fact]
    public void Pitch_signed_evidence_revision_hours_and_premium_cannot_be_substituted()
    {
        var (world, sim, _) = Start();
        var job = sim.AnswerDesignOffer(sim.DesignPitch(ArtMotif.Band,true,false)!,true);
        var review = sim.PreviewArtwork(Motif with { Width=6 }).Study!;
        var signed = sim.SubmitArtwork(job.Brief,review,true);
        Assert.Equal(ArtResult.Accepted,signed.Closure!.Result);
        int payment = world.Transactions.FindIndex(t=>t.Id==signed.Closure.Payment);
        int reserve = world.Transactions.FindIndex(t=>t.Id==job.Reserve);
        Assert.True(payment>=0 && reserve>=0);
        Reload(world);
        static JsonNode Work(JsonObject j) => j["PersonalCareer"]!["DesignCommissions"]![0]!;
        void Fail(Action<JsonObject> change) => Assert.Throws<InvalidDataException>(()=>Reload(world,change));
        Fail(j=>j["FormatVersion"]=173);
        Fail(j=>Work(j)["Terms"]!["Pitch"]=99);
        Fail(j=>Work(j)["Terms"]!["Pitch"]=(int)ArtMotif.Wedge);
        Fail(j=>Work(j)["Terms"]!.AsObject().Remove("Pitch"));
        Fail(j=>Work(j)["Studies"]![0]!["Hours"]=2);
        Fail(j=>j["Transactions"]![reserve]!["Amount"]=-10);
        Fail(j=>j["Transactions"]![payment]!["Amount"]=10);
        Fail(j=>{
            j["FormatVersion"]=65;
            Work(j)["Terms"]!.AsObject().Remove("Pitch");
            Work(j)["Studies"]![0]!["Hours"]=2;
            j["Transactions"]![reserve]!["Amount"]=-10;
            j["Transactions"]![payment]!["Amount"]=10;
        });
    }

    [Fact]
    public void Pitch_nonmember_can_return_to_commissions_in_later_seasons()
    {
        var (world, sim, artist) = Start();
        var start = world.CurrentDate;
        var assignments = new HashSet<FixtureId>();
        foreach (var year in new[]{0,5,25})
        {
            sim.AdvanceTo(start.AddYears(year));
            for (int i=0;i<52 && (sim.DesignPitch(ArtMotif.Band,true,false)==null ||
                sim.PersonalFreeHours(world.CurrentDate)<3);i++) sim.AdvanceTo(world.CurrentDate.AddDays(7));
            var terms = sim.DesignPitch(ArtMotif.Band,true,false);
            Assert.NotNull(terms);
            Assert.True(assignments.Add(terms!.Fixture));
            Assert.Equal(world.Career!.ArtistStanding,terms.Reputation);
            Assert.False(sim.IsPlayerControlled(terms.Client));
            var wallet = world.PersonalBalance(artist);
            var active = sim.AnswerDesignOffer(terms,true);
            var print = Motif with { Title=$"Pitch {year}", Width=6, Position=assignments.Count-2 };
            var study = sim.PreviewArtwork(print);
            Assert.Null(study.Block);
            Assert.Equal(ArtVerdict.Approved,study.Study!.Verdict);
            sim.SubmitArtwork(active.Brief,study.Study,true);
            world = Reload(world);
            sim = CampaignSimulator.ForLivePilot(world);
            Assert.Equal(wallet+terms.ArtistPay,world.PersonalBalance(artist));
            Assert.True(world.Career!.ArtistStanding>terms.Reputation);
        }
        Assert.Equal(3,world.StandDesigns.Count);
        Assert.True(world.Career!.DesignCommissions!.Last().Terms.Budget>13m);
        Assert.DoesNotContain(world.Organizations.Values,g=>g.Members.ContainsKey(artist) || g.LeaderId==artist);
    }

    private static ArtCut PatronProof(ArtIssuer issuer) => issuer == ArtIssuer.Club ? Motif :
        Motif with { Width = 6, Ground = DesignColour.White, Ink = DesignColour.Black };

    [Theory]
    [InlineData(ArtIssuer.Club, true)]
    [InlineData(ArtIssuer.Club, false)]
    [InlineData(ArtIssuer.Publisher, true)]
    [InlineData(ArtIssuer.Publisher, false)]
    public void Patron_controls_the_revision_and_only_the_patron_pays(ArtIssuer issuer, bool correct)
    {
        var (world, sim, artist) = Start();
        bool club = issuer == ArtIssuer.Club;
        var side = world.Clubs[world.Characters[artist].ClubAffinity];
        var patron = club ? side.Id.Value : world.Venues[side.HomeVenueId!.Value].CityId.Value;
        var allowance = club ? 45m : 28m;
        var price = club ? 20m : 12m;
        Assert.Equal(allowance, ArtBrief.AnnualLimit(issuer));
        Assert.Equal(allowance, sim.ArtFunds(issuer));
        Assert.Null(sim.DesignOffer(club, false, issuer));
        if (!club) Assert.Null(sim.DesignOffer(true, true, issuer));
        var offer = sim.DesignOffer(!club, club, issuer)!;
        Assert.Equal(issuer, offer.Issuer);
        Assert.Equal(patron, offer.Patron);
        Assert.Equal(side.Id, world.Organizations[offer.Client].ClubId);
        Assert.Equal((club ? 10 : 6, price, club ? 4m : 0m), (offer.Width, offer.Budget, offer.ContributorPay));
        Assert.Null(offer.Pitch);
        Assert.False(sim.IsPlayerControlled(offer.Client));
        var cash = world.Organizations[offer.Client].Cash;
        var wallet = world.PersonalBalance(artist);
        var seq = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(() => sim.AnswerDesignOffer(offer with { Patron = offer.Client.Value }, true));
        Assert.Throws<InvalidOperationException>(() => sim.AnswerDesignOffer(offer with { Pitch = ArtMotif.Band }, true));
        Assert.Equal(seq, world.IdentifierSequence);
        var job = sim.AnswerDesignOffer(offer, true);
        Assert.Null(sim.DesignOffer(true, false));
        Assert.Equal(allowance - price, sim.ArtFunds(issuer));
        Assert.Equal(cash, world.Organizations[offer.Client].Cash);
        var held = Assert.Single(world.Transactions.Where(t => t.Id == job.Reserve));
        Assert.Equal((offer.FundingAccount, job.Account, -price, ArtCommission.Held),
            (held.Source, held.Destination, held.Amount, held.Category));
        var original = PatronProof(issuer);
        var first = sim.PreviewArtwork(club ? original with { Position = 1 } : original with { Ink = DesignColour.Red });
        var reason = club ? ArtVerdict.Centre : ArtVerdict.Monochrome;
        Assert.Null(first.Block);
        Assert.Equal(reason, first.Study!.Verdict);
        Assert.True(sim.SubmitArtwork(job.Brief, first.Study, true).Open);
        world = Reload(world, j => Assert.Equal(175, j["FormatVersion"]!.GetValue<int>()));
        sim = CampaignSimulator.ForLivePilot(world);
        Assert.Equal(offer, world.Career!.CurrentCommission!.Terms);
        Assert.Equal(wallet, world.PersonalBalance(artist));
        Assert.Equal(allowance - price, sim.ArtFunds(issuer));
        var revision = sim.PreviewArtwork(correct ? original :
            club ? original with { Position = -1 } : original with { Ink = DesignColour.Blue });
        Assert.Null(revision.Block);
        Assert.Equal(correct ? ArtVerdict.Approved : reason, revision.Study!.Verdict);
        Assert.Equal(1, revision.Study.Hours);
        var done = sim.SubmitArtwork(job.Brief, revision.Study, true);
        Assert.Throws<InvalidOperationException>(() => sim.SubmitArtwork(job.Brief, revision.Study, true));
        var final = Reload(world);
        var saved = Assert.Single(final.Career!.DesignCommissions!);
        Assert.Equal(correct ? ArtResult.Accepted : ArtResult.Rejected, saved.Closure!.Result);
        Assert.Equal(done.Closure, saved.Closure);
        Assert.Equal(cash, final.Organizations[offer.Client].Cash);
        Assert.Equal(offer.Hours + 1, final.Career.StudioHours(final.CurrentDate));
        Assert.Equal(wallet + (correct ? offer.ArtistPay : 0m), final.PersonalBalance(artist));
        Assert.Equal(allowance - (correct ? price : 0m), CampaignSimulator.ForLivePilot(final).ArtFunds(issuer));
        foreach (var record in new[] { saved.Brief, saved.Closure.Receipt })
        {
            var links = final.History.Single(e => e.Id == record).RelatedEntityIds;
            Assert.Contains(patron, links);
            Assert.Contains(offer.Client.Value, links);
        }
        var payment = Assert.Single(final.Transactions.Where(t => t.Id == saved.Closure.Payment));
        Assert.Equal(job.Account, payment.Source);
        if (correct)
        {
            var design = Assert.Single(final.StandDesigns);
            Assert.Equal(offer.Client, design.OwnerId);
            Assert.Equal(artist, design.DesignerId);
            Assert.Equal((artist.Value.ToString(), offer.ArtistPay), (payment.Destination, payment.Amount));
            if (club)
            {
                var share = Assert.Single(final.Transactions.Where(t => t.Id == saved.Closure.Share));
                Assert.Equal((offer.Contributor!.Value.Value.ToString(), 4m), (share.Destination, share.Amount));
            }
            else Assert.Null(saved.Closure.Share);
        }
        else
        {
            Assert.Empty(final.StandDesigns);
            Assert.Null(saved.Closure.Share);
            Assert.Equal((offer.FundingAccount, price, ArtCommission.Returned), (payment.Destination, payment.Amount, payment.Category));
        }
        Assert.Empty(final.Choreographies);
    }

    [Theory]
    [InlineData(ArtIssuer.Club, true)]
    [InlineData(ArtIssuer.Club, false)]
    [InlineData(ArtIssuer.Publisher, true)]
    [InlineData(ArtIssuer.Publisher, false)]
    public void Decline_or_withdraw_closes_one_fixture_across_issuers_once(ArtIssuer issuer, bool sign)
    {
        var (world, sim, artist) = Start();
        var notice = sim.DesignOffer(true, false)!;
        var terms = sim.DesignOffer(issuer == ArtIssuer.Publisher, false, issuer)!;
        Assert.Equal(notice.Fixture, terms.Fixture);
        var wallet = world.PersonalBalance(artist);
        var cash = world.Organizations[terms.Client].Cash;
        var count = world.Transactions.Count;
        var job = sim.AnswerDesignOffer(terms, sign);
        if (sign)
        {
            world = Reload(world);
            sim = CampaignSimulator.ForLivePilot(world);
            var closed = sim.WithdrawArtwork(job.Brief);
            Assert.Equal(ArtResult.Withdrawn, closed.Closure!.Result);
            var refund = world.Transactions.Single(t => t.Id == closed.Closure.Payment);
            Assert.Equal((job.Account, terms.FundingAccount, terms.Budget), (refund.Source, refund.Destination, refund.Amount));
        }
        else Assert.Null(job.Reserve);
        Assert.Throws<InvalidOperationException>(() => sim.WithdrawArtwork(job.Brief));
        Assert.Throws<InvalidOperationException>(() => sim.AnswerDesignOffer(notice, true));
        var restored = Reload(world);
        var next = CampaignSimulator.ForLivePilot(restored);
        foreach (var kind in new[] { ArtIssuer.Group, ArtIssuer.Club, ArtIssuer.Publisher })
            Assert.NotEqual(terms.Fixture, next.DesignOffer(kind != ArtIssuer.Club, false, kind)?.Fixture);
        Assert.Equal(ArtBrief.AnnualLimit(issuer), next.ArtFunds(issuer));
        Assert.Equal(count + (sign ? 2 : 0), restored.Transactions.Count);
        Assert.Equal(cash, restored.Organizations[terms.Client].Cash);
        Assert.Equal(wallet, restored.PersonalBalance(artist));
        Assert.Empty(restored.StandDesigns);
    }

    [Theory]
    [InlineData(ArtIssuer.Club)]
    [InlineData(ArtIssuer.Publisher)]
    public void Two_paid_jobs_exhaust_one_patrons_allowance_until_the_next_year(ArtIssuer issuer)
    {
        var (world, sim, _) = Start();
        var other = issuer == ArtIssuer.Club ? ArtIssuer.Publisher : ArtIssuer.Club;
        var start = world.CurrentDate;
        var remaining = ArtBrief.AnnualLimit(issuer);
        for (int i = 0; i < 2; i++)
        {
            if (i == 1) sim.AdvanceTo(start.AddDays(27));
            var offer = sim.DesignOffer(issuer == ArtIssuer.Publisher, false, issuer)!;
            Assert.NotNull(offer);
            var cash = world.Organizations[offer.Client].Cash;
            var job = sim.AnswerDesignOffer(offer, true);
            var proof = PatronProof(issuer) with { Title = $"Edition {i}", Shape = i == 0 ? ArtMotif.Band : ArtMotif.Wedge };
            var study = sim.PreviewArtwork(proof);
            Assert.Null(study.Block);
            Assert.Equal(ArtVerdict.Approved, study.Study!.Verdict);
            sim.SubmitArtwork(job.Brief, study.Study, true);
            remaining -= offer.Budget;
            world = Reload(world);
            sim = CampaignSimulator.ForLivePilot(world);
            Assert.Equal(cash, world.Organizations[offer.Client].Cash);
            Assert.Equal(remaining, sim.ArtFunds(issuer));
            Assert.Equal(ArtBrief.AnnualLimit(other), sim.ArtFunds(other));
        }
        // A third home fixture is still in the notice window. Only one desk ran out of funding.
        Assert.NotNull(sim.DesignOffer(other == ArtIssuer.Publisher, false, other));
        Assert.Null(sim.DesignOffer(issuer == ArtIssuer.Publisher, false, issuer));
        Assert.InRange(remaining, 0m, 5m);
        var original = world.Career!.DesignCommissions![0].Terms;
        sim.AdvanceTo(new DateOnly(start.Year + 1, 1, 1));
        world = Reload(world);
        sim = CampaignSimulator.ForLivePilot(world);
        Assert.Equal(ArtBrief.AnnualLimit(issuer), sim.ArtFunds(issuer));
        Assert.Equal(original, world.Career!.DesignCommissions![0].Terms);
        Assert.Equal(2, world.Transactions.Count(t => t.Source == original.FundingAccount && t.Category == ArtCommission.Held));
    }

    [Fact]
    public void A_poor_beneficiary_cannot_fund_its_own_brief_but_can_receive_patron_art()
    {
        var (world, sim, artist) = Start();
        var side = world.Characters[artist].ClubAffinity;
        foreach (var g in world.Organizations.Values.Where(g => g.ClubId == side).ToArray())
            world.Organizations[g.Id] = g with { Cash = 0 };
        Assert.Null(sim.DesignOffer(true, false));
        var offer = sim.DesignOffer(false, false, ArtIssuer.Club)!;
        var job = sim.AnswerDesignOffer(offer, true);
        sim.SubmitArtwork(job.Brief, sim.PreviewArtwork(Motif).Study!, true);
        Assert.Equal(0m, world.Organizations[offer.Client].Cash);
        Assert.Equal(offer.Client, Assert.Single(world.StandDesigns).OwnerId);
        Assert.Empty(world.Choreographies);
    }

    [Fact]
    public void Group_notices_keep_the_old_format_and_cannot_be_relabelled_as_an_outside_payment()
    {
        var (world, sim, _) = Start();
        var local = sim.AnswerDesignOffer(sim.DesignOffer(false, false)!, true);
        var loaded = Reload(world, j =>
        {
            Assert.Equal(65, j["FormatVersion"]!.GetValue<int>());
            var terms = j["PersonalCareer"]!["DesignCommissions"]![0]!["Terms"]!.AsObject();
            Assert.False(terms.ContainsKey("Issuer"));
            Assert.False(terms.ContainsKey("Patron"));
        });
        var old = loaded.Career!.CurrentCommission!.Terms;
        Assert.Equal(ArtIssuer.Group, old.Issuer);
        Assert.Null(old.Patron);
        Assert.Equal(local.Terms.Client.Value.ToString(), old.FundingAccount);
        var resumed = CampaignSimulator.ForLivePilot(loaded);
        resumed.WithdrawArtwork(local.Brief);
        var foreign = resumed.AnswerDesignOffer(resumed.DesignOffer(true, false, ArtIssuer.Publisher)!, true);
        resumed.WithdrawArtwork(foreign.Brief);
        var debit = loaded.Transactions.FindIndex(t => t.Id == foreign.Reserve);
        var credit = loaded.Transactions.FindIndex(t => t.Source == foreign.Account);
        Assert.True(debit >= 0 && credit >= 0);
        static JsonObject Client(JsonObject j) => j["PersonalCareer"]!["DesignCommissions"]![1]!["Terms"]!.AsObject();
        void Fail(Action<JsonObject> alter) => Assert.Throws<InvalidDataException>(() => Reload(loaded, alter));
        Reload(loaded);
        Fail(j => j["FormatVersion"] = 174);
        Fail(j => Client(j)["Issuer"] = (int)ArtIssuer.Club);
        Fail(j => Client(j)["Patron"] = foreign.Terms.Client.Value);
        Fail(j => Client(j).Remove("Patron"));
        Fail(j => Client(j).Remove("Issuer"));
        Fail(j => Client(j)["Pitch"] = (int)ArtMotif.Wedge);
        Fail(j => j["Transactions"]![debit]!["Source"] = old.FundingAccount);
        Fail(j => j["Transactions"]![credit]!["Destination"] = old.FundingAccount);
        Fail(j => j["Transactions"]![credit]!["Amount"] = foreign.Terms.Budget + 1);
    }
}

using Terrace.Application;
using Terrace.Core;

namespace Terrace.Simulation.Tests;

public sealed class RegionalPortraitTests
{
    [Fact]
    public void Local_and_intake_subjects_do_not_share_choices_between_seeds_or_claim_fixed_plates()
    {
        var project=SandboxFactory.Example();
        var world=SandboxFactory.Create(project,99);
        var other=SandboxFactory.Create(project,2026);
        var id=new CharacterId(project.Countries.First().Key("founder",1));
        var key=CircuitPortraitChoices.Subject(world,id);
        Assert.True(CircuitPortraitChoices.IsScoped(key));
        Assert.NotEqual(key,CircuitPortraitChoices.Subject(other,id));
        var alternatives=new CircuitPortraitChoices();
        Assert.True(alternatives.TrySet(key,267));
        Assert.Equal(267,alternatives.Resolve(key)!.Number);
        Assert.Null(alternatives.Resolve(id));
        Assert.Null(alternatives.Resolve(CircuitPortraitChoices.Subject(other,id)));
        var sim=Terrace.Simulation.CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2027,9,1));
        var next=world.Characters.Values.Single(c=>c.ClubAffinity==world.Characters[id].ClubAffinity &&
            c.Provenance==DataProvenance.Simulated);
        var fresh=CircuitPortraitChoices.Subject(world,next.Id);
        Assert.True(CircuitPortraitChoices.IsScoped(fresh));
        Assert.False(alternatives.TrySet(fresh,267));
        Assert.False(alternatives.TrySet(fresh,59));
        Assert.True(alternatives.TrySet(key,0));
        Assert.Null(alternatives.Resolve(key));
        Assert.True(alternatives.TrySet(fresh,267));
        Assert.Equal(267,alternatives.Resolve(fresh)!.Number);
        Assert.Equal(default,CircuitPortraitChoices.Subject(world,new CharacterId(Guid.Empty)));
    }

    [Fact]
    public void Archive_readers_have_three_unique_plates_outside_every_prior_assignment()
    {
        var world=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,ArchiveLetter.Home.Group);
        var known=Enumerable.Range(1,360).Select(i=>new SupporterRegister(17,i).Illustration?.Sha256)
            .OfType<string>().Concat(CircuitPortraitChoices.Alternatives.Select(a=>a.Sha256)).ToHashSet();
        Assert.Equal(360,known.Count);
        CharacterId[] crew=[ArchiveLetter.Curator,ArchiveLetter.Printer,ArchiveLetter.Reader];
        var options=new CircuitPortraitChoices();
        for(int i=0;i<crew.Length;i++)
        {
            var id=crew[i];
            Assert.Equal(default,CircuitPortraitChoices.Subject(world,id));
            world.Characters.Add(id,ArchiveLetter.Resident(id));
            Assert.Equal(id,CircuitPortraitChoices.Subject(world,id));
            var art=Assert.IsType<SupporterRegister.CircuitPrint>(SupporterRegister.FilePhoto(id,world)?.Illustration);
            Assert.Equal(361+i,art.Number);
            Assert.Equal(id.Value,art.Founder);
            Assert.True(known.Add(art.Sha256));
            Assert.True(art.ReleaseAllowed is false);
            Assert.Equal(art,options.Resolve(id));
            Assert.False(options.TrySet(crew[(i+1)%3],art.Number));
        }
    }

    [Fact]
    public void Berezina_founders_keep_their_own_files_and_cannot_take_a_private_alternative_twice()
    {
        var world=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,null);
        var all=Enumerable.Range(1,264).Select(i=>new SupporterRegister(17,i).Illustration!.Sha256)
            .Concat(CircuitPortraitChoices.Alternatives.Select(a=>a.Sha256)).ToHashSet();
        Assert.Equal(312,all.Count);
        var choices=new CircuitPortraitChoices();
        var plates=new HashSet<int>();
        foreach(var option in CircuitStarts.CountryOptions(CircuitStarts.Belarus))
        {
            var sources=new HashSet<string>();
            foreach(var id in world.Organizations[option.Group].Members.Keys)
            {
                var photo=Assert.IsType<SupporterRegister>(SupporterRegister.FilePhoto(id,world));
                Assert.Equal(photo,SupporterRegister.FilePhoto(id,7));
                var art=Assert.IsType<SupporterRegister.CircuitPrint>(photo.Illustration);
                Assert.Equal(id.Value,art.Founder);
                Assert.True(art.ReleaseAllowed is false);
                Assert.True(all.Add(art.Sha256));
                Assert.True(plates.Add(art.Number));
                Assert.True(sources.Add(art.Artwork[..^4]));
                Assert.Equal(id,CircuitPortraitChoices.Subject(world,id));
                Assert.True(choices.TrySet(id,art.Number));
                Assert.False(choices.TrySet(id,art.Number==313 ? 314 : 313));
                Assert.Equal(art,choices.Resolve(id));
            }
        }
        Assert.Equal(Enumerable.Range(313,48),plates.Order());
        var first=StandCompact.Charters.Values.First();
        var original=choices.Resolve(first.Founder(0));
        Assert.True(choices.TrySet(first.Founder(0),265));
        Assert.False(choices.TrySet(first.Founder(1),265));
        Assert.Equal(265,choices.Resolve(first.Founder(0))!.Number);
        Assert.True(choices.TrySet(first.Founder(0),original!.Number));
        Assert.Equal(original,choices.Resolve(first.Founder(0)));
        Assert.Equal(ArchiveLetter.Curator.Value,new SupporterRegister(17,361).Illustration!.Founder);
        Assert.NotNull(new SupporterRegister(17,484).Illustration);
        Assert.Null(new SupporterRegister(17,495).Illustration);
    }

    [Theory]
    [InlineData(CircuitStarts.Bosnia,364,56)]
    [InlineData(CircuitStarts.Spain,420,64)]
    public void Regional_plates_cover_all_founders_without_displacing_a_choice_or_an_older_plate(
        string key,int first,int count)
    {
        var world=CircuitStarts.CreateCountry(key,99,null);
        var known=Enumerable.Range(1,first-1).Select(i=>new SupporterRegister(17,i).Illustration?.Sha256)
            .OfType<string>().Concat(CircuitPortraitChoices.Alternatives.Select(a=>a.Sha256)).ToHashSet();
        Assert.Equal(first-1,known.Count);
        var choices=new CircuitPortraitChoices();
        var numbers=new HashSet<int>();
        foreach(var entry in CircuitStarts.CountryOptions(key))
        {
            var sources=new HashSet<string>();
            foreach(var id in world.Organizations[entry.Group].Members.Keys)
            {
                var art=Assert.IsType<SupporterRegister.CircuitPrint>(SupporterRegister.FilePhoto(id,world)?.Illustration);
                Assert.Equal(id.Value,art.Founder);
                Assert.Equal(art,SupporterRegister.FilePhoto(id,2026)?.Illustration);
                Assert.Equal(art,choices.Resolve(id));
                Assert.Equal(id,CircuitPortraitChoices.Subject(world,id));
                Assert.True(numbers.Add(art.Number) && known.Add(art.Sha256) && sources.Add(art.Artwork[..^4]));
                Assert.True(art.ReleaseAllowed is false);
                Assert.False(choices.TrySet(id,art.Number==first ? first+1 : first));
                Assert.True(choices.TrySet(id,272));
                Assert.Equal(272,choices.Resolve(id)!.Number);
                Assert.True(choices.TrySet(id,art.Number));
                Assert.Equal(art,choices.Resolve(id));
            }
        }
        Assert.Equal(Enumerable.Range(first,count),numbers.Order());
    }

    [Theory]
    [InlineData(CircuitStarts.Germany, 207, 48)]
    [InlineData(CircuitStarts.Serbia, 57, 19)]
    public void The_same_founders_keep_the_same_illustrations_across_country_and_linked_starts(
        string key, int people, int groups)
    {
        var country = CircuitStarts.CreateCountry(key, 2026, null);
        var linked = CircuitStarts.CreateLinked(99, country.SelectedOrganizationId);
        var options = CircuitStarts.CountryOptions(key);
        Assert.Equal(groups, options.Count);
        var casts = new HashSet<CharacterId>();
        foreach (var option in options)
        {
            var collections = new HashSet<string>();
            foreach (var id in country.Organizations[option.Group].Members.Keys)
            {
                Assert.True(casts.Add(id));
                Assert.True(linked.Organizations[option.Group].Members.ContainsKey(id));
                var file = Assert.IsType<SupporterRegister>(SupporterRegister.FilePhoto(id, country.RandomSeed));
                Assert.Equal(file, SupporterRegister.FilePhoto(id, linked.RandomSeed));
                Assert.Equal(file, SupporterRegister.Find(id));
                Assert.False(SupporterRegister.IsEarlierFile(id));
                Assert.Null(SupporterRegister.IntakeYear(id));
                Assert.Null(file.SinglePrint);
                var art = Assert.IsType<SupporterRegister.CircuitPrint>(file.Illustration);
                Assert.Equal(id.Value, art.Founder);
                Assert.Equal(art.Number, file.Cell);
                Assert.Equal(SupporterRegister.CircuitIllustrations, file.Sheet);
                Assert.True(art.ReleaseAllowed is false);
                Assert.Matches("^[a-z_]+_(00[1-9]|0[12][0-9]|03[0-2])$", art.Artwork);
                Assert.Matches("^[A-F0-9]{64}$", art.Sha256);
                Assert.True(collections.Add(art.Artwork[..^4]));
            }
        }
        Assert.Equal(people, casts.Count);
    }

    [Fact]
    public void Every_linked_founder_has_a_distinct_internal_plate_and_unknown_ids_never_wrap()
    {
        var linked = CircuitStarts.CreateLinked(99, null);
        var art = CircuitStarts.LinkedOptions().SelectMany(o => linked.Organizations[o.Group].Members.Keys)
            .Select(id => Assert.IsType<SupporterRegister.CircuitPrint>(SupporterRegister.Find(id)?.Illustration)).ToArray();
        Assert.Equal(264, art.Length);
        Assert.Equal(264, art.Select(f => f.Founder).Distinct().Count());
        Assert.Equal(264, art.Select(f => f.Sha256).Distinct().Count());
        Assert.Equal(264, art.Select(f => f.Artwork).Distinct().Count());
        Assert.Equal(Enumerable.Range(1, 264), art.Select(f => f.Number).Order());
        Assert.DoesNotContain(art, f => f.Artwork.StartsWith("global_", StringComparison.Ordinal));
        var old = Enumerable.Range(1, 72).Select(i => new SupporterRegister(SupporterRegister.FounderSingles, i).SinglePrint)
            .OfType<SupporterRegister.FounderPrint>().Select(f => f.Sha256);
        Assert.Empty(art.Select(f => f.Sha256).Intersect(old));
        foreach (int tail in new[] { 10099, 10103, 11999, 20099, 24899, 24900 })
            Assert.Null(SupporterRegister.Find(new CharacterId(Guid.Parse($"30000000-0000-0005-0000-{tail:x12}"))));
        foreach (int i in new[] { -1, 0, 265, int.MaxValue })
            Assert.Null(new SupporterRegister(SupporterRegister.CircuitIllustrations, i).Illustration);
    }
}

public sealed class CircuitPortraitChoiceTests
{
    [Fact]
    public void Alternate_art_is_private_to_one_founder_and_the_original_can_always_be_restored()
    {
        var world = CircuitStarts.CreateLinked(99, null);
        var roster = CircuitStarts.LinkedOptions().SelectMany(o => world.Organizations[o.Group].Members.Keys).ToArray();
        var primary = roster.Select(id => SupporterRegister.Find(id)!.Value.Illustration!).ToArray();
        var choices = new CircuitPortraitChoices();
        var options = CircuitPortraitChoices.Alternatives.ToArray();
        Assert.Equal(48, options.Length);
        Assert.Equal(312, primary.Select(p => p.Sha256).Concat(options.Select(p => p.Sha256)).Distinct().Count());
        Assert.Equal(312, primary.Select(p => p.Artwork).Concat(options.Select(p => p.Artwork)).Distinct().Count());
        Assert.All(options, option =>
        {
            Assert.True(option.ReleaseAllowed is false);
            Assert.DoesNotContain("global_", option.Artwork);
            Assert.InRange(option.Number, 265, 312);
        });
        var used = options[0];
        Assert.True(choices.TrySet(roster[0], used.Number));
        Assert.False(choices.TrySet(roster[1], used.Number));
        Assert.False(choices.TrySet(roster[0], primary[1].Number));
        Assert.Equal(primary[1], choices.Resolve(roster[1]));
        Assert.Equal(used.Sha256, choices.Resolve(roster[0])!.Sha256);
        Assert.Equal(roster[0].Value, choices.Resolve(roster[0])!.Founder);
        Assert.Equal(primary[0], SupporterRegister.Find(roster[0])!.Value.Illustration);
        Assert.True(choices.TrySet(roster[0], primary[0].Number));
        Assert.Equal(primary[0], choices.Resolve(roster[0]));
        Assert.True(choices.TrySet(roster[1], used.Number));
        Assert.False(choices.TrySet(default, options[1].Number));
        Assert.Null(choices.Resolve(default));
        Assert.False(choices.TrySet(new CharacterId(Guid.Parse("30000000-0000-0005-0000-000000000064")), options[1].Number));
        Assert.False(choices.TrySet(roster[0], 313));
        Assert.False(choices.TrySet(roster[0], -1));
    }
}

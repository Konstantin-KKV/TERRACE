using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ChapterIdea(bool Personal,Guid Owner,Guid Target,EventId Source);

public sealed partial class CampaignSimulator
{
    // One point of view at a time. The museum sees the accession, never the
    // supporter's album, private note or work agreement.
    public IReadOnlyList<LifeChapter> MyChapters()
    {
        if (_world.Career is { IsPersonalMode:true } career)
            return LifeChapter.Read(_world,career.CharacterId.Value,true).ToList();
        return _world.SelectedOrganizationId is { } id && IsPlayerControlled(id)
            ? LifeChapter.Read(_world,id.Value,false).ToList() : [];
    }

    public ChapterIdea? SuggestChapter()
    {
        var chapters = MyChapters();
        if (chapters.Any(c => !c.Closed)) return null;
        var used = chapters.Select(c => c.Target).ToHashSet();
        if (_world.Career is { IsPersonalMode:true } career)
        {
            var interest = career.Aims?.LastOrDefault();
            if (interest != null && interest.Aim is not (CareerAim.Grounds or CareerAim.Archive or CareerAim.Return))
                return null;
            var club = GetCharacter(career.CharacterId).ClubAffinity;
            var matches = UpcomingPersonalFixtures().Where(f => !used.Contains(f.Id.Value) &&
                f.Kind == FootballFixtureKind.Club && _world.GroundIdOf(f).HasValue);
            if (interest?.Aim is CareerAim.Grounds or CareerAim.Return)
            {
                var old = _world.PassportStamps.Where(s => s.CharacterId == career.CharacterId)
                    .Select(s => s.FixtureId).ToHashSet();
                var visited = _world.Fixtures.Where(f => old.Contains(f.Id)).Select(_world.GroundIdOf).ToHashSet();
                matches = matches.Where(f => visited.Contains(_world.GroundIdOf(f)) == (interest.Aim == CareerAim.Return));
            }
            else if (interest == null && career.Opening == CareerOpening.Carer)
                matches = matches.OrderByDescending(f => f.HomeClubId == club);
            var fixture = matches.FirstOrDefault();
            return fixture == null ? null : new(true,career.CharacterId.Value,fixture.Id.Value,interest?.Record ?? career.StartedId);
        }

        if (_world.SelectedOrganizationId is not { } owner || !IsPlayerControlled(owner) || _world.IsDissolved(owner)) return null;
        // First draw attention to a new gift. An ordinary community souvenir
        // offers a route for groups without a player or any ticket donations.
        var stock = MuseumTicketsOf(owner).OrderByDescending(t => t.Acquired).Select(t => t.Id)
            .Concat(_world.Collectibles.Where(o => o.OwnerId == owner).OrderBy(o => o.AcquiredOn).Select(o => o.Id.Value));
        var onView = MuseumExhibitionsOf(owner).Where(e => e.ClosedOn == null).SelectMany(e => e.ArtifactIds).ToHashSet();
        if (CurrentHeadquartersCase(owner) is { } shelf) onView.Add(shelf.Item);
        foreach (var item in stock)
            if (!used.Contains(item) && !onView.Contains(item) && _world.CabinetSource(owner,item) is { } original)
                return new(false,owner.Value,item,original.Source);
        return null;
    }

    public void StartChapter(ChapterIdea idea) => DecideProposal(idea,true);
    public void DeclineChapter(ChapterIdea idea) => DecideProposal(idea,false);

    private void DecideProposal(ChapterIdea idea,bool accept)
    {
        if (idea == null || idea != SuggestChapter())
            throw new InvalidOperationException("The selected archive proposal is no longer available.");
        var note = LifeChapter.Note(idea.Personal,_world.CurrentDate,!accept ? LifeChapter.Passed : idea.Personal ? LifeChapter.Album : LifeChapter.Collection,
            [idea.Owner,idea.Target,idea.Source.Value]);
        _world.History.Add(note);
    }

    public void ChangeChapter(EventId latest,ChapterAction action)
    {
        if (MyChapters().LastOrDefault() is not { } item || latest != item.Latest.Id || !item.CanChange(action))
            throw new InvalidOperationException("The archive project has changed.");
        List<Guid> refs = [item.Owner,item.Opening.Value,latest.Value];
        if (action == ChapterAction.File)
        {
            if (item.Progress(_world).Evidence is not { Length: >0 } proof)
                throw new InvalidOperationException("The supporting records have not been earned.");
            refs.AddRange(proof.Select(h => h.Value));
        }
        var type = action switch
        {
            ChapterAction.Pause => LifeChapter.Paused, ChapterAction.Resume => LifeChapter.Continued,
            ChapterAction.Leave => LifeChapter.Stopped, ChapterAction.File => LifeChapter.Filed,
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
        _world.History.Add(LifeChapter.Note(item.Personal,_world.CurrentDate,type,refs.ToArray()));
    }
}

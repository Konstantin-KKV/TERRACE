using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Run after the ordinary attendance, gift, room and museum loaders. The
    // chapter controls the links only. It never grants any of those records.
    private static void ValidateChapters(WorldState world,int version)
    {
        bool any = world.History.Any(h => LifeChapter.IsRecord(h.Type));
        if (any ? version < LifeChapterVersion : version == LifeChapterVersion)
            throw new InvalidDataException("A chapter and its save format disagree.");
        if (!any) return;
        var index = IndexFor(world);
        var open = new Dictionary<Guid,LifeChapter>();
        var subjects = new HashSet<(Guid Owner,Guid Item)>();
        var seen = new HashSet<EventId>();
        var aim = world.Career?.StartedId;
        foreach (var h in world.History)
        {
            if (h.Type == CareerAimEntry.Evidence) aim = h.Id;
            if (!LifeChapter.IsRecord(h.Type))
            {
                seen.Add(h.Id);
                continue;
            }
            var refs = h.RelatedEntityIds.ToArray();
            if (refs.Length < 3 || h.Date > world.CurrentDate || h.Provenance != DataProvenance.Simulated ||
                h.Description != LifeChapter.Text(h.Type) || index.History[h.Id].Count != 1)
                throw new InvalidDataException("Unknown or repeated chapter evidence.");
            var actor = refs[0];
            bool personal = h.RestrictedTo is { Count:0 };
            if ((!personal && (h.RestrictedTo is not { Count:1 } || !h.RestrictedTo.Contains(new(actor)))) ||
                h.Id != LifeChapter.Note(personal,h.Date,h.Type,refs).Id)
                throw new InvalidDataException("Invalid chapter author, day or audience.");
            open.TryGetValue(actor,out var previous);
            if (previous != null && previous.Latest.Date > h.Date)
                throw new InvalidDataException("Chapter events are out of sequence.");
            bool Earlier(EventId id) => seen.Contains(id) && index.History[id] is [{ } prior] && prior.Date <= h.Date;
            if (h.Type is LifeChapter.Album or LifeChapter.Collection or LifeChapter.Passed)
            {
                var source = new EventId(refs[2]);
                if (previous is { Closed:false } || refs.Length != 3 || !subjects.Add((actor,refs[1])) ||
                    !Earlier(source) || (h.Type != LifeChapter.Passed && personal != (h.Type == LifeChapter.Album)))
                    throw new InvalidDataException("Duplicate or unsupported chapter start.");
                if (personal)
                {
                    if (world.Career is not { } career || actor != career.CharacterId.Value || aim != source ||
                        (source != career.StartedId && career.Aims?.Any(a => a.Record == source &&
                            a.Aim is CareerAim.Grounds or CareerAim.Archive or CareerAim.Return) != true) ||
                        index.Fixtures[new FixtureId(refs[1])] is not [{ Kind:FootballFixtureKind.Club } game] ||
                        game.Date <= h.Date || world.GroundIdOf(game) == null ||
                        world.SupporterVenueOf(world.Characters[career.CharacterId].ClubAffinity,game) == null)
                        throw new InvalidDataException("The selected fixture or ambition does not belong to this career.");
                }
                else if (world.CabinetSource(new(actor),refs[1]) is not { } accession ||
                    accession.Source != source || accession.Acquired > h.Date)
                    throw new InvalidDataException("The display has no original acquisition.");
                open[actor] = new(personal,actor,refs[1],source,h.Id,h,LifeChapter.ActionFor(h.Type));
            }
            else
            {
                var action = LifeChapter.ActionFor(h.Type);
                if (previous == null || previous.Personal != personal || !previous.CanChange(action) ||
                    refs[1] != previous.Opening.Value || refs[2] != previous.Latest.Id.Value ||
                    action != ChapterAction.File && refs.Length != 3)
                    throw new InvalidDataException("Unexpected chapter decision.");
                var next = previous with { Latest = h,State = action };
                if (action == ChapterAction.File && (next.Progress(world).Evidence is not { Length: >0 } proof ||
                    !refs.Skip(3).SequenceEqual(proof.Select(i => i.Value)) || proof.Any(id => !Earlier(id))))
                    throw new InvalidDataException("A finished project needs its earned receipts.");
                open[actor] = next;
            }
            seen.Add(h.Id);
        }
    }
}

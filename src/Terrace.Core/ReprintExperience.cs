namespace Terrace.Core;

/// <summary>Two public performances of the same captioned plate. Only the
/// non-political programme hearing identifies who asked for an explanation.</summary>
public sealed record ReprintExperience(EventId Earlier, EventId Explained, CharacterId[] Returning)
{
    // At load time the caller supplies the original electorate and credited
    // names. Never reconstruct old votes from today's roster, beliefs or player.
    public static ReprintExperience? From(WorldState world, MotifReview motion, SymbolRecord[] marks,
        IReadOnlySet<CharacterId> volunteers)
    {
        if (motion.Motion != MotifMotion.AsDrawn || volunteers.Count == 0 ||
            !TerraceMandate.Signed(marks) || marks.Any(m => m.Id == SymbolRegistry.HeritageFlag ||
                m.Kind is SymbolKind.Club or SymbolKind.Country or SymbolKind.Association)) return null;
        var season = world.Seasons.FirstOrDefault(s => s.FixtureIds.Contains(motion.Fixture));
        if (season == null) return null;
        var prints = world.Choreographies.Where(c => c.OrganizationId == motion.Owner &&
                c.Design?.DesignId == motion.Design && c.Outcome != null && c.Outcome.ResolvedOn < motion.Day &&
                season.FixtureIds.Contains(c.FixtureId))
            .OrderByDescending(c => c.Outcome!.ResolvedOn).ThenBy(c => c.FixtureId.Value).Take(2).ToArray();
        if (prints.Length != 2) return null;

        MotifReview? Approval(Choreography order) =>
            order.Cancellation == null && order.Design?.Revision == motion.Revision &&
            order.Outcome is { Result: ChoreographyResult.Complete, OrganizerParticipants.Count: > 0 } &&
            world.LastReview(motion.Owner, order.FixtureId, motion.Artwork) is
                { Caption: true, Verdict: MotifVerdict.Accepted } vote && vote.Ground == motion.Ground
                ? vote : null;
        if (Approval(prints[0]) is not { Motion: MotifMotion.Programme } note || Approval(prints[1]) == null)
            return null;
        var recent = prints[0].Outcome!;
        var earlier = prints[1].Outcome!;
        if (earlier.ResolvedOn >= recent.ResolvedOn ||
            world.MotifReviews.Any(m => m.Reprint?.Explained == recent.HistoryId)) return null;

        // Both workers must still be at the table. The previous vote on the
        // illustration is public. Who backed an earlier appeal stays private.
        var together = earlier.OrganizerParticipants.Intersect(recent.OrganizerParticipants)
            .Intersect(motion.Voices.Select(v => v.Voter)).ToHashSet();
        if (!note.Voices.Any(v => v.Position == MotifPosition.Back && together.Contains(v.Voter))) return null;
        var returning = note.Voices.Where(v => v.Position == MotifPosition.Explain &&
                together.Contains(v.Voter) && volunteers.Contains(v.Voter))
            .Select(v => v.Voter).OrderBy(id => id.Value).ToArray();
        return returning.Length > 0 ? new(earlier.HistoryId, recent.HistoryId, returning) : null;
    }
}

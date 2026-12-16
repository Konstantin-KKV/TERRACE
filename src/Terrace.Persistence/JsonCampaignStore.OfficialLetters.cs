using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void RestoreOfficialLetters(WorldState world, CampaignSnapshot snapshot)
    {
        var saved = snapshot.OfficialLetters;
        int expected = saved?.Count ?? 0;
        var receipts = world.History.Select((item,index) => (item,index))
            .Where(x => x.item.Type is OfficialStatement.Published or OfficialStatement.Reply).ToArray();
        if (receipts.Length != expected || snapshot.FormatVersion == OfficialLettersFormatVersion && expected == 0
            || saved is { Count: 0 } || expected > 0 && snapshot.FormatVersion < OfficialLettersFormatVersion)
            throw new InvalidDataException("Official statements require the original signed editions and format.");
        if (saved == null) return;
        var file = new OfficialPressFile(world);
        DateOnly previous = default;
        for (var i = 0; i < saved.Count; ++i)
        {
            var mail = saved[i];
            var (entry,position) = receipts[i];
            if (mail?.Statement is not { Subject: { } source } published || mail.Delivered == null
                || published.Issued < previous || published.Id != entry.Id || entry.RestrictedTo != null
                || entry.Provenance != DataProvenance.Simulated || entry.Date != published.Issued
                || !world.Characters.ContainsKey(published.Signer)
                || file.Compose(published.Owner,published.Signer,source.Source,published.Citation?.Source,
                    published.Issued,position) is not { } verified
                || verified.Statement != published || verified.Appointment != mail.Appointment
                || !verified.Delivered.SequenceEqual(mail.Delivered))
                throw new InvalidDataException("An official response disagrees with its office, dated sources or actual audience.");
            var proof = published.Receipt();
            if (entry.Type != proof.Type || entry.Description != proof.Description
                || !entry.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("The public statement was rewritten or discloses extra evidence.");
            previous = published.Issued;
            world.OfficialLetters.Add(verified);
        }
    }
}

using Terrace.Core;

namespace Terrace.Simulation;

// A short index of the two groups' shared letters. Event and payment records
// in the host's internal ledger are deliberately outside this projection.
public sealed record ExhibitionMail(EventId Source,DateOnly On,string Kind,OrganizationId Host,
    OrganizationId Guest,CharacterId Sender,EventId Opening);

public sealed partial class CampaignSimulator
{
    private HistoricalEvent? DeclineRecord(MuseumLetter letter)
    {
        if (!letter.Is(MuseumCollaborationInvitedHistoryType) ||
            MuseumInvitationDecision(letter) is not {ResolvedOn:{} day,SelectedChoiceId:MuseumCollaborationPolicy.Decline} answer)
            return null;
        return _world.History.FirstOrDefault(e=>e.Type=="EventResolved" && e.Date==day &&
            e.RelatedEntityIds.SequenceEqual([answer.Id.Value,letter.Owner.Value,letter.Record.Id.Value,letter.Partner.Value])
            && IsHistoryVisibleTo(e,letter.Owner) && IsHistoryVisibleTo(e,letter.Partner));
    }

    private ExhibitionMail? IndexLetter(MuseumLetter letter,IReadOnlyList<MuseumLetter> letters)
    {
        var original=letters.FirstOrDefault(l=>l.Record.Id.Value==letter.ContactRecordId &&
            l.Is(MuseumExhibitionContactHistoryType) && l.Owner==letter.Owner && l.Partner==letter.Partner);
        if (original==null) return null;
        return new(letter.Record.Id,letter.Record.Date,letter.Record.Type,letter.Owner,letter.Partner,
            new CharacterId(original.Ids[3]),new EventId(original.Ids[2]));
    }

    public ExhibitionMail? ExhibitionMailFor(OrganizationId observer,EventId record)
    {
        var letters=MuseumLetters();
        var letter=letters.FirstOrDefault(l=>l.Record.Id==record && (l.Owner==observer || l.Partner==observer));
        return letter==null ? null : IndexLetter(letter,letters);
    }

    public HistoricalEvent? PreviousExhibitionAnswer(OrganizationId owner,TriggeredEventId invitation)
    {
        if (!IsPlayerControlled(owner)) return null;
        var contacts=MuseumExhibitionContactsOf(owner);
        var latest=contacts.FirstOrDefault(c=>c.OwnerId==owner && c.InvitationId==invitation);
        if (latest==null) return null;
        var older=contacts.TakeWhile(c=>c.Id!=latest.Id).LastOrDefault(c=>c.OwnerId==owner &&
            c.PartnerId==latest.PartnerId && c.ProgramId!=latest.ProgramId &&
            c.Status is MuseumContactStatus.Declined or MuseumContactStatus.Held or MuseumContactStatus.Missed);
        if (older==null) return null;
        if (older.OutcomeHistoryId is {} outcome)
            return _world.History.FirstOrDefault(h=>h.Id==outcome && IsHistoryVisibleTo(h,owner) && h.Date<=latest.On);
        var note=MuseumLetters().FirstOrDefault(l=>l.Is(MuseumCollaborationInvitedHistoryType) &&
            l.Owner==owner && l.Partner==latest.PartnerId && l.ContactRecordId==older.Id.Value);
        return note==null || DeclineRecord(note) is not {} reply || reply.Date>latest.On ? null : reply;
    }
}

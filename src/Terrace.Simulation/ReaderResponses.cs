using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ReaderOptions(EventId Letter,FixtureId Fixture,DateOnly Today,EventId? Correction,
    bool CanWrite,OrganizationId? Meeting);
public sealed record BoardReply(EventId Letter,DateOnly On,string Byline,string? Copy,EventId? Correction,
    ReaderReaction? Reaction=null)
{
    public static BoardReply? Public(ReaderResponse? answer,string byline) =>
        answer is {Meeting:null} line && (line.Copy!=null || line.Reaction!=null)
            ? new(line.Letter,line.Day,byline,line.Copy,line.Correction,line.Reaction) : null;
}

public sealed partial class CampaignSimulator
{
    // A player's mute is a reading preference. It cannot remove a public letter for other readers.
    public void MuteReader(CharacterId reader,bool muted)
    {
        var career=ActiveCareer();
        if (career.Press?.Reports.Any(r=>r.Post?.Reply?.Reader==reader)!=true)
            throw new InvalidOperationException("There is no public letter from this reader.");
        if (career.Muted(reader)==muted) return;
        if (muted) (career.MutedReaders??=[]).Add(reader);
        else if (career.MutedReaders!.Remove(reader) && career.MutedReaders.Count==0) career.MutedReaders=null;
    }

    public BoardReply? PublishedResponse(EventId letter)
    {
        if (_world.Career is not {Press:{ } book} career ||
            career.ResponseTo(letter) is not {Meeting:null} line) return null;
        var report=book.Reports.Single(r=>r.Post?.Reply?.Id==letter);
        return BoardReply.Public(line,report.Byline);
    }

    public ReaderOptions? ReaderChoices(FixtureId fixture)
    {
        var career=ActiveCareer();
        var report=career.Press?.Reports.Find(r=>r.Fixture==fixture);
        var day=_world.CurrentDate;
        if (report?.Post?.Reply is not { } reply || career.ResponseTo(reply.Id)!=null ||
            career.Muted(reply.Reader) || day.DayNumber-reply.Day.DayNumber is <0 or >ReaderResponse.Days) return null;
        var writer=GetCharacter(career.CharacterId);
        var witness=GetCharacter(reply.Reader);
        OrganizationId? meeting=null;
        if (!career.IsRetired && LocalityOf(writer)==LocalityOf(witness) &&
            (witness.SteppedBackOn==null || witness.SteppedBackOn>day) &&
            TieOf(witness.Id,writer.Id) is not {Trust:<0} && TieOf(writer.Id,witness.Id) is not {Trust:<0} &&
            !_world.SectionDuty(witness.Id,day) && !_world.CourtDuty(witness.Id,day) &&
            ItineraryAt(career,day)==null && JourneyHomeHours(day)==0 &&
            !career.Commitments.Any(c=>c.Counterpart==witness.Id && c.On==day) &&
            !_world.Fixtures.Any(f=>f.Date==day && (_world.SupporterVenueOf(writer.ClubAffinity,f)!=null ||
                _world.SupporterVenueOf(witness.ClubAffinity,f)!=null)) &&
            !_world.CommunityEvents.Any(e=>e.EventDate==day && _world.Organizations[e.OrganizationId].Members
                .TryGetValue(witness.Id,out var role) && WorldState.IsCurrentMember(role)))
        {
            var attendance=_world.PassportStamps.Single(s=>s.FixtureId==fixture && s.CharacterId==witness.Id);
            if (attendance.OrganizationId is { } circle && _world.Organizations.TryGetValue(circle,out var group) &&
                VotingMembers(group).Contains(witness.Id) && LocalityOf(writer)==_world.Clubs[group.ClubId].City &&
                CareerChoiceBlockedReason(career,CareerCommitmentKind.MeetSupporter,group,witness.Id,null)==null)
                meeting=circle;
        }
        return new(reply.Id,fixture,day,report.Correction?.Id,PersonalFreeHours(day)>0,meeting);
    }

    public ReaderResponse AnswerReader(ReaderOptions seen,string? publicCopy) =>
        RecordResponse(seen,publicCopy,null);

    public ReaderResponse ReactToReader(ReaderOptions seen,ReaderReaction reaction) =>
        RecordResponse(seen,null,reaction);

    private ReaderResponse RecordResponse(ReaderOptions seen,string? publicCopy,ReaderReaction? reaction)
    {
        var career=ActiveCareer();
        if (seen==null || ReaderChoices(seen.Fixture)!=seen ||
            (reaction is { } mark ? !Enum.IsDefined(mark) :
                publicCopy==null ? seen.Meeting==null : !seen.CanWrite || !PressBook.ValidCopy(publicCopy)))
            throw new InvalidOperationException("Recheck this witness, the published version and today's availability.");
        var article=OwnDispatch(career,seen.Fixture);
        var post=article.Post!;
        EventId? meeting=null;
        if (reaction==null && publicCopy==null)
        {
            var who=post.Reply!.Reader;
            var group=seen.Meeting!.Value;
            var note=AddPersonalHistory("CareerCommitment",MeetCareerSupporter(career.CharacterId,who),
                career.CharacterId.Value,group.Value,who.Value,seen.Letter.Value);
            meeting=note.Id;
            career.Commitments.Add(new(CareerCommitmentKind.MeetSupporter,seen.Today,2,note.Id,group,who));
        }
        var answer=new ReaderResponse(seen.Letter,post.Id,seen.Today,seen.Correction,publicCopy,meeting,default){Reaction=reaction};
        var receipt=AddPersonalHistory(ReaderResponse.Evidence,answer.Caption(),answer.References(article));
        var entry=answer with { Record=receipt.Id };
        (career.Responses??=[]).Add(entry);
        return entry;
    }
}

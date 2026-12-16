using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CircleOffer(FixtureId Fixture, OrganizationId Group, EventId Attendance, DateOnly Today, EventId? Correction);
public sealed record CircleText(string Byline,string Citation,string Copy,EventId Result,EventId Attendance,string? Correction, DateOnly? Updated);
public sealed record CircleEntry(FixtureId Fixture, DateOnly Day, CircleText? Article);

public sealed partial class CampaignSimulator
{
    public CircleOffer? OfferCircle(FixtureId fixture)
    {
        var career=ActiveCareer();
        var report=career.Press?.Reports.Find(r=>r.Fixture==fixture && r.Reporter==career.CharacterId);
        if (report is not {Published:not null,Post:null,Circle:null} || _world.SelectedOrganizationId is not { } owner ||
            _world.IsDissolved(owner) || !_world.Organizations[owner].Members.TryGetValue(career.CharacterId,out var status) ||
            !WorldState.IsCurrentMember(status)) return null;
        var match=_world.MatchdayPlans.FirstOrDefault(p=>p.OrganizationId==owner && StandCopy.Together(report,p));
        return match?.Outcome==null ? null : new(fixture,owner,match.Outcome.HistoryId,_world.CurrentDate,report.Correction?.Id);
    }

    public StandCopy CirculateToStand(CircleOffer offer)
    {
        if (offer==null || OfferCircle(offer.Fixture)!=offer)
            throw new InvalidOperationException("Recheck the signed column and the attending group.");
        var career=ActiveCareer();
        var column=OwnDispatch(career,offer.Fixture);
        var copy=new StandCopy(PressKey(career,offer.Fixture,StandCopy.Evidence),offer.Today,offer.Group,offer.Attendance);
        UpdateDispatch(career,column with {Circle=copy},StandCopy.Evidence);
        return copy;
    }

    // Only the active stand can read or shelve its own internal copies.
    // Shelved entries expose the fixture and filing date for restoration, never the text.
    public IReadOnlyList<CircleEntry> StandCopies(OrganizationId owner)
    {
        if (!IsPlayerControlled(owner) || _world.Career?.Press is not { } book) return [];
        return book.Reports.Where(r=>r.Circle?.Group==owner)
            .OrderByDescending(r=>r.Circle!.Day).ThenByDescending(r=>r.Played)
            .Select(r=>new CircleEntry(r.Fixture,r.Circle!.Day,r.Circle.Filed ? null :
                new CircleText(r.Byline,r.Citation,r.Copy,r.Result,r.Circle.Attendance,r.Correction?.Copy,r.Correction?.Day))).ToArray();
    }

    public void FileStandCopy(OrganizationId owner,FixtureId fixture,bool filed)
    {
        if (!IsPlayerControlled(owner) || _world.Career?.Press is not { } book)
            throw new InvalidOperationException("The group cannot file this copy.");
        int at=book.Reports.FindIndex(r=>r.Fixture==fixture && r.Circle?.Group==owner);
        if (at<0)
            throw new InvalidOperationException("Only the recipient can file this copy.");
        var source=book.Reports[at];
        book.Reports[at]=source with {Circle=source.Circle! with {Filed=filed}};
    }
}

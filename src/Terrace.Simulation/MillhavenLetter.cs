using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private bool MillhavenEditors()
    {
        if (_world.Interruption is not { } pause || _world.CurrentDate.DayNumber-pause.On.DayNumber>730 ||
            _world.Homecoming!=null || _world.MillhavenLetters.Count>=2 ||
            !IsPlayerControlled(HarbourLease.Assembly)) return false;
        var group=GetOrganization(HarbourLease.Assembly);
        return group.Locality==InterruptedSeason.Town.Name && IsEligibleLeader(group,PrintResidency.Guest) &&
            GetCharacter(PrintResidency.Guest).SteppedBackOn==null;
    }

    public MillhavenLetter? MillhavenOffer()
    {
        if (!MillhavenEditors()) return null;
        var day=_world.CurrentDate;
        var prior=_world.MillhavenLetters.LastOrDefault();
        var reader=prior==null ? MillhavenLetter.Librarian : MillhavenLetter.Singer;
        var issue=_world.CommunityEvents.Where(e=>MillhavenLetter.Qualifies(e,day) &&
            (prior==null || e.EventDate.DayNumber-prior.On.DayNumber>=7))
            .OrderBy(e=>e.EventDate).FirstOrDefault();
        return issue==null ? null : new(reader,issue.Id,day,default);
    }

    public CommunityEventPreview? MillhavenEvening()
    {
        if (!MillhavenEditors() || MillhavenOffer()!=null) return null;
        var prior=_world.MillhavenLetters.LastOrDefault();
        var today=_world.CurrentDate;
        var owner=HarbourLease.Assembly;
        for (var days=2;days<=CommunityEventCatalog.MaximumPlanningDays &&
            today.DayNumber<=DateOnly.MaxValue.DayNumber-days;days++)
        {
            var date=today.AddDays(days);
            if (prior!=null && date.DayNumber-prior.On.DayNumber<7 ||
                CommunityCalendarReason(GetOrganization(owner),CommunityEventKind.Culture,date,2)!=null) continue;
            var forecast=PreviewCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,date);
            if (forecast.ExpectedParticipants>=forecast.Required) return forecast;
        }
        return null;
    }

    public MillhavenLetter CirculateInMillhaven(MillhavenLetter shown)
    {
        if (shown==null || shown!=MillhavenOffer())
            throw new InvalidOperationException("Recheck the programme, location and date.");
        var person=MillhavenLetter.Resident(shown.Reader);
        _world.Characters.Add(person.Id,person);
        var letter=shown with {Record=new EventId(_world.NextDeterministicGuid())};
        var paper=letter.Paper(_world.CommunityEvents.Single(e=>e.Id==shown.Evening));
        _world.MillhavenLetters.Add(letter);
        _world.History.Add(paper);
        var erik=PrintResidency.Guest;
        _world.Relationships.Add(new(erik,person.Id,0,0,true));
        _world.Relationships.Add(new(person.Id,erik,0,0,true));
        AddMemories([erik,person.Id],paper,paper.Description,3,true);
        return letter;
    }

    private bool MillhavenFounders(Organization parent) =>
        parent.Id==HarbourLease.Assembly && _world.Homecoming!=null && _world.MillhavenLetters.Count==2 &&
        _world.MillhavenLetters.All(l=>TieOf(l.Reader,PrintResidency.Guest) is {Known:true} &&
            TieOf(PrintResidency.Guest,l.Reader) is {Known:true});

    public bool CanProposeMillhaven() => _world.Interruption!=null &&
        MillhavenFounders(GetOrganization(HarbourLease.Assembly)) &&
        FoundingUnavailableReason(HarbourLease.Assembly,MillhavenLetter.Site,PrintResidency.Guest,BranchAutonomy.Supervised)==null;
}

using Terrace.Core;

namespace Terrace.Simulation;

public sealed record PrintInvitation(EventId Source,CharacterId Contact,DateOnly Day,DateOnly Deadline,
    int Hours,int Health,PressDelay? Delay);

public sealed partial class CampaignSimulator
{
    public PrintInvitation? PrintCorrespondent(EventId source)
    {
        var career=ActiveCareer();
        var actor=career.CharacterId;
        var day=_world.CurrentDate;
        var programme=_world.InternationalPrograms.SingleOrDefault(p=>p.Festival?.Result?.Record==source);
        if (programme?.Outcome is not { } meeting || meeting.On<career.StartedOn ||
            day.DayNumber-meeting.On.DayNumber is <0 or >PressLetter.Window ||
            career.PrintLetters?.Any(l=>l.Contest==source)==true ||
            PressLetter.Counterpart(programme,actor) is not { } other) return null;
        int hours=ActivityTerms(PersonalActionKind.Volunteer).Hours;
        int health=WorkshopShiftHealth();
        PressDelay? delay=null;
        if (day==meeting.On) delay=PressDelay.Tomorrow;
        else if (TieOf(actor,other) is { Trust:<0 } || TieOf(other,actor) is { Trust:<0 }) delay=PressDelay.Declined;
        else if (_world.PassportStamps.Any(s=>s.Date==day && s.CharacterId==other) ||
            _world.CommunityEvents.Any(e=>e.Outcome is { } held && held.Date==day && held.Participants.Contains(other)) ||
            career.Commitments.Any(c=>c.Counterpart==other && c.On==day) || _world.SectionDuty(other,day) ||
            _world.CourtDuty(other,day) || ItineraryAt(career,day)!=null) delay=PressDelay.Unavailable;
        else if (career.Activities.Any(a=>a.On==day && a.Kind==PersonalActionKind.Volunteer)) delay=PressDelay.Duplicated;
        else if (career.Health<=health) delay=PressDelay.Rest;
        else if (PersonalActivityUnavailableReason(PersonalActionKind.Volunteer)!=null) delay=PressDelay.Time;
        return new(source,other,day,meeting.On.AddDays(Math.Min(PressLetter.Window,
            DateOnly.MaxValue.DayNumber-meeting.On.DayNumber)),hours,health,delay);
    }

    public PressLetter ReplyToPrinter(PrintInvitation offer,PrintReply choice)
    {
        if (!Enum.IsDefined(choice) || offer.Delay!=null || PrintCorrespondent(offer.Source)!=offer)
            throw new InvalidOperationException("Recheck this invitation and today's workshop time.");
        var career=ActiveCareer();
        var programme=_world.InternationalPrograms.Single(p=>p.Festival?.Result?.Record==offer.Source);
        DoPersonalActivity(PersonalActionKind.Volunteer,null,offer.Source);
        var shift=career.Activities[^1].RecordId;
        var letter=new PressLetter(programme.FixtureId,offer.Source,offer.Contact,offer.Day,choice,shift,default);
        var note=AddPersonalHistory(PressLetter.Evidence,letter.Summary(),letter.References(career.CharacterId));
        letter=letter with { Record=note.Id };
        (career.PrintLetters??=[]).Add(letter);
        RecognizeCorrespondent(career.CharacterId,offer.Contact,choice==PrintReply.Learn ? 4 : 1,2);
        RecognizeCorrespondent(offer.Contact,career.CharacterId,choice==PrintReply.Teach ? 6 : 1,2);
        return letter;
    }
}

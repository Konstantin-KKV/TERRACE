using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Application;

public partial class MainScene
{
    private PressLens _pressLens;

    private string FrameName(PressLens lens)=>lens==PressLens.Panorama ?
        BiographyText("Whole end","Общий план") : BiographyText("Pattern detail","Фрагмент рисунка");

    private void FrameControls(VBoxContainer sheet,Negative shot)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var row=Columns(sheet,12);
        var next=shot.Print.Lens==PressLens.Panorama ? PressLens.Detail : PressLens.Panorama;
        RoomLink(row,FrameName(next),()=>
        {
            _pressFixture=shot.Fixture;
            _pressLens=next;
            ReadPaper(_journalDesk,"reporting");
        }).Name="photo-switch-lens";
        var commit=AddButton(row,T("Develop privately · 1 h","Проявить для себя · 1 ч"),()=>
        {
            _pressFixture=shot.Fixture;
            RunCareerAction(()=>
            {
                _simulator.DevelopDisplay(shot);
                return T("Print saved to your album.","Снимок в вашем альбоме.");
            },"read-reporting");
        });
        commit.Name="photo-develop";
        var time=_simulator.PersonalFreeHours(_world.CurrentDate)>0;
        SetAvailability(commit,time ? null : T("You need a free hour.","Нужен свободный час."));
        var deadline=LongDate(shot.Print.Moment.Day.AddDays(1));
        OverviewLabel(sheet,T($"One frame by {deadline}. A wide shot includes the crew count. A close-up shows the pattern.",
            $"Один кадр до {deadline}. К общему плану приложим число участников, крупный покажет рисунок."),16,MutedInk);
    }

    private void PrintExposure(VBoxContainer paper,MatchPrint print,string name,bool published)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var subject=print.Moment;
        var display=_world.Choreographies.Single(c=>c.Outcome?.HistoryId==subject.Source);
        var fixture=_world.Fixtures.Single(f=>f.Id==display.FixtureId);
        var club=_world.Clubs[fixture.HomeClubId];
        var mount=new MarginContainer{Name=name+"-mount",ClipContents=true,
            MouseFilter=MouseFilterEnum.Ignore,SizeFlagsHorizontal=SizeFlags.ExpandFill};
        paper.AddChild(mount);
        var stage=new StandSectionProof{Name=name,PrintFont=_displayFont,Palette=CultureCellColour,
            IsResult=true,MouseFilter=MouseFilterEnum.Ignore,CustomMinimumSize=new Vector2(0,272),
            SizeFlagsHorizontal=SizeFlags.ExpandFill,ClubInk=TerraceDesign.ResolveClubTheme(club).Palette.Accent};
        mount.AddChild(stage);
        var venue=_world.GroundIdOf(fixture)?.Value;
        var setting=StandSectionProof.ForFixture(venue);
        var local=setting!=null && stage.Preview(setting);
        if (!local) stage.Preview(StandSectionProof.IllustrativeView(venue,print.Ground));
        ShowRecordedPattern(stage,display);
        var turnout=_world.MatchdayPlans.FirstOrDefault(p=>p.FixtureId==fixture.Id &&
            p.OrganizationId==display.OrganizationId && p.Cancellation==null)?.Outcome;
        var attendees=_world.MatchdayPlans.Where(p=>p.FixtureId==fixture.Id && p.Venue==MatchdayVenue.Home &&
            (p.OrganizationId==display.OrganizationId || p.OrganizationId==display.Partner?.OrganizationId) &&
            p.Outcome!=null && p.Cancellation==null).SelectMany(p=>p.Outcome!.Attendees);
        var frame=StandProjection.FromRecord(display.Outcome,display.MinimumParticipants,0,attendees,false);
        stage.MatchEnvironment(EndAtmosphere.ForFixture(fixture.Id,turnout,display.Outcome,false),
            fixture.Date.Month,T("Illustrative crowd","Зрители показаны условно"),false);
        stage.Stage(frame.People,frame.Extent,holders:subject.Participants);
        stage.SetWide(print.Lens==PressLens.Panorama);
        stage.SetLens(print.Lens==PressLens.Panorama ? 0 : frame.Extent<.75f ? 1 : 2);
        stage.SetMeta("moment",subject.Source.Value.ToString("N"));
        stage.SetMeta("photo_lens",print.Lens.ToString());
        string line=$"{FrameName(print.Lens)}   /   {print.Byline}   /   {print.Ground}   /   {MatchDate(subject.Day)}";
        stage.AccessibilityName=line+"   ·   "+PublicWork(subject);
        BoldLabel(paper,line,17,Ink).Name=name+"-credit";
        var proof=print.Lens==PressLens.Panorama ? PublicWork(subject) :
            T("Detail of the display · performance record","Фрагмент рисунка · протокол перформанса");
        if (published) SeasonLink(paper,proof,name+"-source",()=>OpenArchiveRecord(subject.Source));
        else OverviewLabel(paper,proof,16,MutedInk);
        if (!local) OverviewLabel(paper,T("Illustrative venue","Условный вид стадиона"),16,MutedInk);
    }
}

using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private SportingFigure? _sportBook;

    private string FigureName(SportingFigure figure) => figure.Badge is { } badge ?
        BiographyText("Coach ","Тренер ")+badge+" · "+_world.Venues[new VenueId(figure.Id)].Name :
        CharacterName(new CharacterId(figure.Id));

    private string SportingEntry(SportingMemory memory) =>
        BiographyText(memory.Following ? "Favourite" : "Taken off my list",memory.Following ? "В избранном" : "Снята отметка")+
        " · "+FigureName(memory.Figure);

    private void OpenSportingSource(EventId source)
    {
        _storyOwner = _world.Career.CharacterId;
        _storyFilter = StoryKind.Life;
        _storySelection = source;
        ReadPaper(_journalDesk,"career-path");
    }

    private void SportingMemoryDetail(Container note,Container links,SportingMemory memory)
    {
        var proof = _world.Career.Sport.Single(s => s.Record == memory.Source);
        BoldLabel(note,SportingEntry(memory),20,Burgundy);
        OverviewLabel(note,LongDate(proof.Day)+"   /   "+CourtHeading(proof,memory.Source),18,Ink);
        if (memory.Note.Length != 0) OverviewLabel(note,memory.Note,19,Ink).Name = "sport-private-copy";
        SeasonLink(links,BiographyText("Original result","Исходный результат"),"sport-memory-result",
            () => OpenSportingSource(memory.Source));
    }

    private void AnnualSportingFigures(Container page,DateOnly through)
    {
        var meetings = _world.Career.FavouriteSeason(through).ToList();
        if (meetings.Count==0) return;
        var line = Columns(page,10);
        var selector = new OptionButton { Name = "sport-season-list",FitToLongestItem = false,ClipText = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2,
            AccessibilityName = BiographyText("Favourites in this season","Избранные участники сезона") };
        line.AddChild(selector);
        foreach (var (figure,session) in meetings)
        {
            var name = MatchDate(session.Day)+"   /   "+FigureName(figure)+"   ·   "+CourtHeading(session,session.Record.Value);
            selector.AddItem(name);
            selector.SetItemTooltip(selector.ItemCount-1,name);
        }
        var link = SeasonLink(line,BiographyText("My favourites","Мои избранные"),"sport-season-source",
            () => OpenSportingSource(meetings[selector.Selected].Source.Record.Value));
        void Point(int index) => link.SetMeta("source",meetings[index].Source.Record.Value.Value.ToString());
        selector.ItemSelected += i => Point((int)i);
        Point(0);
    }

    private void SportingBook(Container page,PersonalCareer career,SportingFigure selected)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        var marked = career.FavouritesOn(_world.CurrentDate).ToDictionary(m => m.Figure);
        var pool = career.Sport.AsEnumerable().Reverse().SelectMany(source =>
            SportingFigure.Played(source).Select(figure => (figure,source))).GroupBy(row => row.figure)
            .OrderByDescending(group => marked.ContainsKey(group.Key)).ThenBy(group => group.Key.Badge!=null).ToArray();
        var rows = Columns(page,10);
        var directory = DocumentSurface(rows,"membership_card",Sheet,1,16,12);
        var detail = DocumentSurface(rows,"fanzine",Newsprint,1.35f,16,12);
        SeasonLink(directory,T("Back to training and cup","Занятия и кубок"),"sport-book-back",
            () => ReadPaper(_journalDesk,"sport"));
        EditorialLabel(directory,T("People I remember","Кого я запомнил"),28,Ink);
        CareerKicker(directory,T($"MY FAVOURITES   /   {marked.Count}",$"В ИЗБРАННОМ   /   {marked.Count}"),Burgundy);
        OverviewLabel(directory,T("Your list highlights future sessions and collects shared results in your yearbook.",
            "В расписании появятся отметки, а в ежегоднике — общие результаты с этими людьми."),18,Ink);
        Rule(directory,RuleInk,1);
        var people = new OptionButton { Name = "sport-book-people", FitToLongestItem = false, ClipText = true,
            AccessibilityName = T("Teammates and coaches","Партнёры по команде и тренеры") };
        directory.AddChild(people);
        foreach (var group in pool)
        {
            var name = (marked.ContainsKey(group.Key) ? "+  " : "") + FigureName(group.Key);
            people.AddItem(name);
            people.SetItemTooltip(people.ItemCount-1,name);
        }
        var index = Math.Max(0,Array.FindIndex(pool,x => x.Key == selected));
        people.Select(index);
        var timeline = ColumnBody(directory);
        void Draw(int n)
        {
            ClearChildren(timeline);
            ClearChildren(detail);
            var figure = pool[n].Key;
            var sessions = pool[n].Select(row => row.source).ToArray();
            var active = marked.GetValueOrDefault(figure);
            var memories = career.SportingMemories?.Where(m => m.Figure == figure).Reverse().ToArray() ?? [];
            var changes = memories.Select(m => (m,receipt:m.Entry(career))).ToArray();
            var earliest = sessions[^1].Day;
            PrintLine(timeline,T("First met on court","Впервые на площадке"),MatchDate(earliest));
            PrintLine(timeline,figure.Badge == null ? T("Played together","Игр вместе") : T("Classes","Занятий"),sessions.Length.ToString());
            if (changes.Length != 0)
            {
                Rule(timeline,RuleInk,1);
                CareerKicker(timeline,T("MY NOTES","МОИ ЗАПИСИ"),Burgundy);
                var past = new OptionButton { Name = "sport-book-notes", FitToLongestItem = false,ClipText = true };
                timeline.AddChild(past);
                foreach (var (entry,_) in changes)
                    past.AddItem(MatchDate(entry.Day)+"   /   "+(entry.Following ? T("On my list","В избранном") : T("Removed","Снята отметка")));
                var copy = OverviewLabel(timeline,"",18,Ink);
                var history = SeasonLink(timeline,T("Read in my journal","Читать в дневнике"),"sport-book-history",
                    () => OpenSportingSource(changes[past.Selected].receipt.Id));
                void Recall(int i)
                {
                    copy.Text = changes[i].m.Note;
                    history.SetMeta("source",changes[i].receipt.Id.Value.ToString());
                }
                past.ItemSelected += i => Recall((int)i);
                Recall(0);
            }
            var source = new OptionButton { Name="sport-book-source",FitToLongestItem=false, ClipText=true,
                AccessibilityName=T("Choose a shared result","Выбрать общий результат") };
            detail.AddChild(source);
            foreach (var session in sessions)
                source.AddItem(LongDate(session.Day)+"   /   "+CourtHeading(session,session.Record.Value));
            source.Select(Math.Max(0,Array.FindIndex(sessions,s => s.Record == active?.Source)));
            var proof = ColumnBody(detail);
            void Show(int i)
            {
                ClearChildren(proof);
                var current = sessions[i];
                var receipt = current.Record.Value;
                MemberPrint(proof,"sport-book-photo",StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(current.Venue.Value)),
                    _world.Venues[current.Venue].Name,FigureName(figure),118,28);
                var line = current.Round is { } cup
                    ? CourtHeading(current,receipt)+"   /   "+CupSideName(cup.Ours.Away)+
                        (cup.Place>0 ? T($"   ·   Place {cup.Place}/4",$"   ·   Место {cup.Place}/4") : "")
                    : CourtTitle(current.Slot().Class)+"   /   "+T($"Grade {current.Slot().Instructor.Grade}",
                        $"Уровень {current.Slot().Instructor.Grade}");
                SeasonLink(proof,line,"sport-book-result",() => OpenSportingSource(receipt))
                    .SetMeta("source",receipt.Value.ToString());
                var note = new LineEdit { Name = "sport-memory", Text = active?.Note ?? "", MaxLength = SportingMemory.Limit,
                    PlaceholderText = T("Optional private memory","Личное воспоминание, по желанию"),
                    AccessibilityName = T("Private memory","Личное воспоминание") };
                proof.AddChild(note);
                void Save(bool follow)
                {
                    RunCareerAction(() =>
                    {
                        var saved = _simulator.RecordSportingMemory(figure,follow ? receipt : active.Source,
                            follow ? note.Text.Trim() : "",follow);
                        _sportBook = figure;
                        return SportingEntry(saved);
                    },"sport-book-people");
                }
                var save = SeasonLink(proof,active == null ? T("Add to favourites","В избранное")
                    : T("Save this memory","Сохранить воспоминание"),"sport-memory-save",() => Save(true));
                void Changed(string text) => save.Disabled = !new SportingMemory(0,_world.CurrentDate,figure,receipt,text.Trim(),true)
                    .CanFollow(active,current);
                note.TextChanged += Changed;
                Changed(note.Text);
                if (active != null)
                    SeasonLink(proof,T("Stop following · keep earlier notes","Убрать из избранного · сохранить записи"),
                        "sport-memory-remove",() => Save(false));
                OverviewLabel(proof,T("Only you can read these notes. Each edit stays in your journal.",
                    "Записи видны только вам. В дневнике останется каждая версия."),17,MutedInk);
            }
            source.ItemSelected += i => Show((int)i);
            Show(source.Selected);
        }
        people.ItemSelected += i => Draw((int)i);
        Draw(index);
    }
}

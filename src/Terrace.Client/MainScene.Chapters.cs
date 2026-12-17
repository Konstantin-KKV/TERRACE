using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string ChapterText(string type) => !_russian ? LifeChapter.Text(type) : type switch
    {
        LifeChapter.Album => "Выбран матч для новой страницы личного альбома.",
        LifeChapter.Collection => "Группа выбрала предмет для показа.",
        LifeChapter.Passed => "Это предложение отложено в сторону.",
        LifeChapter.Paused => "Работа отложена.",
        LifeChapter.Continued => "Работа возобновлена.",
        LifeChapter.Stopped => "Работа осталась незаконченной. Записи сохранены.",
        _ => "Подтверждения собраны в одну запись."
    };

    private VBoxContainer _groupChapter;

    private FixtureId? AlbumMatch(HistoricalEvent record)
    {
        if (record == null || !LifeChapter.IsRecord(record.Type) || record.RestrictedTo is not { Count:0 }) return null;
        var open = record.Type is LifeChapter.Album or LifeChapter.Passed ? record :
            _world.History.First(e => e.Id.Value == record.RelatedEntityIds.ElementAt(1));
        return new(open.RelatedEntityIds.ElementAt(1));
    }

    private void AlbumProof(VBoxContainer card,HistoricalEvent record,PersonalCareer career)
    {
        if (record?.Type != LifeChapter.Filed) return;
        var ids = record.RelatedEntityIds.Skip(3).ToHashSet();
        if (career.TicketGifts?.FirstOrDefault(g => ids.Contains(g.Receipt.Value)) is { } gift)
            OverviewLabel(card,GiftHeading(gift),18,Ink).Name = "album-gift-proof";
        foreach (var page in career.Keepsakes ?? [])
            if (ids.Contains(page.HistoryId.Value))
            {
                var day = _world.Fixtures.First(f => f.Id == page.FixtureId).Date;
                OverviewLabel(card,LongDate(day) + "   ·   " + page.Caption,18,Ink);
            }
    }

    private string ChapterHeading(ChapterStep step) => step switch
    {
        ChapterStep.AwaitMatch => BiographyText("Still to play. A booking alone won't count.","Матч впереди. Важно прийти лично."),
        ChapterStep.Missed => BiographyText("I missed this match. The page stays blank.","Меня не было на матче. Страница останется пустой."),
        ChapterStep.Write => BiographyText("What do I want to remember?","Что мне запомнилось на матче?"),
        ChapterStep.Return => BiographyText("A second page can wait until another season at this ground.",
            "Для второй страницы нужно вернуться на этот стадион в другом сезоне."),
        ChapterStep.WriteReturn => BiographyText("Back at the same ground. What has changed?","Снова здесь. Что изменилось?"),
        ChapterStep.Given => BiographyText("The ticket is now in the museum.","Билет теперь хранится в музее."),
        ChapterStep.TwoVisits => BiographyText("Two seasons at the same ground.","Два сезона на одном стадионе."),
        ChapterStep.Exhibition => BiographyText("Shown at a museum exhibition.","Предмет побывал на выставке."),
        ChapterStep.InOffice => BiographyText("Displayed at headquarters.","Предмет побывал в витрине штаба."),
        _ => BiographyText("Show it in the museum or in a fitted room at headquarters.",
            "Можно открыть выставку или поставить предмет в витрину обустроенного штаба.")
    };

    private void BuildAlbumProject(VBoxContainer file)
    {
        if (_world.Career is not { IsPersonalMode:true }) return;
        var story = _simulator.MyChapters().LastOrDefault();
        var idea = _simulator.SuggestChapter();
        if (idea == null && (story == null || story.State == ChapterAction.Decline)) return;
        var page = new VBoxContainer { Name = "chapter-personal" };
        file.AddChild(page);
        var game = _world.Fixtures.First(f => f.Id.Value == (idea?.Target ?? story.Target));
        var ground = _world.VenueOf(game).Ground;
        CareerKicker(page,BiographyText("MY MATCH ALBUM","МОЙ АЛЬБОМ") + "   /   " + ground,Burgundy);
        if (story is { Closed:true } && story.State != ChapterAction.Decline)
        {
            var result = story.State == ChapterAction.File ? ChapterHeading(story.Progress(_world).Step) : ChapterText(story.Latest.Type);
            var old = _world.Fixtures.First(f => f.Id.Value == story.Target);
            OverviewLabel(page,LongDate(old.Date) + "   ·   " + _world.VenueOf(old).Ground + "   ·   " + result,16,MutedInk)
                .Name = "chapter-receipt";
        }
        if (idea == null && story.Closed) return;
        BoldLabel(page,LongDate(game.Date) + "   ·   " + FixtureLabel(game),17,Ink);
        if (idea != null)
        {
            OverviewLabel(page,BiographyText("Keep private notes across seasons or give the ticket to a museum.",
                "Можно собрать личные записи за два сезона или передать билет в музей."),17,Ink);
            ChapterProposal(page,idea);
            return;
        }
        var progress = story.Progress(_world);
        bool paused = story.State == ChapterAction.Pause;
        var step = OverviewLabel(page,paused ? ChapterText(story.Latest.Type) : ChapterHeading(progress.Step),17,Ink);
        step.Name = "chapter-step";
        step.SetMeta("step",progress.Step.ToString());
        if (!paused)
        {
            if (progress.Match is { } next && progress.Step is ChapterStep.AwaitMatch or ChapterStep.Return)
                RoomLink(page,BiographyText("See match · ","К матчу · ") + LongDate(next.Date),() =>
                {
                    _personalFixture = next.Id;
                    ReadPaper(_journalDesk,"day");
                }).Name = "chapter-fixture";
            if (progress.Step is ChapterStep.Write or ChapterStep.WriteReturn) WriteAlbumNote(page,progress.Match);
            if (progress.Step is ChapterStep.Write or ChapterStep.Return or ChapterStep.WriteReturn &&
                _simulator.PersonalTickets().FirstOrDefault(t => t.Stub.Fixture == game.Id) is { } owned &&
                _simulator.TicketMuseums(owned.Stub.Id).Count > 0)
                RoomLink(page,BiographyText("Review a museum gift","Обсудить передачу в музей"),() =>
                {
                    _ticketChoice = owned.Stub.Id;
                    ReadPaper(_journalDesk,"ticket-box");
                }).Name = "chapter-gift";
        }
        ChapterChoices(page,story,progress);
    }

    private void WriteAlbumNote(VBoxContainer page,Fixture match)
    {
        if (_simulator.PersonalFreeHours(_world.CurrentDate) < 1)
        {
            OverviewLabel(page,BiographyText("Writing the entry takes one free hour.","Для записи нужен свободный час."),16,Burgundy);
            return;
        }
        var caption = new LineEdit { Name = "chapter-caption", MaxLength = PassportKeepsake.MaximumCaptionLength,
            PlaceholderText = LongDate(match.Date) + BiographyText(" · Private note"," · Личная запись") };
        page.AddChild(caption);
        var save = RoomLink(page,BiographyText("Write in passport · 1 h","Записать в паспорт · 1 ч"),() => RunCareerAction(() =>
        {
            _simulator.FilePassportKeepsake(match.Id,PassportKeepsakeKind.MatchMemory,caption.Text);
            _storySelection = _world.Career.Keepsakes[^1].HistoryId;
            _storyFilter = StoryKind.All;
            return BiographyText("Saved to my passport.","Запись в паспорте сохранена.");
        },"career-direction-picker"));
        save.Name = "chapter-write";
        save.Disabled = true;
        caption.TextChanged += value => save.Disabled = string.IsNullOrWhiteSpace(value);
    }

    private void RefreshGroupProject()
    {
        ClearChildren(_groupChapter);
        _groupChapter.Visible = false;
        if (_world.Career is { IsPersonalMode:true } || _world.SelectedOrganizationId is not { } owner ||
            !_simulator.IsPlayerControlled(owner)) return;
        var story = _simulator.MyChapters().LastOrDefault();
        var idea = _simulator.SuggestChapter();
        if (idea == null && (story == null || story.State == ChapterAction.Decline)) return;
        var target = idea?.Target ?? story.Target;
        var entry = MuseumEntries(owner).FirstOrDefault(e => e.Id == target);
        if (entry == null) return;
        _groupChapter.Visible = true;
        CareerKicker(_groupChapter,idea!=null ? BiographyText("SUGGESTED EXHIBIT","ИДЕЯ ДЛЯ ВЫСТАВКИ")
            : BiographyText("EXHIBITION PROJECT","ПРОЕКТ ВЫСТАВКИ"),TerraceDesign.Focus);
        OverviewLabel(_groupChapter,entry.Name,17,Sheet);
        if (idea != null)
        {
            ChapterProposal(_groupChapter,idea);
            return;
        }
        var progress = story.Progress(_world);
        var text = story.State is ChapterAction.Pause or ChapterAction.Leave or ChapterAction.Decline
            ? ChapterText(story.Latest.Type) : ChapterHeading(progress.Step);
        OverviewLabel(_groupChapter,text,16,Sheet).Name = "group-chapter-step";
        if (story.State == ChapterAction.File)
        {
            var display = new EventId(story.Latest.RelatedEntityIds.Last());
            RoomLink(_groupChapter,BiographyText("Open display record","Открыть запись о показе"),
                () => OpenArchiveRecord(display,museumObject:target)).Name = "group-chapter-proof";
        }
        if (story.Closed) return;
        if (story.State != ChapterAction.Pause && progress.Step == ChapterStep.InStorage)
        {
            if (!_simulator.MuseumExhibitionsOf(owner).Any(e => e.ClosedOn == null))
                RoomLink(_groupChapter,BiographyText("Open solo exhibit","Открыть мини-выставку"),() => RunCultureAction(() =>
                {
                    _simulator.OpenMuseumExhibition(owner,[target]);
                    return ChapterHeading(ChapterStep.Exhibition);
                })).Name = "group-chapter-show";
            else OverviewLabel(_groupChapter,BiographyText("Another exhibition is open.","Сейчас идёт другая выставка."),16,Sheet);
            RoomLink(_groupChapter,BiographyText("Inspect object and HQ case","Осмотреть предмет и витрину"),
                () => OpenCaseObject(owner,target)).Name = "group-chapter-case";
        }
        ChapterChoices(_groupChapter,story,progress);
    }

    private void ChapterProposal(VBoxContainer page,ChapterIdea idea)
    {
        var row = new HFlowContainer();
        page.AddChild(row);
        void Decide(bool start) => ChapterCommand(idea.Personal,() =>
        {
            if (start) _simulator.StartChapter(idea);
            else _simulator.DeclineChapter(idea);
            return ChapterText(!start ? LifeChapter.Passed : idea.Personal ? LifeChapter.Album : LifeChapter.Collection);
        });
        var key = idea.Personal ? "chapter-" : "group-chapter-";
        RoomLink(row,idea.Personal ? BiographyText("Start a page","Начать страницу") : BiographyText("Plan a display","Наметить показ"),
            () => Decide(true),false).Name = key + "open";
        RoomLink(row,BiographyText("Skip this one","Пропустить"),() => Decide(false),false).Name = key + "pass";
    }

    private void ChapterChoices(VBoxContainer page,LifeChapter story,ChapterProgress progress)
    {
        var row = new HFlowContainer();
        page.AddChild(row);
        void Option(ChapterAction action,string title)
        {
            if (!story.CanChange(action)) return;
            RoomLink(row,title,() => ChapterCommand(story.Personal,() =>
            {
                _simulator.ChangeChapter(story.Latest.Id,action);
                return ChapterText(_simulator.MyChapters().Last().Latest.Type);
            }),false).Name = (story.Personal ? "chapter-" : "group-chapter-") + action.ToString().ToLowerInvariant();
        }
        if (progress.Evidence != null) Option(ChapterAction.File,BiographyText("File records","Собрать записи"));
        if (progress.Step != ChapterStep.Missed) Option(ChapterAction.Pause,BiographyText("Pause","Отложить"));
        Option(ChapterAction.Resume,BiographyText("Resume","Продолжить"));
        Option(ChapterAction.Leave,BiographyText("Leave unfinished","Не заканчивать"));
    }

    private void ChapterCommand(bool personal,Func<string> run)
    {
        if (personal) RunCareerAction(() =>
        {
            var result = run();
            _storySelection = _simulator.MyChapters().Last().Latest.Id;
            _storyFilter = StoryKind.All;
            return result;
        },"career-direction-picker");
        else RunCultureAction(run);
    }
}

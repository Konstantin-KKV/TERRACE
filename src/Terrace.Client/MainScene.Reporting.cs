using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private FixtureId? _pressFixture;
    private PressDesk _pitch = PressDesk.InTheEnd;
    private PersonalCareer _reporter;
    private readonly Dictionary<FixtureId,string> _pressPencil = new();
    private readonly Dictionary<EventId,string> _boardPencil = new();

    private string PaperName(PressDesk desk) => desk == PressDesk.FinalScore ?
        BiographyText("Final Score","После свистка") : BiographyText("In the End","С сектора");

    private string PressAction(string type) => type switch
    {
        PressBook.Drafted => BiographyText("Private draft","Личный черновик"),
        PressBook.Issued => BiographyText("Published","Опубликовано"),
        PressBook.Updated => BiographyText("Correction","Уточнение"),
        StandCopy.Evidence => BiographyText("Group copy","Экземпляр группы"),
        PressBook.Shared => BiographyText("Shared on the board","На доске болельщиков"),
        _ => BiographyText("Reader letter","Письмо читателя")
    };

    private string ReaderLine(ReaderLetter reader) => ReaderLine(reader.Voice);

    private string ReaderLine(ReaderVoice voice) => voice switch
    {
        ReaderVoice.Correction => BiographyText("I saw the correction. Thanks for keeping the first version.",
            "Вижу уточнение. Спасибо, что оставили и первую версию."),
        ReaderVoice.OtherEnd => BiographyText("It looked different from my side of the ground.",
            "С моей стороны поля всё выглядело иначе."),
        _ => BiographyText("That’s what I remember from the stand too.",
            "И мне на трибуне запомнилось именно это.")
    };

    private Action<EventId?> PrintSharedReports(VBoxContainer page)
    {
        Action<EventId?> sync = null;
        foreach (var report in _simulator.SignedReports(true,limit: 3))
        {
            var paper = page;
            if (_world.Wire?.Staffed != null && report.Post is { } post)
            {
                var column = new VBoxContainer();
                var expand = RoomLink(page,BiographyText("Original and reader letters","Оригинал и письма читателей") +
                    "   /   " + report.Byline, () => column.Visible = !column.Visible, false);
                expand.ToggleMode = true;
                expand.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                expand.Alignment = HorizontalAlignment.Left;
                expand.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                expand.Name = $"wire-discussion-{post.Id.Value:N}";
                page.AddChild(column);
                sync += selected =>
                {
                    bool duplicate = selected == post.Id;
                    expand.Visible = duplicate;
                    expand.SetPressedNoSignal(false);
                    column.Visible = !duplicate;
                };
                paper = column;
            }
            BoldLabel(paper, PaperName(report.Desk).ToUpper(UiCulture) + "   /   " + report.Byline + "   /   " +
                LongDate(report.Published),17,Burgundy).AddThemeFontOverride("font",_figureFont);
            var source = RoomLink(paper, report.Citation, () => OpenArchiveRecord(report.Result));
            source.Name = "paper-source-" + report.Result.Value.ToString("N");
            source.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            source.Alignment = HorizontalAlignment.Left;
            source.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            EditorialLabel(paper,BiographyText("Opinion · ","Мнение · ") + report.Observation,22,Ink);
            if (report.Post?.Photo is { } image)
                PrintExposure(paper,image,"paper-photo-"+report.Result.Value.ToString("N"),true);
            PrintLetters(paper,report.Correction,report.Post);
            Rule(paper,Ink,2);
        }
        return sync;
    }

    private void PrintWitnessQuestion(VBoxContainer page,StandQuestion question,DispatchCorrection correction,
        bool personal,string key)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var text=question.Focus==WitnessFocus.Pattern
            ? T("I held a piece of it. Could anyone see the whole pattern with so many gaps?",
                "Я тоже из этого ряда. Через такие просветы вообще было видно весь узор?")
            : T("Our row was short. Can you include how many people actually took part?",
                "В нашем ряду не хватало людей. Напишете, сколько нас было на самом деле?");
        EditorialLabel(page,text,19,Ink).Name=key;
        var source=question.Source;
        var record=PublicWork(source);
        if (personal) BoldLabel(page,record,16,Burgundy);
        else SeasonLink(page,record,key+"-source",()=>OpenArchiveRecord(source.Source));
        if (correction!=null)
            OverviewLabel(page,T("The correction includes the original display record.",
                "К уточнению приложен исходный отчёт о перформансе."),16,MutedInk).Name=key+"-proof";
        else if (personal)
        {
            var today=_world.CurrentDate;
            string line=today<=question.Deadline ?
                T($"Add a correction by {LongDate(question.Deadline)}. Otherwise this witness will pause their letters for six weeks.",
                    $"Добавьте уточнение до {LongDate(question.Deadline)}. Без него этот очевидец не будет писать шесть недель.") :
                question.Paused(today) ? T("This witness is taking a break from your column.",
                    "Этот очевидец пока не пишет в вашу колонку.") :
                T("The question remains open. The witness can write again.",
                    "Вопрос остался открытым. Очевидец снова может писать.");
            OverviewLabel(page,line,16,Burgundy).Name=key+"-window";
        }
    }

    private void PrintLetters(VBoxContainer page,DispatchCorrection correction,PressPost post,PersonalCareer owner=null)
    {
        if (correction != null)
            OverviewLabel(page,PressAction(PressBook.Updated) + "  /  " + LongDate(correction.Day) + "  ·  " +
                correction.Copy,18,Burgundy).Name = "press-clarification";
        if (post?.Reply is not { } reply || owner?.Muted(reply.Reader)==true) return;
        BoldLabel(page,PressAction(PressBook.Replied) + "   /   " + reply.Byline + "   /   " +
            LongDate(reply.Day),17,Ink);
        if (reply.Question is { } question)
            PrintWitnessQuestion(page,question,correction,owner!=null,"press-question");
        else OverviewLabel(page,ReaderLine(reply),18,Ink).Name = "press-reader";
        if (_simulator.PublishedResponse(reply.Id) is { } answer)
        {
            var when=answer.Correction!=null ? BiographyText("After correction","После уточнения")
                : correction!=null ? BiographyText("Before correction","До уточнения")
                : BiographyText("Author’s reply","Ответ автора");
            BoldLabel(page,when+"   /   "+answer.Byline+"   /   "+LongDate(answer.On),17,Burgundy);
            OverviewLabel(page,PublicAnswer(answer),18,Ink).Name="board-answer";
        }
    }

    private void SelectReporter(PersonalCareer career)
    {
        if (!ReferenceEquals(_reporter,career))
        {
            _pressPencil.Clear();
            _boardPencil.Clear();
            _printSupplier = PrintSupplier.CopyShop;
            _printRun = 8;
            _coverPrice = 3;
            _pressFixture = null;
            _annualSale = null;
            _pressLens=PressLens.Panorama;
            _reporter = career;
        }
    }

    private void BuildReporting(VBoxContainer page,PersonalCareer career,Character supporter,PassportView visits)
    {
        SelectReporter(career);
        var articles = career.Press?.Reports;
        var entries = visits.Entries.Where(e => e.Date >= career.StartedOn).Reverse().ToArray();
        var spread = Columns(page,10);
        var sheet = DocumentSurface(spread,"fanzine",Sheet,1.66f,17,13);
        var margin = DocumentSurface(spread,"document",Newsprint,1,16,13);
        var index = Array.FindIndex(entries,t => t.FixtureId == _pressFixture);
        if (index < 0) index = 0;
        var stamp = entries.ElementAtOrDefault(index);
        var article = stamp == null ? null : articles?.Find(a => a.Fixture == stamp.FixtureId);
        var desk = article?.Desk ?? _pitch;
        var title = Columns(sheet,12);
        var paper = EditorialLabel(title,PaperName(desk),34,Ink);
        paper.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var status = BoldLabel(title,article == null ? BiographyText("ON ASSIGNMENT","ЗАДАНИЕ") :
            PressAction(article.Published == null ? PressBook.Drafted : PressBook.Issued).ToUpper(UiCulture),18,Burgundy);
        status.AutowrapMode = TextServer.AutowrapMode.Off;
        status.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        Rule(sheet,Ink,3);

        if (stamp == null)
        {
            MemberPrint(sheet,"press-untouched",TerraceKitArt.Photo("world_ground_gate"),supporter.Name,
                BiographyText("First byline","Первая публикация"),193);
            OverviewLabel(sheet,BiographyText("Attend a match. The desk checks your passport stamp and the official score. A booking by itself cannot support a report.",
                "Посетите матч. Редакция сверит штамп в паспорте и итоговый счёт. Одной брони для репортажа мало."),20,Ink);
            RoomLink(sheet,BiographyText("Find my next match","Выбрать матч"),() => ReadPaper(_journalDesk,"day")).Name = "press-next";
        }
        else
        {
            var fixture = stamp.FixtureId;
            var pick = new OptionButton { Name = "press-stamp", FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var file = (articles ?? []).ToDictionary(r => r.Fixture);
            foreach (var entry in entries)
            {
                var pageStatus = !file.TryGetValue(entry.FixtureId,out var row) ? "" :
                    "    /    " + PressAction(row.Published == null ? PressBook.Drafted : PressBook.Issued);
                pick.AddItem($"{MatchDate(entry.Date)}    {entry.Match}    {entry.Score}{pageStatus}");
            }
            pick.Select(index);
            sheet.AddChild(pick);
            pick.ItemSelected += selected =>
            {
                _pressFixture = entries[(int)selected].FixtureId;
                ReadPaper(_journalDesk,"reporting");
            };

            var game = _world.Fixtures.Single(f => f.Id == fixture);
            var film=career.Press?.Film?.Find(p=>p.Fixture==fixture);
            var view=film==null ? _simulator.FrameDisplay(fixture,_pressLens) : null;
            if ((film??view) is { } exposure)
            {
                PrintExposure(sheet,exposure.Print,"press-photo",false);
                if (view!=null) FrameControls(sheet,view);
                else
                {
                    BoldLabel(sheet,article?.Post?.Photo==null ? BiographyText("Personal negative","Личный негатив") :
                        BiographyText("Shared with the report","Опубликовано с заметкой"),16,Burgundy).Name="press-photo-status";
                    OfferGroupCopy(sheet,exposure);
                }
            }
            else
            {
                var ground = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(game)?.Value));
                MemberPrint(sheet,"press-ground",ground,LongDate(stamp.Date) + "   /   " + stamp.Ground,
                    (article?.Match ?? FixtureLabel(game)) + "    " + (article?.Score ?? stamp.Score),197,31);
            }
            var proof = Columns(sheet,14);
            BoldLabel(proof,BiographyText("Official result","Итог матча"),17,Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            RoomLink(proof,BiographyText("Check the stamp","Сверить штамп"),() =>
            {
                ReadPaper(_journalDesk,"travel-book");
                _showStoryStamp?.Invoke(fixture);
            }).Name = "press-evidence";
            Rule(sheet,RuleInk,1);

            void Perform(Func<string> action)
            {
                _pressFixture = fixture;
                RunCareerAction(action,"read-reporting");
            }
            if (article?.Published is { } issue)
            {
                BoldLabel(sheet,$"{article.Byline}   /   {LongDate(issue.Day)}   /   " + BiographyText("OPINION","МНЕНИЕ"),17,Burgundy);
                EditorialLabel(sheet,article.Copy,23,Ink).Name = "press-text";
                PrintLetters(sheet,article.Correction,article.Post,career);
                var actions = Columns(sheet,15);
                if (article.Circle is { } privateCopy)
                {
                    BoldLabel(actions,PressAction(StandCopy.Evidence)+"   /   "+OrganizationName(privateCopy.Group)+"   /   "+
                        MatchDate(privateCopy.Day),17,Burgundy).Name="press-restricted";
                }
                else if (article.Post == null)
                {
                    if (film!=null)
                        AddButton(actions,BiographyText("Post with photo","На доску со снимком"),()=>Perform(()=>
                        {
                            _simulator.ShareDispatch(fixture,film.Id);
                            return PressAction(PressBook.Shared);
                        })).Name="press-share-photo";
                    AddButton(actions,film==null ? BiographyText("Share on supporter board","На доску болельщиков") :
                        BiographyText("Text only","Только текст"),() => Perform(() =>
                    {
                        _simulator.ShareDispatch(fixture);
                        return PressAction(PressBook.Shared);
                    })).Name = "press-share";
                    if (_simulator.OfferCircle(fixture) is { } offer)
                    {
                        var recipient=OrganizationName(offer.Group);
                        RoomLink(actions,BiographyText("Group only","Только группе"),()=>Perform(()=>
                        {
                            _simulator.CirculateToStand(offer);
                            return PressAction(StandCopy.Evidence)+" · "+recipient;
                        }),false).Name="press-circle";
                        OverviewLabel(sheet,BiographyText($"Choose once. A copy for {recipient} stays off the board and cannot be sold.",
                            $"Выберите один раз. Экземпляр для {recipient} не попадёт на доску и в продажу."),16,MutedInk);
                    }
                }
                else
                {
                    var posted = BoldLabel(actions,PressAction(PressBook.Shared) + "   /   " + LongDate(article.Post.Day),17,Burgundy);
                    posted.Name = "press-posted";
                    posted.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    bool pinned=career.FeaturedColumn?.Post==article.Post.Id;
                    RoomLink(actions,pinned ? BiographyText("Unpin","Открепить") :
                        BiographyText("Pin to profile","Закрепить у себя"),()=>Perform(()=>
                        {
                            _simulator.FeatureColumn(article.Post.Id,!pinned);
                            return pinned ? BiographyText("Unpinned","Откреплено") :
                                BiographyText("Pinned to your profile","Закреплено в профиле");
                        }),false).Name="board-pin";
                }
                RoomLink(actions,BiographyText("My fee","Мой гонорар") + "   +" + Money(PressBook.Fee(desk)),
                    () =>
                    {
                        ReadPaper(_journalDesk,"personal-money");
                        _showStoryPayment?.Invoke(issue.Payment);
                    }).Name = "press-fee";
                if (article.Correction == null && _world.CurrentDate.DayNumber - issue.Day.DayNumber <= PressBook.UpdateDays)
                    WriteLine(sheet,fixture,article.Post?.Reply?.Question!=null ?
                        BiographyText("Clarify with display record · 1 h","Уточнить и приложить отчёт · 1 ч") :
                        BiographyText("Append correction · 1h","Добавить уточнение · 1 ч"),
                        _simulator.PersonalFreeHours(_world.CurrentDate) < 1 ? BiographyText("You need a free hour.","Нужен свободный час.") : null,
                        article.Copy,copy => Perform(() =>
                        {
                            _simulator.ClarifyDispatch(fixture,copy);
                            _pressPencil.Remove(fixture);
                            return PressAction(PressBook.Updated);
                        }));
            }
            else
            {
                if (article == null)
                {
                    var choices = Columns(sheet,7);
                    foreach (var kind in Enum.GetValues<PressDesk>())
                    {
                        var button = AddButton(choices,PaperName(kind) + "   /   +" + Money(PressBook.Fee(kind)),() =>
                        {
                            _pitch = kind;
                            _pressFixture = fixture;
                            ReadPaper(_journalDesk,"reporting");
                        });
                        button.Name = "press-desk-" + kind;
                        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                        button.ToggleMode = true;
                        button.SetPressedNoSignal(kind == desk);
                    }
                }
                var terms = _simulator.PreviewDispatch(fixture,desk);
                var deadline = LongDate(terms.Deadline);
                var hours = PressBook.EditingHours(desk);
                OverviewLabel(sheet,desk == PressDesk.FinalScore
                    ? BiographyText("Results desk · Which moment summed up the score?", "Итоги тура · Какой момент лучше всего объясняет счёт?")
                    : BiographyText("Club column · What will you remember about this stand?", "Колонка о клубе · Чем запомнилась эта трибуна?"),19,Ink);
                var until = BiographyText($"By {deadline} · editing {hours}h · fee {terms.Fee} · places {terms.Available}",
                    $"До {deadline} · редактура {hours} ч · гонорар {terms.Fee} · мест {terms.Available}");
                BoldLabel(sheet,until,17,Burgundy);
                var reason = terms.Block switch
                {
                    PressBlock.Late => BiographyText("The desk closed. Your personal notes remain available.","Приём закрыт. Личные записи сохранены."),
                    PressBlock.Budget => BiographyText("Both commissions for this period are paid.","Редакция уже оплатила две работы за этот период."),
                    PressBlock.Time => BiographyText($"You need {terms.Hours}h free today.",$"Сегодня нужно свободных часов · {terms.Hours}"),
                    PressBlock.Evidence => BiographyText("A public result is missing.","Нет подтверждённого итога."),
                    _ => null
                };
                if (article == null && career.CurrentName != null)
                    BoldLabel(sheet,BiographyText("New byline · ","Подпись нового материала · ") +
                        career.Signature(supporter),18,Burgundy).Name = "press-signature";
                if (article == null)
                    WriteLine(sheet,fixture,BiographyText("File private draft · 1h","В черновики · 1 ч"),reason,null,copy => Perform(() =>
                    {
                        _simulator.DraftDispatch(fixture,desk,copy);
                        _pressPencil.Remove(fixture);
                        return PressAction(PressBook.Drafted);
                    }));
                else
                {
                    EditorialLabel(sheet,article.Copy,22,Ink).Name = "press-text";
                    var publish = AddButton(sheet,BiographyText($"Publish opinion as {article.Byline}",$"Опубликовать мнение · {article.Byline}"),() => Perform(() =>
                    {
                        _simulator.PublishDispatch(fixture);
                        return PressAction(PressBook.Issued);
                    }));
                    publish.Name = "press-publish";
                    SetAvailability(publish,reason);
                    if (reason != null) OverviewLabel(sheet,reason,17,Burgundy);
                }
            }
        }
        BuildIndependentPrinting(margin,career,article);
        if (article?.Post?.Reply is { } letter)
        {
            Rule(sheet,RuleInk,1);
            ReaderDesk(sheet,career,article,letter);
        }
        BuildPressDigest(margin,career,supporter);
    }

    private void WriteLine(VBoxContainer sheet,FixtureId fixture,string label,string reason,string original,Action<string> save)
    {
        var input = new LineEdit
        {
            Name = "press-comment", PlaceholderText = original == null ? BiographyText("My observation","Моё впечатление") :
                BiographyText("Clarification · original stays visible","Уточнение · оригинал останется в архиве"),
            MaxLength = PressBook.Limit,Text = _pressPencil.GetValueOrDefault(fixture,""),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, Editable = reason == null
        };
        sheet.AddChild(input);
        var file = AddButton(sheet,label,() => save(input.Text.Trim()));
        file.Name = original == null ? "press-draft" : "press-update";
        if (reason != null) OverviewLabel(sheet,reason,17,Burgundy);
        void Validate(string value)
        {
            if (value.Length > 0) _pressPencil[fixture] = value;
            else _pressPencil.Remove(fixture);
            SetAvailability(file,reason ?? (!PressBook.ValidCopy(value.Trim()) || value.Trim() == original ?
                BiographyText("Add a new observation.","Добавьте новое наблюдение.") : null));
        }
        Validate(input.Text);
        input.TextChanged += Validate;
    }

    private void ReaderDesk(VBoxContainer margin,PersonalCareer career,Dispatch article,ReaderLetter letter)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        bool quiet=career.Muted(letter.Reader);
        var head=Columns(margin,7);
        BoldLabel(head,letter.Byline,20,Ink).SizeFlagsHorizontal=SizeFlags.ExpandFill;
        RoomLink(head,quiet ? T("Show letters","Показать письма") : T("Mute","Скрыть письма"),()=>
        {
            _simulator.MuteReader(letter.Reader,!quiet);
            _pressFixture=article.Fixture;
            ReadPaper(_journalDesk,"reporting");
            FocusCareer("board-mute");
        },false).Name="board-mute";
        if (quiet)
            OverviewLabel(margin,T("Hidden in your own copy only.","Скрыто только в вашем экземпляре."),17,MutedInk).Name="board-quiet";
        else if (career.ResponseTo(letter.Id) is { } response)
        {
            RoomLink(margin,ResponseTitle(response)+"  /  "+OverviewDate(response.Day),
                ()=>OpenLifeSource(response.Record)).Name="board-receipt";
        }
        else if (_simulator.ReaderChoices(article.Fixture) is { } offer)
        {
            void Answer(string copy,ReaderReaction? mark=null)=>RunCareerAction(()=>
            {
                var decision=mark is { } reaction ? _simulator.ReactToReader(offer,reaction) : _simulator.AnswerReader(offer,copy);
                _boardPencil.Remove(letter.Id);
                _pressFixture=article.Fixture;
                return ResponseTitle(decision);
            },"board-receipt");
            BoldLabel(margin,T("One public reaction · no time cost","Одна реакция на доске · без затрат времени"),16,Burgundy);
            var quick=Columns(margin,8);
            RoomLink(quick,T("Thank the writer","Поблагодарить"),()=>Answer(null,ReaderReaction.Thanks),false)
                .Name="board-thanks";
            RoomLink(quick,T("Other voices","Слово другим"),()=>Answer(null,ReaderReaction.OtherVoices),false)
                .Name="board-rotate";
            OverviewLabel(margin,T("For 28 days, give this witness priority or let other attendees write instead. A reaction replaces a reply or meeting.",
                "На 28 дней дайте приоритет этому очевидцу или передайте слово другим. Реакция заменит ответ или встречу."),16,MutedInk);
            var editor=new LineEdit{Name="board-copy",MaxLength=PressBook.Limit,
                PlaceholderText=T("Public reply to the witness","Публичный ответ очевидцу"),
                Text=_boardPencil.GetValueOrDefault(letter.Id,""),SizeFlagsHorizontal=SizeFlags.ExpandFill};
            margin.AddChild(editor);
            var publish=RoomLink(margin,T("Reply on the board · 1 h","Ответить на доске · 1 ч"),()=>Answer(editor.Text.Trim()));
            publish.Name="board-write";
            void Validate(string value)
            {
                if (value.Length>0) _boardPencil[letter.Id]=value;
                else _boardPencil.Remove(letter.Id);
                SetAvailability(publish,!offer.CanWrite ? T("No free hour","Нет свободного часа") :
                    PressBook.ValidCopy(value.Trim()) ? null : T("Enter your reply.","Введите ответ."));
            }
            Validate(editor.Text);
            editor.TextChanged+=Validate;
            if (offer.Meeting!=null)
            {
                var meet=RoomLink(margin,T("Compare notes in person · 2 h","Сверить воспоминания лично · 2 ч"),()=>Answer(null));
                meet.Name="board-meet";
                OverviewLabel(margin,T("Choose one. A meeting stays out of print.",
                    "Выберите один вариант. Встреча останется между вами."),17,MutedInk);
            }
        }
    }

    private string ReactionText(ReaderReaction reaction)=>reaction==ReaderReaction.Thanks ?
        BiographyText("Thank you for writing.","Спасибо за письмо.") :
        BiographyText("Let’s hear from a different part of the ground.","Дадим слово другим зрителям.");

    private string PublicAnswer(BoardReply answer)=>answer.Reaction is { } reaction ? ReactionText(reaction) : answer.Copy;

    private string ResponseTitle(ReaderResponse response)=>response.Reaction!=null ?
        BiographyText("My reaction","Моя реакция") : response.Meeting==null ?
        BiographyText("My public reply","Мой ответ на доске") : BiographyText("Meeting with a reader","Встреча с читателем");

    private void BuildPressDigest(VBoxContainer margin,PersonalCareer career,Character supporter)
    {
        var clips = PressEdition.Latest(_world,supporter.ClubAffinity,career.Press,4);
        var credits = career.Press?.Reports.Count(r => r.Published != null) ?? 0;
        var hours = _simulator.PersonalFreeHours(_world.CurrentDate);
        CareerKicker(margin,BiographyText($"MY BYLINES   /   {credits}     ·     {hours}h FREE",
            $"МОИ ПУБЛИКАЦИИ   /   {credits}     ·     СВОБОДНО {hours} Ч"),Burgundy);
        EditorialLabel(margin,BiographyText("Press review","Обзор прессы"),28,Ink);
        Rule(margin,Ink,2);
        foreach (var desk in Enum.GetValues<PressDesk>())
        {
            var following = desk == PressDesk.FinalScore ? career.Press?.FollowFinalScore != false : career.Press?.FollowInTheEnd != false;
            var control = RoomLink(margin,PaperName(desk) + "    /    " + (following ?
                BiographyText("Unsubscribe","Отписаться") : BiographyText("Subscribe","Подписаться")),() =>
            {
                _simulator.FollowPaper(desk,!following);
                ReadPaper(_journalDesk,"reporting");
            },arrow:false);
            control.Name = "press-subscribe-" + desk;
            control.Alignment = HorizontalAlignment.Left;
        }
        Rule(margin,Ink,2);
        if (clips.Count == 0)
            OverviewLabel(margin,career.Press is { FollowFinalScore: false, FollowInTheEnd: false }
                ? BiographyText("No subscriptions.","Нет подписок.")
                : BiographyText("Results will appear after the first fixtures.","Первые итоги появятся после матчей."),18,MutedInk);
        foreach (var clip in clips)
        {
            var game = clip.Fixture;
            var result = game.Result!.Value;
            var line = BoldLabel(margin,PaperName(clip.Desk).ToUpper(UiCulture) + "   /   " + MatchDate(game.Date),17,Burgundy);
            line.AddThemeFontOverride("font",_figureFont);
            var heading = EditorialLabel(margin,$"{FixtureLabel(game)}    {result.HomeGoals}–{result.AwayGoals}",20,Ink);
            heading.SetMeta("source",clip.Result.Value.ToString());
            if (clip.Desk == PressDesk.InTheEnd)
            {
                var home = supporter.ClubAffinity == game.HomeClubId;
                var marginNow = (home ? 1 : -1) * (result.HomeGoals - result.AwayGoals);
                var perspective = home ? BiographyText("At home","Дома") : BiographyText("Away","В гостях");
                var comment = clip.PreviousMargin is { } prior ? (marginNow > prior ?
                    BiographyText("better margin than last meeting","разница мячей лучше прошлой встречи") :
                    marginNow < prior ? BiographyText("worse margin than last meeting","разница мячей хуже прошлой встречи") :
                    BiographyText("same margin as last meeting","разница мячей не изменилась")) :
                    marginNow > 0 ? BiographyText("victory for our club","победа нашего клуба") :
                    marginNow < 0 ? BiographyText("defeat for our club","поражение нашего клуба") : BiographyText("draw","ничья");
                OverviewLabel(margin,perspective + " · " + comment,17,MutedInk);
            }
            Rule(margin,RuleInk,1);
        }
    }
}

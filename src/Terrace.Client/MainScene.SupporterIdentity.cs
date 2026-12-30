using System;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;

public partial class MainScene
{
    private readonly System.Collections.Generic.Dictionary<CharacterId,CharacterId> _portraitKeys = new();
    private WorldState _portraitWorld;
    private SupporterRegister.CircuitPrint ChosenIllustration(CharacterId id)
    {
        if (_portraitWorld!=_world)
        {
            _portraitKeys.Clear();
            _portraitWorld=_world;
        }
        if (!_portraitKeys.TryGetValue(id,out var subject))
        {
            if (!_world.Characters.ContainsKey(id)) return null;
            _portraitKeys.Add(id,subject=CircuitPortraitChoices.Subject(_world,id));
        }
        if (_world.Career is {PortraitNumber:>0} holder)
        {
            if (holder.CharacterId==id) return CircuitPortraits.Filed(id,holder.PortraitNumber);
            // A preference from another machine can reserve the same spare.
            // Keep the campaign plate unique without editing the device file.
            if (subject!=default && CircuitPortraits.For(subject)?.Number==holder.PortraitNumber)
                return SupporterRegister.Find(id)?.Illustration;
        }
        return subject==default ? null : CircuitPortraits.For(subject);
    }

    private Texture2D IllustrationPhoto(CharacterId id) => ChosenIllustration(id) is { } art
        ? CircuitPortraits.Texture(art.Number,art.Sha256) : null;

    private Texture2D SupporterMark(CharacterId id)
    {
        var name = _world.Characters.TryGetValue(id,out var person) ? person.Name : string.Empty;
        // A missing filed illustration does not authorize replacing it with
        // another portrait from a register sheet or a different device.
        if (ChosenIllustration(id) is {} art)
            return CircuitPortraits.Texture(art.Number,art.Sha256) ?? DesignKitPreview.Initials(id,name);
        return DesignKitPreview.IdentityIcon(id,name,_world);
    }

    private void AddSupporterMark(Container parent, CharacterId id, int edge)
    {
        var view = new TextureRect
        {
            CustomMinimumSize = new Vector2(edge, edge),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Ignore, AccessibilityName = CharacterName(id)
        };
        BindSupporterPrint(view, id);
        parent.AddChild(view);
    }

    // Speaker and applications reuse one frame. A change of subject must
    // remove both the old credit and the date printed on the old negative.
    private static void ClearSupporterPrint(TextureRect view)
    {
        view.Texture = null;
        view.AccessibilityName = string.Empty;
        view.TooltipText = string.Empty;
        view.SelfModulate = Colors.White;
        foreach (var key in PrintKeys)
            if (view.HasMeta(key)) view.RemoveMeta(key);
    }

    private static readonly string[] PrintKeys =
        { "portrait_id", "portrait_kind", "portrait_cell", "portrait_sheet", "file_photo", "intake_photo_year", "file_imprint" };

    private void BindSupporterPrint(TextureRect view, CharacterId id)
    {
        if (view.HasMeta("portrait_id")) ClearSupporterPrint(view);
        int edge = (int)view.CustomMinimumSize.X;
        view.Texture = SupporterMark(id);
        view.AccessibilityName = CharacterName(id);
        view.SetMeta("portrait_id", id.Value.ToString());
        view.SetMeta("portrait_kind","initials");
        if (ChosenIllustration(id) is { } art)
        {
            if (CircuitPortraits.Texture(art.Number,art.Sha256)!=null) ApplyCircuitCredit(view,id,art);
            else MissingPrint(view,id,art.Number);
        }
        else if (DesignKitPreview.Portrait(id,_world)!=null && SupporterRegister.FilePhoto(id, _world) is { } file)
        {
            view.SetMeta("portrait_kind","photograph");
            view.SetMeta("portrait_sheet", file.Sheet);
            view.SetMeta("portrait_cell", file.Cell);
            if (file.Illustration != null) ApplyCircuitCredit(view, id, file.Illustration);
            else MarkArchivedPhotograph(view, id, edge);
        }
        view.TooltipText = view.AccessibilityName;
    }

    // Keep the original negative across careers and elections. A photograph
    // on file for a decade should read as a record, not a current likeness.
    // The intake date identifies the file. It cannot date an illustration.
    private void MarkArchivedPhotograph(TextureRect view, CharacterId id, int edge)
    {
        int? intake = SupporterRegister.IntakeYear(id);
        int? filed = intake ?? _world.History.FirstOrDefault(e => e.Type == "CampaignStarted")?.Date.Year;
        var earlier = SupporterRegister.IsEarlierFile(id);
        if (!earlier && (filed is null || _world.CurrentDate.Year - filed.Value < 10)) return;
        var archive = BiographyText("FILE", "АРХИВ");
        string text = intake is int year
            ? edge >= 124 ? BiographyText($"INTAKE {year}", $"НАБОР {year}") : year.ToString()
            : archive;
        view.AccessibilityName += intake is int known
            ? BiographyText($", intake file from {known}", $", дело набора {known} года")
            : BiographyText(", file photograph", ", архивное фото");
        view.SetMeta("file_photo", true);
        if (intake is int source) view.SetMeta("intake_photo_year", source);
        // Keep a credit on thumbnails, but don't cover a small face with type.
        if (edge < 70) return;
        view.SetMeta("file_imprint", text);
        view.QueueRedraw();
        float years = filed is int start ? Math.Clamp((_world.CurrentDate.Year - start) / 45f, 0, 1) : 0;
        view.SelfModulate = new Color(1f, 1f - .05f * years, 1f - .13f * years);
        if (view.HasMeta("imprint_bound")) return;
        view.SetMeta("imprint_bound", true);
        view.Draw += () =>
        {
            if (!view.HasMeta("file_imprint")) return;
            var inscription = view.GetMeta("file_imprint").AsString();
            var face = _figureFont ?? view.GetThemeDefaultFont();
            int size = view.CustomMinimumSize.X >= 124 ? 15 : 13;
            float width = face.GetStringSize(inscription, HorizontalAlignment.Left, -1, size).X + 8;
            var origin = new Vector2(0, view.Size.Y - size - 5);
            view.DrawRect(new Rect2(origin, new Vector2(width, size + 5)), new Color(.09f, .08f, .07f, .88f));
            view.DrawString(face, origin + new Vector2(4, size), inscription, HorizontalAlignment.Left, -1, size, new Color("f5e4bd"));
        };
    }

    private void AddCareerPortrait(Container page, Character character, int size) =>
        AddSupporterMark(page, character.Id, size);

    private Action<Guid> _showStoryPayment;

    private void BuildPersonalCashbook(VBoxContainer journal, PersonalCareer career)
    {
        var fold = new FoldableContainer { Name = "career-cashbook", Title = BiographyText("Personal cashbook", "Личная кассовая книга"), Folded = true };
        journal.AddChild(fold);
        // Build the personal ledger only on first open. Each campaign refresh replaces the entire fold.
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fold.AddChild(page);
        // A source link can arrive a frame before Godot reports the folded page as visible.
        Action<Guid> reveal = null;
        _showStoryPayment = id => (reveal ??= FillPersonalCashbook(page, career))(id);
        page.VisibilityChanged += () =>
        {
            if (page.IsVisibleInTree() && !fold.Folded) reveal ??= FillPersonalCashbook(page, career);
        };
    }

    private Action<Guid> FillPersonalCashbook(VBoxContainer page, PersonalCareer career)
    {
        var account = career.CharacterId.Value.ToString();
        var payments = _world.Transactions.Where(item => item.Source == account || item.Destination == account).ToArray();
        var balance = _world.PersonalBalance(career.CharacterId);
        var spread = DocumentSurface(page, "receipt", Sheet, 1, 21, 14);
        var accountHead = Columns(spread);
        var owner = ColumnBody(accountHead, 1.65f);
        BoldLabel(owner, CharacterName(career.CharacterId), 24, Burgundy);
        OverviewLabel(owner, BiographyText("Balance on ", "Остаток на ") + LongDate(_world.CurrentDate), 17, MutedInk);
        var sum = EditorialLabel(accountHead, Money(balance), 36, Ink);
        sum.AddThemeFontOverride("font", _figureFont);
        sum.AutowrapMode = TextServer.AutowrapMode.Off;
        sum.VerticalAlignment = VerticalAlignment.Center;
        page = spread;
        Rule(page, Ink, 2);
        var header = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddChild(header);
        OverviewLabel(header, BiographyText("Date", "Дата"), 17, MutedInk).CustomMinimumSize = new Vector2(115, 0);
        OverviewLabel(header, BiographyText("Entry", "Операция"), 17, MutedInk).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        void AmountColumn(HBoxContainer parent, string value, Color colour)
        {
            var cell = BoldLabel(parent, value, 18, colour);
            cell.AutowrapMode = TextServer.AutowrapMode.Off;
            cell.AddThemeFontOverride("font", _figureFont);
            cell.CustomMinimumSize = new Vector2(104, 0);
            cell.HorizontalAlignment = HorizontalAlignment.Right;
        }
        AmountColumn(header, BiographyText("Movement", "Сумма"), MutedInk);
        AmountColumn(header, BiographyText("Balance", "Остаток"), MutedInk);
        Array.Reverse(payments);
        const int pageSize = 10;
        var first = 0;
        var lines = new VBoxContainer { Name = "career-cashbook-lines", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddChild(lines);
        var nav = Columns(page);
        Button newer = null!, older = null!;
        Label folio = null!;
        newer = RoomLink(nav, CareerUi("record-newer"), () => Step(-1));
        newer.Name = "career-cash-newer";
        folio = OverviewLabel(nav, "", 17, MutedInk);
        folio.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        older = RoomLink(nav, CareerUi("record-older"), () => Step(1));
        older.Name = "career-cash-older";
        nav.Visible = payments.Length > pageSize;
        void Step(int direction)
        {
            first = Math.Clamp(first + direction * pageSize, 0, Math.Max(0, (payments.Length - 1) / pageSize * pageSize));
            ShowPage();
            (older.Disabled ? newer : older).GrabFocus();
        }
        void ShowPage(Guid? selected = null)
        {
            ClearChildren(lines);
            var running = balance - payments.Take(first).Sum(item => item.Amount);
            foreach (var payment in payments.Skip(first).Take(pageSize))
            {
                var sign = payment.Amount > 0 ? "+" : "−";
                var target = payment.Id == selected;
                var row = Columns(lines, 6);
                if (target)
                {
                    row.Name = "career-cash-highlight";
                    row.SetMeta("transaction_id", payment.Id.ToString());
                    row.FocusMode = FocusModeEnum.All;
                }
                OverviewLabel(row, OverviewDate(payment.Date), 18, MutedInk).CustomMinimumSize = new Vector2(115, 0);
                var title = PersonalPaymentLabel(payment.Category);
                var item = target ? BoldLabel(row, "→ " + title, 19, Burgundy) : OverviewLabel(row, title, 19, Ink);
                item.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                AmountColumn(row, sign + Money(Math.Abs(payment.Amount)), payment.Amount < 0 ? Burgundy : Ink);
                AmountColumn(row, Money(running), MutedInk);
                running -= payment.Amount;
            }
            newer.Disabled = first == 0;
            older.Disabled = first + pageSize >= payments.Length;
            folio.Text = CareerUi("record-page", first + 1, Math.Min(first + pageSize, payments.Length), payments.Length);
        }
        ShowPage();
        return id =>
        {
            var index = Array.FindIndex(payments, item => item.Id == id);
            if (index < 0) return;
            first = index / pageSize * pageSize;
            ShowPage(id);
            FocusCareer("career-cash-highlight");
        };
    }

    private void BuildSupporterIdentity(VBoxContainer journal, PersonalCareer career)
    {
        var current = career.Identity;
        var fold = new FoldableContainer
        {
            Name = "career-identity", Title = BiographyText("Personal particulars", "Личные сведения"), Folded = true
        };
        journal.AddChild(fold);
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fold.AddChild(page);
        var character = _world.Characters[career.CharacterId];
        var club = _world.Clubs[_world.PrimaryClub(character.Id)];
        var application = DocumentSurface(page, "membership_card", Sheet, 1, 18, 12);
        var spread = Columns(application, 24);
        var subject = ColumnBody(spread, .46f);
        subject.AddThemeConstantOverride("separation", 8);
        var print = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        TerracePresentation.UseStyle(print, "panel", (StyleBox)TerraceKitArt.Skin("photo_frame", 8) ?? PaperStyle(Sheet, RuleInk, 7, 7));
        subject.AddChild(print);
        AddCareerPortrait(print, character, 222);
        PortraitChoices(subject, character.Id);
        EditorialLabel(subject, PersonalCoverName(career, character), 31, Ink);
        Rule(subject, Burgundy, 2);
        var clubRow = Columns(subject, 11);
        ClubPrint(clubRow, club, 55);
        var lines = ColumnBody(clubRow);
        BoldLabel(lines, ClubTableName(club.Id).ToUpper(UiCulture), 19, Burgundy);
        OverviewLabel(lines, AtlasCityLabel(character.Locality ?? club.City), 18, Ink);
        var signature = BuildSignature(subject,career);
        page = ColumnBody(spread);
        OverviewLabel(page, BiographyText("Optional. Separate multiple entries with a semicolon.",
            "Заполняется по желанию. Несколько значений разделяются точкой с запятой."), 17, MutedInk);
        LineEdit Entry(string key, string heading, string text, int limit)
        {
            BoldLabel(page, heading, 17, Ink);
            var field = new LineEdit
            {
                Name = key, Text = text, MaxLength = limit, AccessibilityName = heading,
                CustomMinimumSize = new Vector2(0, 40), SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            page.AddChild(field);
            return field;
        }
        const int limit = SupporterIdentity.MaximumEntries * (SupporterIdentity.MaximumTerm + 2);
        var citizenships = Entry("career-citizenships", BiographyText("Citizenships", "Гражданства"),
            current is null ? "" : string.Join("; ", current.Citizenships), limit);
        // Citizenship stays private until individually shared. Other biography fields,
        // birthplace, language, club and campaign location do not fill it in.
        CitizenshipLines(page,"citizenship-official",_world.CurrentDate,citizenships.Text.Split(';'),citizenships);
        var ancestry = Entry("career-ancestries", BiographyText("Family background", "Семейное происхождение"),
            current is null ? "" : string.Join("; ", current.Ancestries), limit);
        var languages = Entry("career-languages", BiographyText("Languages", "Языки"),
            current is null ? "" : string.Join("; ", current.Languages), limit);
        if(NeighbourhoodVoices.OfferedTerms(_world.ActiveCircuit?.Key,true).Count!=0) OfferLocalNames(page,languages,true);
        var appearance = Entry("career-appearance", BiographyText("Appearance, in your own words", "Внешность, своими словами"),
            current?.Appearance ?? "", SupporterIdentity.MaximumAppearance);
        static string[] Terms(LineEdit field) => field.Text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        RoomLink(page, BiographyText("Save particulars", "Сохранить сведения"), () =>
        {
            var profile = new SupporterIdentity(Terms(citizenships), Terms(ancestry), Terms(languages), appearance.Text.Trim());
            var blank = profile.Citizenships.Count + profile.Ancestries.Count + profile.Languages.Count + profile.Appearance.Length == 0;
            if (!blank && !profile.IsValid())
            {
                _careerRejection = (_world.CurrentDate, BiographyText("Use up to eight entries of 60 characters in each field.",
                    "В каждом поле допускается до восьми значений длиной до 60 знаков."));
                var warning = page.GetNodeOrNull<Label>("identity-notice");
                if (warning is null) OverviewLabel(page, _careerRejection.Value.Message, 17, Burgundy).Name = "identity-notice";
                else warning.Text = _careerRejection.Value.Message;
                return;
            }
            if (!signature(false)) return;
            RunCareerAction(() =>
            {
                signature(true);
                _simulator.SetSupporterIdentity(blank ? null : profile);
                return BiographyText("Personal particulars saved.", "Личные сведения сохранены.");
            });
        }).Name = "career-identity-save";
        if (career.LastParticulars is {Closed:false} || current is {Citizenships.Count:>0} or {Ancestries.Count:>0})
        {
            var keeping=career.LastParticulars is {Closed:false};
            Rule(page,RuleInk,1);
            OverviewLabel(page,keeping
                ? BiographyText("My path records each saved change to citizenship or ancestry. Pausing keeps earlier entries.",
                    "В «Мой путь» попадают изменения гражданства и происхождения. При остановке прежние записи сохранятся.")
                : BiographyText("Optional · Keep the last saved citizenships and ancestry and future edits in My path. Only you can read earlier entries.",
                    "По желанию можно записать сохранённые гражданства и происхождение в «Мой путь» и вести историю изменений. Записи видны только вам."),17,Ink);
            var filing=RoomLink(page,keeping?BiographyText("Pause private history","Приостановить запись")
                :BiographyText("Start private history today","Вести историю с сегодняшнего дня"),()=>
            {
                RunCareerAction(()=>
                {
                    _simulator.KeepPrivateParticulars(!keeping);
                    return keeping?BiographyText("History paused.","Запись приостановлена.")
                        :BiographyText("Filed under My path.","Записано в «Мой путь».");
                });
            });
            filing.Name="career-origins-log";
            // Filing uses the saved profile. Avoid losing an in-progress edit.
            void SaveFirst()
            {
                filing.Disabled=true;
                filing.Text=BiographyText("Save your edits first","Сначала сохраните правки");
            }
            foreach (var field in new[]{citizenships,ancestry,languages,appearance,subject.GetNode<LineEdit>("signature-name")})
                field.TextChanged+=_=>SaveFirst();
            subject.GetNode<Button>("signature-audience").Toggled+=_=>SaveFirst();
        }
        if (career.Names is { Count: > 0 } names)
        {
            Rule(page,RuleInk,1);
            BoldLabel(page,BiographyText("FROM MY JOURNAL","ИЗ ДНЕВНИКА"),17,Burgundy);
            foreach (var card in names.TakeLast(3).Reverse())
                OverviewLabel(page,$"{MatchDate(card.From)}   /   {SignatureText(card)}   ·   {NameOriginText(card.Origin)}",17,Ink);
            if (names.Count > 3)
                RoomLink(page,BiographyText("All entries in My story","Все записи в разделе «Мой путь»"),
                    () => ReadPaper(_journalDesk,"career-path")).Name = "signature-history";
        }
    }
}

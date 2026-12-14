using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private Texture2D SupporterMark(CharacterId id) => DesignKitPreview.IdentityIcon(id,
        _world.Characters.TryGetValue(id, out var person) ? person.Name : string.Empty);

    private void AddSupporterMark(Container parent, CharacterId id, int edge)
    {
        var view = new TextureRect
        {
            Texture = SupporterMark(id), CustomMinimumSize = new Vector2(edge, edge),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Ignore, AccessibilityName = CharacterName(id)
        };
        view.SetMeta("portrait_id", id.Value.ToString());
        view.SetMeta("portrait_kind", DesignKitPreview.Portrait(id) != null ? "photograph" : "initials");
        parent.AddChild(view);
    }

    private void AddCareerPortrait(Container page, Character character, int size) =>
        AddSupporterMark(page, character.Id, size);

    private void BuildPersonalCashbook(VBoxContainer journal, PersonalCareer career)
    {
        var fold = new FoldableContainer { Name = "career-cashbook", Title = BiographyText("Personal cashbook", "Личная кассовая книга"), Folded = true };
        journal.AddChild(fold);
        // Build the personal ledger only on first open. Each campaign refresh replaces the entire fold.
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fold.AddChild(page);
        page.VisibilityChanged += () =>
        {
            if (page.IsVisibleInTree() && !fold.Folded && page.GetChildCount() == 0) FillPersonalCashbook(page, career);
        };
    }

    private void FillPersonalCashbook(VBoxContainer page, PersonalCareer career)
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
        var pageSize = 10;
        var shown = 0;
        var lines = new VBoxContainer { Name = "career-cashbook-lines", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddChild(lines);
        Button more = null!;
        more = RoomLink(page, BiographyText("Earlier payments", "Предыдущие операции"), Append);
        void Append()
        {
            foreach (var payment in payments.Skip(shown).Take(pageSize))
            {
                var sign = payment.Amount > 0 ? "+" : "−";
                var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                row.AddThemeConstantOverride("separation", 6);
                lines.AddChild(row);
                OverviewLabel(row, OverviewDate(payment.Date), 18, MutedInk).CustomMinimumSize = new Vector2(115, 0);
                OverviewLabel(row, PersonalPaymentLabel(payment.Category), 19, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
                AmountColumn(row, sign + Money(Math.Abs(payment.Amount)), payment.Amount < 0 ? Burgundy : Ink);
                AmountColumn(row, Money(balance), MutedInk);
                balance -= payment.Amount;
                shown++;
            }
            more.Visible = shown < payments.Length;
        }
        Append();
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
        var club = _world.Clubs[character.ClubAffinity];
        var application = DocumentSurface(page, "membership_card", Sheet, 1, 18, 12);
        var spread = Columns(application, 24);
        var subject = ColumnBody(spread, .46f);
        subject.AddThemeConstantOverride("separation", 8);
        var print = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        TerracePresentation.UseStyle(print, "panel", (StyleBox)TerraceKitArt.Skin("photo_frame", 8) ?? PaperStyle(Sheet, RuleInk, 7, 7));
        subject.AddChild(print);
        AddCareerPortrait(print, character, 222);
        EditorialLabel(subject, character.Name, 31, Ink);
        Rule(subject, Burgundy, 2);
        var clubRow = Columns(subject, 11);
        ClubPrint(clubRow, club, 55);
        var lines = ColumnBody(clubRow);
        BoldLabel(lines, club.Name.ToUpper(UiCulture), 19, Burgundy);
        OverviewLabel(lines, AtlasCityLabel(character.Locality ?? club.City), 18, Ink);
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
        var ancestry = Entry("career-ancestries", BiographyText("Family background", "Семейное происхождение"),
            current is null ? "" : string.Join("; ", current.Ancestries), limit);
        var languages = Entry("career-languages", BiographyText("Languages", "Языки"),
            current is null ? "" : string.Join("; ", current.Languages), limit);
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
            RunCareerAction(() =>
            {
                _simulator.SetSupporterIdentity(blank ? null : profile);
                return BiographyText("Personal particulars saved.", "Личные сведения сохранены.");
            });
        }).Name = "career-identity-save";
    }
}

using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string SignatureText(Nameplate card) => card.Nickname.Length == 0
        ? BiographyText("Signing with my own name","Подписываюсь своим именем")
        : (card.Public ? BiographyText("Public signature","Публичная подпись") :
             BiographyText("Private nickname","Для себя")) + " · " + card.Nickname;

    private string NameOriginText(NameOrigin origin) => origin switch
    {
        NameOrigin.Stand => BiographyText("First stamp","Первая отметка"),
        NameOrigin.OnTheRoad => BiographyText("First away day","Первый выезд"),
        NameOrigin.Reporter => BiographyText("First publication","Первая публикация"),
        NameOrigin.Archivist => BiographyText("First keepsake","Первый памятный предмет"),
        _ => BiographyText("My choice","Свой вариант")
    };

    // Save with the rest of the particulars. The suggestion never changes a name on its own.
    private Func<bool,bool> BuildSignature(VBoxContainer subject,PersonalCareer career)
    {
        var current = career.CurrentName;
        var earned = Nameplate.Earned(_world,career);
        var selected = earned.FirstOrDefault(e => e.Origin == current?.Origin && e.Source == current.Source);
        Rule(subject,RuleInk,1);
        var heading = BiographyText("Nickname · optional","Прозвище · по желанию");
        BoldLabel(subject,heading,18,Burgundy);
        var input = new LineEdit { Name = "signature-name", Text = current?.Nickname ?? "",
            MaxLength = Nameplate.Limit, AccessibilityName = heading, ClearButtonEnabled = true };
        subject.AddChild(input);
        input.TextChanged += _ => selected = null;
        var toggle = AddButton(subject,"",() => { });
        toggle.Name = "signature-audience";
        toggle.ToggleMode = true;
        toggle.ButtonPressed = current?.Public == true;
        void Reflect(bool share)
        {
            toggle.Text = share ? BiographyText("Public · council and new drafts","Публично · совет и новые тексты")
                : BiographyText("Private · only in my journal","Личное · только в дневнике");
            toggle.AccessibilityName = toggle.Text;
        }
        toggle.Toggled += Reflect;
        Reflect(toggle.ButtonPressed);
        var message = OverviewLabel(subject,BiographyText("Previous bylines stay as signed. Clear the field to use your own name.",
            "Старые подписи сохранятся. Очистите поле, чтобы вернуть своё имя."),17,MutedInk);
        message.Name = "signature-help";
        foreach (var choice in earned)
        {
            var text = BiographyText(choice.English,choice.Russian);
            var pick = RoomLink(subject,$"«{text}» · {NameOriginText(choice.Origin)} · {MatchDate(choice.Day)}",() =>
            {
                input.Text = text;
                selected = choice;
                input.GrabFocus();
            });
            pick.Name = "signature-source-" + choice.Origin;
            pick.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            pick.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            pick.Alignment = HorizontalAlignment.Left;
        }
        return save =>
        {
            var name = input.Text.Trim();
            var share = toggle.ButtonPressed && name.Length > 0;
            if ((current?.Nickname ?? "") == name && (current?.Public ?? false) == share) return true;
            if (!Nameplate.Valid(name))
            {
                message.Text = BiographyText("Use letters, numbers, spaces, hyphens, apostrophes or full stops.",
                    "Можно использовать буквы, цифры, пробелы, дефисы, апострофы и точки.");
                message.AddThemeColorOverride("font_color",Burgundy);
                input.GrabFocus();
                return false;
            }
            if (save)
            {
                if (current?.Nickname == name) selected = earned.FirstOrDefault(e => e.Origin == current.Origin && e.Source == current.Source);
                _simulator.SetSignature(name,share,selected?.Origin ?? NameOrigin.Chosen,selected?.Source);
            }
            return true;
        };
    }
}

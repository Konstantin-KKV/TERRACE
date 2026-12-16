using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;

// Settings stay local. Keep every preference scoped to a permanent fictional
// founder. Never write profile details, a file path or a campaign property.
internal static class CircuitPortraits
{
    private const string Preferences = "user://circuit-portraits-v1.cfg";
    private const string Section = "plates";
    private static CircuitPortraitChoices _choices;
    private static readonly Dictionary<int, Texture2D> Prints = new();
    private static readonly Lazy<CircuitPortraitChoices.Alternative[]> Installed = new(() =>
        CircuitPortraitChoices.Alternatives.Where(item => File.Exists(PathFor(item.Number))).ToArray());
    private static string _profile;

    private static CircuitPortraitChoices Read(ConfigFile config)
    {
        var result = new CircuitPortraitChoices();
        if (!Godot.FileAccess.FileExists(Preferences)) return result;
        if (config.Load(Preferences) != Error.Ok) return null;
        if (!config.HasSection(Section)) return result;
        foreach (var key in config.GetSectionKeys(Section))
        {
            var value = config.GetValue(Section, key);
            if (!Guid.TryParseExact(key, "D", out var founder) || key != founder.ToString() ||
                value.VariantType != Variant.Type.Int || value.AsInt64() is < 1 or > int.MaxValue ||
                !result.TrySet(new CharacterId(founder), value.AsInt32())) return null;
        }
        return result;
    }

    private static CircuitPortraitChoices Current
    {
        get
        {
            var profile = ProjectSettings.GlobalizePath(Preferences);
            if (_choices != null && _profile == profile) return _choices;
            using var config = new ConfigFile();
            _profile = profile;
            return _choices = Read(config) ?? new CircuitPortraitChoices();
        }
    }

    internal static SupporterRegister.CircuitPrint For(CharacterId id) => Current.Resolve(id);

    internal static bool Set(CharacterId id, int number)
    {
        // Re-read before reserving. Refuse to overwrite corrupt preferences
        // or to steal a plate that another career has selected.
        using var config = new ConfigFile();
        var next = Read(config);
        if (next == null || !next.TrySet(id, number)) return false;
        string key = id.Value.ToString();
        if (number == SupporterRegister.Find(id)?.Illustration?.Number)
        {
            if (config.HasSectionKey(Section, key)) config.EraseSectionKey(Section, key);
        }
        else config.SetValue(Section, key, number);
        // The player can set a portrait before their first campaign save.
        var root = ProjectSettings.GlobalizePath("user://");
        if (DirAccess.MakeDirRecursiveAbsolute(root) != Error.Ok || config.Save(Preferences) != Error.Ok) return false;
        _choices = next;
        return true;
    }

    private static string PathFor(int number) =>
        Path.Combine(TerraceKitArt.LibraryRoot, "portraits", "circuit", $"P-{number:D3}.png");

    internal static Texture2D Texture(int number, string sha256)
    {
        if (!TerraceKitArt.Active) return null;
        if (Prints.TryGetValue(number, out var cached)) return cached;
        var path = PathFor(number);
        return Prints[number] = File.Exists(path)
            ? TerraceKitArt.VerifiedPng($"register/{SupporterRegister.CircuitIllustrations}/{number}", path, sha256) : null;
    }

    internal static CircuitPortraitChoices.Alternative[] Available(CharacterId id) =>
        TerraceKitArt.Active ? Installed.Value.Where(item => Current.CanUse(id, item.Number)).ToArray() : [];
}

public partial class MainScene
{
    private void ApplyCircuitCredit(TextureRect view, CharacterId id, SupporterRegister.CircuitPrint art)
    {
        view.SetMeta("portrait_cell", art.Number);
        view.SetMeta("portrait_sheet", SupporterRegister.CircuitIllustrations);
        view.SetMeta("portrait_kind", "illustration");
        view.AccessibilityName = CharacterName(id) + BiographyText($", fictional illustration P-{art.Number:D3}",
            $", иллюстрация вымышленного персонажа P-{art.Number:D3}");
    }

    private void PortraitChoices(VBoxContainer subject, CharacterId id)
    {
        if (SupporterRegister.Find(id)?.Illustration is not { } primary) return;
        var current = CircuitPortraits.For(id).Number;
        var options = CircuitPortraits.Available(id);
        if (options.Length == 0 && current == primary.Number) return;
        Button opener = null, previous = null, next = null, restore = null;
        Label position = null, notice = null;
        var box = new VBoxContainer { Visible = false };
        subject.AddChild(box);
        OverviewLabel(box, BiographyText("This character on this device, across all campaigns.",
            "Для этого персонажа во всех кампаниях на этом устройстве."), 16, Ink);
        var strip = Columns(box, 5);
        var footer = Columns(box, 8);
        var page = 0;
        const int row = 4;
        previous = AddButton(footer, "←", () => { page -= row; Show(); });
        previous.Name = "portrait-previous";
        previous.AccessibilityName = BiographyText("Previous portraits", "Предыдущие портреты");
        position = OverviewLabel(footer, "", 17, Ink);
        position.CustomMinimumSize = new Vector2(134, 0);
        position.HorizontalAlignment = HorizontalAlignment.Center;
        next = AddButton(footer, "→", () => { page += row; Show(); });
        previous.CustomMinimumSize = next.CustomMinimumSize = new Vector2(64, 42);
        previous.ThemeTypeVariation = next.ThemeTypeVariation = TerraceDesign.PaperLink;
        next.Name = "portrait-next";
        next.AccessibilityName = BiographyText("Next portraits", "Следующие портреты");
        restore = RoomLink(box, BiographyText("Restore original", "Вернуть исходный портрет"), () => Choose(primary.Number));
        restore.Name = "portrait-restore";
        notice = OverviewLabel(box, "", 16, Burgundy);

        void Choose(int number)
        {
            if (number == current) return;
            if (!CircuitPortraits.Set(id, number))
            {
                notice.Text = BiographyText("Could not save this portrait. Previous choice kept.",
                    "Портрет не удалось сохранить. Оставлен прежний вариант.");
                return;
            }
            current = number;
            // Council and register rows may still be bound behind the journal.
            // Rebind on return, just as when observing a group in personal mode.
            _groupBoundAsObserver = true;
            var selected = CircuitPortraits.For(id);
            var active = DesignKitPreview.Portrait(id, _world.RandomSeed);
            // Update in place. Rebuilding the journal would discard unsaved
            // citizenship, language and appearance text in adjacent fields.
            foreach (var node in _careerMode.FindChildren("*", "TextureRect", true, false))
            {
                if (node is not TextureRect view || !view.HasMeta("portrait_id") ||
                    view.GetMeta("portrait_id").AsString() != id.Value.ToString()) continue;
                view.Texture = active ?? SupporterMark(id);
                if (active != null) ApplyCircuitCredit(view, id, selected);
                else
                {
                    if (view.HasMeta("portrait_sheet")) view.RemoveMeta("portrait_sheet");
                    if (view.HasMeta("portrait_cell")) view.RemoveMeta("portrait_cell");
                    view.SetMeta("portrait_kind", "initials");
                    view.AccessibilityName = CharacterName(id);
                }
            }
            Show();
            opener.GrabFocus();
        }

        void Show()
        {
            ClearChildren(strip);
            previous.Disabled = page <= 0;
            next.Disabled = page + row >= options.Length;
            position.Text = options.Length == 0 ? "" : $"{page + 1}–{Math.Min(page + row, options.Length)} / {options.Length}";
            restore.Disabled = current == primary.Number;
            notice.Text = DesignKitPreview.Portrait(id, _world.RandomSeed) == null
                ? BiographyText("Local portrait unavailable. Showing initials.", "Портрет недоступен. Показаны инициалы.")
                : BiographyText($"Illustration · P-{current:D3}", $"Иллюстрация · P-{current:D3}");
            var skipped = false;
            foreach (var item in options.Skip(page).Take(row))
            {
                var image = CircuitPortraits.Texture(item.Number, item.Sha256);
                if (image == null) { skipped = true; continue; }
                var pick = AddButton(strip, "", () => Choose(item.Number));
                pick.Name = $"portrait-pick-{item.Number}";
                pick.AccessibilityName = pick.TooltipText = BiographyText($"Use P-{item.Number:D3}", $"Выбрать P-{item.Number:D3}");
                pick.ThemeTypeVariation = TerraceDesign.PaperLink;
                pick.CustomMinimumSize = new Vector2(108, 108);
                pick.Icon = image;
                pick.ExpandIcon = true;
                pick.IconAlignment = HorizontalAlignment.Center;
                pick.Disabled = current == item.Number;
            }
            if (skipped) notice.Text += BiographyText(" · Missing print", " · Нет иллюстрации");
        }
        opener = RoomLink(subject, BiographyText("Choose a portrait", "Выбрать портрет"), () =>
        {
            box.Visible = !box.Visible;
            if (box.Visible) Show();
        });
        opener.Name = "portrait-options";
        subject.MoveChild(opener, box.GetIndex());
    }
}

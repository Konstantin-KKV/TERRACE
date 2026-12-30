using System;
using System.Text;
using System.Collections.Generic;
using Godot;

// Display and sound preferences for the whole client. Stored in user://presentation.cfg only;
// campaign saves and user://interface.cfg are never read or written here.
internal static class PresentationSettingsDialog
{
    internal const string SettingsPath = "user://presentation.cfg";

    // Stable node names for input tests.
    internal const string DialogName = "presentation-settings";
    internal const string VolumeName = "presentation-volume";
    internal const string VolumeValueName = "presentation-volume-value";
    internal const string ModeName = "presentation-mode";
    internal const string WindowSizeName = "presentation-window-size";
    internal const string WindowSizeNoteName = "presentation-window-size-note";
    internal const string ScaleName = "presentation-scale";
    internal const string StatusName = "presentation-status";
    internal const string ApplyName = "presentation-apply";
    internal const string CancelName = "presentation-cancel";

    internal const float NormalScale = 1.0f;
    internal const float LargerScale = 1.25f;

    private const string Section = "presentation";
    private const ulong MaxSettingsBytes = 4096;
    private const int MasterBus = 0;
    private const int VolumeStep = 5;
    private const float SilentDb = -80f;

    // Item id 0 in the size selector means "leave the window size alone"; ids 1..n index this table.
    private static readonly Vector2I[] WindowSizes = { new(1280, 720), new(1920, 1080), new(2560, 1440) };

    internal static bool ReducedMotion { get; private set; }
    internal enum WorkspaceKeys { Alt, ControlShift, Off }
    internal static WorkspaceKeys Keys { get; private set; }
    internal static string WorkspaceKey(int number) => Keys switch
    {
        WorkspaceKeys.Alt => $"Alt + {number}",
        WorkspaceKeys.ControlShift => $"Ctrl + Shift + {number}",
        _ => string.Empty
    };

    private readonly record struct Access(bool DisableFlashes, bool ReducedLighting, bool ReducedSmoke,
        bool ReducedCrowdMotion, bool DisableCameraShake, bool MuteAmbience, bool NeutralSymbols, bool BriefNotices);
    private static Access _access;
    internal static bool DisableFlashes => ReducedMotion || _access.DisableFlashes;
    internal static bool ReducedLighting => _access.ReducedLighting;
    internal static bool ReducedSmoke => _access.ReducedSmoke;
    internal static bool ReducedCrowdMotion => ReducedMotion || _access.ReducedCrowdMotion;
    internal static bool DisableCameraShake => ReducedMotion || _access.DisableCameraShake;
    internal static bool MuteAmbience => _access.MuteAmbience;
    internal static bool NeutralSymbols => _access.NeutralSymbols;
    internal static bool BriefNotices => _access.BriefNotices;

    private readonly record struct Levels(int Interface, int Environment, int Stadium, int Travel, int Chants,
        int Percussion, int Atmosphere, int Music, int Reactions)
    {
        internal int For(PresentationAudio.Channel channel) => channel switch
        {
            PresentationAudio.Channel.Music => Music,
            PresentationAudio.Channel.Reactions => Reactions,
            PresentationAudio.Channel.Interface => Interface,
            PresentationAudio.Channel.Environment => Environment,
            PresentationAudio.Channel.Stadium => Stadium,
            PresentationAudio.Channel.Travel => Travel,
            PresentationAudio.Channel.Chants => Chants,
            PresentationAudio.Channel.Percussion => Percussion,
            PresentationAudio.Channel.Atmosphere => Atmosphere,
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };

        internal static Levels Read(Func<PresentationAudio.Channel, int> read) =>
            new(read(PresentationAudio.Channel.Interface), read(PresentationAudio.Channel.Environment),
                read(PresentationAudio.Channel.Stadium), read(PresentationAudio.Channel.Travel),
                read(PresentationAudio.Channel.Chants), read(PresentationAudio.Channel.Percussion),
                read(PresentationAudio.Channel.Atmosphere), read(PresentationAudio.Channel.Music),
                read(PresentationAudio.Channel.Reactions));
    }

    private readonly record struct Settings(int Volume, bool Fullscreen, int SizeId, bool Larger, Levels Mix, bool ReducedMotion, Access Access, WorkspaceKeys Keys);
    private static string ChannelKey(PresentationAudio.Channel channel) => channel.ToString().ToLowerInvariant() + "_volume";

    /// <summary>Applies previously saved settings. Does nothing when no valid settings file exists.</summary>
    internal static void ApplySaved(Window window)
    {
        if (!GodotObject.IsInstanceValid(window)) return;
        PresentationAudio.EnsureBuses();
        PresentationAudio.Install(window);
        if (TryRead(out var saved)) Apply(window, saved);
    }

    /// <summary>Opens the dialog over <paramref name="parent"/>. Live settings change only on a saved Apply.</summary>
    internal static void Open(Control parent, bool russian, Action applied = null)
    {
        if (!GodotObject.IsInstanceValid(parent) || !parent.IsInsideTree()) return;
        if (parent.GetNodeOrNull<Window>(DialogName) is { } open)
        {
            open.GrabFocus();
            return;
        }

        string T(string english, string russianText) => russian ? russianText : english;

        var root = parent.GetTree().Root;
        var previousFocus = parent.GetViewport().GuiGetFocusOwner();
        var initial = TryRead(out var saved) ? saved : Live(root);

        var dialog = new ConfirmationDialog
        {
            Name = DialogName,
            Title = T("Display and sound", "Экран и звук"),
            OkButtonText = T("Apply", "Применить"),
            CancelButtonText = T("Cancel", "Отмена"),
            DialogHideOnOk = false
        };
        dialog.GetOkButton().Name = ApplyName;
        dialog.GetCancelButton().Name = CancelName;

        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 12);
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 25);
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(525, 0) };
        var right = new VBoxContainer { CustomMinimumSize = new Vector2(540, 0) };
        foreach (var column in new[] { left, right }) column.AddThemeConstantOverride("separation", 10);
        columns.AddChild(left);
        columns.AddChild(new VSeparator());
        columns.AddChild(right);
        body.AddChild(columns);
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 5);
        body.Theme = new Theme { DefaultFont = GD.Load<Font>("res://fonts/IBMPlexSans.ttf") };

        // A popup can inherit the campaign's dark ink for paper labels.
        // Give the sound desk its own stock and explicit foreground colours.
        var face = body.Theme.DefaultFont;
        body.Theme.DefaultFontSize = 19;
        TerraceDesign.PrintedControls(body.Theme, TerraceKitArt.Typeface("ibm-plex-sans", face), true);
        TerraceDesign.BindWindow(dialog, face, false);
        dialog.AddThemeStyleboxOverride("panel", TerraceDesign.Binding("modal", 24, 17, TerraceDesign.Panel, TerraceDesign.Rule));
        var heading = new Label { Text = T("01   /   SOUND MIX", "01   /   ЗВУК") };
        heading.AddThemeColorOverride("font_color", TerraceDesign.Focus);
        heading.AddThemeFontOverride("font", TerraceKitArt.Typeface("oswald", face));
        heading.AddThemeFontSizeOverride("font_size", 25);
        var mixer = new HBoxContainer { Name = "presentation-mix-header" };
        heading.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        mixer.AddChild(heading);
        left.AddChild(mixer);
        TerraceDesign.Command(dialog.GetOkButton(), "primary", 20, 7);
        TerraceDesign.Command(dialog.GetCancelButton(), "secondary", 20, 7);
        foreach (var command in new[] { dialog.GetOkButton(), dialog.GetCancelButton() })
        {
            command.AddThemeFontOverride("font", body.Theme.DefaultFont);
            command.AddThemeFontSizeOverride("font_size", 19);
        }

        // Master volume.
        var sound = new HBoxContainer();
        sound.AddThemeConstantOverride("separation", 20);
        left.AddChild(sound);
        sound.AddChild(new Label { Text = T("Master volume", "Общая громкость") });
        var volumeRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var volume = new HSlider
        {
            Name = VolumeName,
            MinValue = 0,
            MaxValue = 100,
            Step = VolumeStep,
            Value = initial.Volume,
            CustomMinimumSize = new Vector2(260, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FocusMode = Control.FocusModeEnum.All
        };
        var volumeValue = new Label
        {
            Name = VolumeValueName,
            Text = $"{initial.Volume}%",
            CustomMinimumSize = new Vector2(56, 0),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        volume.ValueChanged += value => volumeValue.Text = $"{(int)Math.Round(value)}%";
        volumeRow.AddChild(volume);
        volumeRow.AddChild(volumeValue);
        sound.AddChild(volumeRow);
        var meter = new Control { CustomMinimumSize = new Vector2(188, 21), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore };
        mixer.AddChild(meter);
        meter.Draw += () =>
        {
            var step = meter.Size.X / 20;
            for (int i = 0; i < 20; i++)
            {
                var height = 6 + i * .72f;
                meter.DrawRect(new Rect2(i * step, meter.Size.Y - height, step - 2, height),
                    i * VolumeStep < volume.Value ? TerraceDesign.Focus : TerraceDesign.Rule);
            }
        };
        volume.ValueChanged += _ => meter.QueueRedraw();
        left.AddChild(new HSeparator());
        left.AddChild(grid);

        void StyleFader(HSlider fader, Label reading)
        {
            fader.AddThemeStyleboxOverride("slider", TerraceDesign.FlatStyle(TerraceDesign.PanelPressed, TerraceDesign.Rule, 1, 4, 0));
            foreach (var item in new[] { "grabber_area", "grabber_area_highlight" })
                fader.AddThemeStyleboxOverride(item, TerraceDesign.FlatStyle(TerraceDesign.Focus, TerraceDesign.Focus, 1, 4, 0));
            reading.AddThemeFontOverride("font", TerraceKitArt.Typeface("ibm-plex-mono", face));
            reading.AddThemeFontSizeOverride("font_size", 17);
            reading.HorizontalAlignment = HorizontalAlignment.Right;
        }
        StyleFader(volume, volumeValue);
        HSlider Fader(string key, string name, int gain)
        {
            grid.AddChild(new Label { Text = name });
            var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            grid.AddChild(row);
            var slider = new HSlider
            {
                Name = "presentation-volume-" + key, AccessibilityName = name,
                MinValue = 0, MaxValue = 100, Step = VolumeStep, Value = gain,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                FocusMode = Control.FocusModeEnum.All, TooltipText = name
            };
            row.AddChild(slider);
            var level = new Label { Text = $"{(int)slider.Value}%", CustomMinimumSize = new Vector2(56, 0) };
            row.AddChild(level);
            slider.ValueChanged += amount => level.Text = $"{(int)amount}%";
            StyleFader(slider, level);
            return slider;
        }
        var gains = new Dictionary<PresentationAudio.Channel, HSlider>();
        foreach (var channel in Enum.GetValues<PresentationAudio.Channel>())
        {
            var name = channel switch
            {
                PresentationAudio.Channel.Music => T("Music · stand", "Музыка трибуны"),
                PresentationAudio.Channel.Interface => T("Buttons and paper", "Кнопки и бумага"),
                PresentationAudio.Channel.Environment => T("Room", "Помещение"),
                PresentationAudio.Channel.Stadium => T("Stands", "Трибуны"),
                PresentationAudio.Channel.Travel => T("Travel", "Дорога"),
                PresentationAudio.Channel.Chants => T("Chants", "Заряды"),
                PresentationAudio.Channel.Percussion => T("Drums", "Барабаны"),
                PresentationAudio.Channel.Reactions => T("Claps and whistle", "Хлопки и свисток"),
                PresentationAudio.Channel.Atmosphere => T("Display effects", "Эффекты показа"),
                _ => throw new ArgumentOutOfRangeException(nameof(channel))
            };
            gains.Add(channel,Fader(channel.ToString().ToLowerInvariant(),name,initial.Mix.For(channel)));
        }
        var music = gains[PresentationAudio.Channel.Music];
        music.TooltipText = music.AccessibilityDescription = T(
            "Singing, drums and recorded chants. Clapping and crowd noise stay on their own controls.",
            "Пение, барабаны и записи зарядов. Хлопки и шум трибун регулируются отдельно.");
        CheckButton Switch(Control host, string key, string label, bool active)
        {
            var toggle = new CheckButton { Name = "presentation-" + key, Text = label, AccessibilityName = label,
                ButtonPressed = active, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            host.AddChild(toggle);
            return toggle;
        }
        left.AddChild(new HSeparator());
        var mute = Switch(left, "mute-ambience", T("Mute background sound", "Без фоновых звуков"), initial.Access.MuteAmbience);
        mute.TooltipText = T("Keep button sounds and manual chant playback.", "Оставить кнопки и прослушивание зарядов вручную.");

        var keyRow = new HBoxContainer();
        left.AddChild(keyRow);
        var keyLabel = T("Workspace keys", "Клавиши разделов");
        keyRow.AddChild(new Label { Text = keyLabel, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var keys = new OptionButton { Name = "presentation-workspace-keys", AccessibilityName = keyLabel };
        keys.AddItem("Alt + 1–8");
        keys.AddItem("Ctrl + Shift + 1–8");
        keys.AddItem(T("Off", "Выключены"));
        keys.Select((int)initial.Keys);
        keyRow.AddChild(keys);

        grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 8);
        right.AddChild(grid);
        var display = new Label { Text = T("02   /   DISPLAY", "02   /   ЭКРАН") };
        display.AddThemeColorOverride("font_color", TerraceDesign.Focus);
        display.AddThemeFontOverride("font", heading.GetThemeFont("font"));
        display.AddThemeFontSizeOverride("font_size", 25);
        grid.AddChild(display);
        var displayPreview = new Label { Name = "presentation-selection", HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center };
        displayPreview.AddThemeFontSizeOverride("font_size", 17);
        grid.AddChild(displayPreview);
        // Windowed / fullscreen.
        grid.AddChild(new Label { Text = T("Display mode", "Режим экрана") });
        var mode = new OptionButton { Name = ModeName, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        mode.AddItem(T("Windowed", "В окне"), 0);
        mode.AddItem(T("Fullscreen", "Во весь экран"), 1);
        mode.Select(initial.Fullscreen ? 1 : 0);
        grid.AddChild(mode);

        // Window size. Sizes this display cannot hold are listed but disabled.
        grid.AddChild(new Label { Text = T("Window size", "Размер окна") });
        var size = new OptionButton { Name = WindowSizeName, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        size.AddItem(T("Keep current size", "Не менять размер"), 0);
        var anyUnavailable = false;
        for (var i = 0; i < WindowSizes.Length; i++)
        {
            var fits = Fits(root, WindowSizes[i]);
            anyUnavailable |= !fits;
            var label = $"{WindowSizes[i].X} × {WindowSizes[i].Y}";
            size.AddItem(fits ? label : label + T(" (unavailable)", " (недоступно)"), i + 1);
            size.SetItemDisabled(i + 1, !fits);
        }
        var savedSizeDropped = initial.SizeId > 0 && size.IsItemDisabled(initial.SizeId);
        size.Select(savedSizeDropped ? 0 : initial.SizeId);
        grid.AddChild(size);

        var spacer = new Control();
        grid.AddChild(spacer);
        var sizeNote = new Label
        {
            Name = WindowSizeNoteName,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(320, 0)
        };
        grid.AddChild(sizeNote);

        void RefreshSizeState()
        {
            var fullscreen = mode.Selected == 1;
            size.Disabled = fullscreen;
            if (fullscreen)
                sizeNote.Text = T("Window size is used in windowed mode only.", "Размер окна действует только в оконном режиме.");
            else if (anyUnavailable)
                sizeNote.Text = T("Unavailable sizes do not fit on this display.", "Недоступные размеры не помещаются на этом экране.");
            else
                sizeNote.Text = string.Empty;
            spacer.Visible = sizeNote.Visible = sizeNote.Text.Length > 0;
        }
        mode.ItemSelected += _ => RefreshSizeState();
        RefreshSizeState();

        // Interface scale.
        grid.AddChild(new Label { Text = T("Interface scale", "Масштаб интерфейса") });
        var scale = new OptionButton { Name = ScaleName, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scale.AddItem(T("Normal", "Обычный"), 0);
        scale.AddItem(T("Larger", "Крупнее"), 1);
        scale.Select(initial.Larger ? 1 : 0);
        grid.AddChild(scale);
        void ShowSelection()
        {
            var window = mode.Selected == 1 ? mode.Text : size.Selected == 0 ? mode.Text : size.Text;
            displayPreview.Text = window + "   /   " + (scale.Selected == 1 ? "125%" : "100%");
        }
        mode.ItemSelected += _ => ShowSelection();
        size.ItemSelected += _ => ShowSelection();
        scale.ItemSelected += _ => ShowSelection();
        ShowSelection();

        right.AddChild(new HSeparator());
        var access = new Label { Text = T("03   /   ACCESSIBILITY", "03   /   ДОСТУПНОСТЬ") };
        access.AddThemeColorOverride("font_color", TerraceDesign.Focus);
        access.AddThemeFontOverride("font", heading.GetThemeFont("font"));
        access.AddThemeFontSizeOverride("font_size", 25);
        right.AddChild(access);
        var effects = new GridContainer { Columns = 2 };
        effects.AddThemeConstantOverride("h_separation", 12);
        effects.AddThemeConstantOverride("v_separation", 8);
        right.AddChild(effects);
        var reducedMotion = Switch(effects, "reduced-motion", T("Reduce motion", "Меньше движения"), initial.ReducedMotion);
        var flashes = Switch(effects, "disable-flashes", T("No flashes", "Без вспышек"), initial.Access.DisableFlashes);
        var lighting = Switch(effects, "reduced-lighting", T("Dim the lights", "Приглушить свет"), initial.Access.ReducedLighting);
        var smoke = Switch(effects, "reduced-smoke", T("Less smoke", "Меньше дыма"), initial.Access.ReducedSmoke);
        var crowd = Switch(effects, "reduced-crowd-motion", T("Calmer crowd", "Спокойнее трибуны"), initial.Access.ReducedCrowdMotion);
        var shake = Switch(effects, "disable-camera-shake", T("No camera shake", "Без тряски камеры"), initial.Access.DisableCameraShake);
        var neutral = Switch(right, "neutral-symbols", T("Text in place of symbol thumbnails", "Текст вместо миниатюр символов"), initial.Access.NeutralSymbols);
        neutral.AccessibilityDescription = neutral.TooltipText = T(
            "Use text for flags, seals, motif lists and personal covers. Designs, match displays and original evidence stay visible.",
            "Заменяет флаги, печати, значки в списках и на обложках. Эскизы, показы на матчах и оригиналы в архиве остаются видны.");
        var brief = Switch(right, "brief-notices", T("Brief health and household notices", "Кратко о здоровье и расходах"), initial.Access.BriefNotices);
        brief.AccessibilityDescription = brief.TooltipText = T(
            "Use short summaries for personal absences, care and tight budgets. Amounts, dates and gameplay effects are unchanged.",
            "Краткие записи о пропусках, уходе и нехватке средств. Суммы, даты и последствия решений сохраняются.");
        // Show the effective overrides without losing the user's individual choices when reduced motion is turned off.
        void ShowOverrides(bool reduced)
        {
            foreach (var control in new[] { flashes, crowd, shake })
            {
                if (reduced) control.SetMeta("preferred", control.ButtonPressed);
                control.Disabled = reduced;
                if (control.HasMeta("preferred")) control.SetPressedNoSignal(reduced || control.GetMeta("preferred").AsBool());
            }
        }
        bool Preference(CheckButton control) => control.Disabled ? control.GetMeta("preferred").AsBool() : control.ButtonPressed;
        reducedMotion.Toggled += ShowOverrides;
        ShowOverrides(initial.ReducedMotion);

        var status = new Label
        {
            Name = StatusName,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(420, 0),
            Text = savedSizeDropped
                ? T("The saved window size does not fit on this display.", "Сохранённый размер окна не помещается на этом экране.")
                : string.Empty
        };
        body.AddChild(status);
        dialog.AddChild(body);
        foreach (var child in body.FindChildren("*", "Label", true, false))
            if (child is Label label && label != heading && label != display && label != access)
                label.AddThemeColorOverride("font_color", label == status ? TerraceDesign.Focus : TerraceDesign.Text);
        volume.AccessibilityName = T("Master volume", "Общая громкость");
        foreach (var gain in gains.Values) gain.AccessibilityName = gain.TooltipText;

        dialog.Confirmed += () =>
        {
            var chosen = new Settings(
                Math.Clamp((int)Math.Round(volume.Value), 0, 100),
                mode.Selected == 1,
                size.GetSelectedId(),
                scale.Selected == 1, Levels.Read(channel => (int)gains[channel].Value), reducedMotion.ButtonPressed,
                new Access(Preference(flashes), lighting.ButtonPressed, smoke.ButtonPressed, Preference(crowd),
                    Preference(shake), mute.ButtonPressed, neutral.ButtonPressed, brief.ButtonPressed), (WorkspaceKeys)keys.Selected);
            if (!Write(chosen))
            {
                status.Text = T(
                    "Settings could not be saved. Nothing was changed.",
                    "Не удалось сохранить настройки. Ничего не изменено.");
                return;
            }

            Apply(root, chosen);
            applied?.Invoke();
            dialog.Hide();
        };

        // Apply-success, Cancel, Escape and the title-bar close all end here.
        dialog.VisibilityChanged += () =>
        {
            if (dialog.Visible) return;
            if (GodotObject.IsInstanceValid(previousFocus) && previousFocus.IsInsideTree() && previousFocus.IsVisibleInTree())
                previousFocus.GrabFocus();
            dialog.QueueFree();
        };

        parent.AddChild(dialog);
        dialog.PopupCentered();
        // Deferred so it lands after the dialog's own default focus; Enter then cannot apply by accident.
        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(volume) && volume.IsInsideTree()) volume.GrabFocus();
        }).CallDeferred();
    }

    private static Settings Live(Window window)
    {
        var linear = Mathf.DbToLinear(AudioServer.GetBusVolumeDb(MasterBus));
        var volume = AudioServer.IsBusMute(MasterBus) ? 0
            : Math.Clamp((int)Math.Round(linear * 100f / VolumeStep) * VolumeStep, 0, 100);
        return new Settings(volume, IsFullscreen(window), 0, window.ContentScaleFactor >= (NormalScale + LargerScale) / 2f,
            Levels.Read(PresentationAudio.Gain), ReducedMotion, _access, Keys);
    }

    private static ulong _displayRequest;

    private static void Apply(Window window, Settings settings)
    {
        var request = ++_displayRequest;
        var effectsChanged = ReducedMotion != settings.ReducedMotion ||
            _access.DisableFlashes != settings.Access.DisableFlashes ||
            _access.ReducedLighting != settings.Access.ReducedLighting ||
            _access.ReducedSmoke != settings.Access.ReducedSmoke ||
            _access.ReducedCrowdMotion != settings.Access.ReducedCrowdMotion;
        Keys = settings.Keys;
        ReducedMotion = settings.ReducedMotion;
        var refresh = _access.NeutralSymbols != settings.Access.NeutralSymbols;
        _access = settings.Access;
        if (refresh) SymbolBlock.Refresh(window.GetTree());
        if (effectsChanged) StandSectionProof.RefreshEffects(window.GetTree());
        foreach (var channel in Enum.GetValues<PresentationAudio.Channel>())
            PresentationAudio.SetGain(channel, settings.Mix.For(channel));
        AudioServer.SetBusMute(MasterBus, settings.Volume == 0);
        AudioServer.SetBusVolumeDb(MasterBus, settings.Volume <= 0 ? SilentDb : Mathf.LinearToDb(settings.Volume / 100f));
        PresentationAudio.Refresh();
        window.ContentScaleFactor = settings.Larger ? LargerScale : NormalScale;

        if (settings.Fullscreen)
        {
            if (!IsFullscreen(window)) window.Mode = Window.ModeEnum.Fullscreen;
            return;
        }

        // Decide what fits before leaving fullscreen: the mode change may not be reflected immediately.
        var resize = settings.SizeId > 0 && Fits(window, WindowSizes[settings.SizeId - 1]);
        var returning = IsFullscreen(window);
        if (returning || resize && window.Mode != Window.ModeEnum.Windowed)
            window.Mode = Window.ModeEnum.Windowed;
        if (!resize) return;

        var target = WindowSizes[settings.SizeId - 1];
        if (!returning)
        {
            window.Size = target;
            window.MoveToCenter();
            return;
        }

        // macOS restores the old frame asynchronously on leaving a full-screen
        // Space. A size set in the same event can be discarded by that restore.
        // Wait for the window manager and stop if a newer Apply supersedes us.
        void Settle(int remaining)
        {
            if (_displayRequest != request || !GodotObject.IsInstanceValid(window) || !window.IsInsideTree())
                return;
            if (window.Mode == Window.ModeEnum.Windowed)
            {
                if (window.Size == target && DisplayServer.WindowGetSize(window.GetWindowId()) == target)
                    return;
                if (Fits(window, target))
                {
                    window.Size = target;
                    window.MoveToCenter();
                }
            }
            if (remaining > 0)
                window.GetTree().CreateTimer(.1, true, false, true).Timeout += () => Settle(remaining - 1);
        }
        // Some window managers complete synchronously. An early equality check
        // in that event would miss a pending native frame reset.
        window.GetTree().CreateTimer(.1, true, false, true).Timeout += () => Settle(18);
    }

    private static bool IsFullscreen(Window window) =>
        window.Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen;

    // A size is offered only when the client area plus the window frame fits the usable screen area.
    // Unknown screen metrics (for example a headless display) mean no size is offered.
    private static bool Fits(Window window, Vector2I size)
    {
        var usable = DisplayServer.ScreenGetUsableRect(window.CurrentScreen).Size;
        if (usable.X <= 0 || usable.Y <= 0) return false;

        if (window.Mode == Window.ModeEnum.Windowed)
        {
            var frame = window.GetSizeWithDecorations() - window.Size;
            return size.X + Math.Max(0, frame.X) <= usable.X && size.Y + Math.Max(0, frame.Y) <= usable.Y;
        }

        // Frame size is not measurable outside windowed mode; require spare height for a title bar.
        return size.X <= usable.X && size.Y < usable.Y;
    }

    private static bool TryRead(out Settings settings)
    {
        settings = default;
        if (!FileAccess.FileExists(SettingsPath)) return false;

        string text;
        using (var file = FileAccess.Open(SettingsPath, FileAccess.ModeFlags.Read))
        {
            if (file == null) return false;
            var length = file.GetLength();
            if (length == 0 || length > MaxSettingsBytes) return false;
            text = Encoding.UTF8.GetString(file.GetBuffer((long)length));
        }

        using var config = new ConfigFile();
        if (config.Parse(text) != Error.Ok || !config.HasSection(Section)) return false;

        var volume = Math.Clamp(ReadInt(config, "master_volume", 100), 0, 100);
        var fullscreen = ReadString(config, "mode") == "fullscreen";
        var larger = ReadString(config, "interface_scale") == "larger";
        var width = ReadInt(config, "window_width", 0);
        var height = ReadInt(config, "window_height", 0);
        var sizeId = 0;
        for (var i = 0; i < WindowSizes.Length; i++)
            if (WindowSizes[i].X == width && WindowSizes[i].Y == height) sizeId = i + 1;

        // Old saves had a single stadium bus. Splitting it must never resurrect muted chants.
        var oldStand = Math.Clamp(ReadInt(config, "stadium_volume", 100), 0, 100);
        int Default(PresentationAudio.Channel channel) => channel is PresentationAudio.Channel.Chants
            or PresentationAudio.Channel.Percussion or PresentationAudio.Channel.Atmosphere
                ? Math.Min(oldStand, PresentationAudio.DefaultGain(channel)) : PresentationAudio.DefaultGain(channel);
        // A pre-split profile may have silenced applause, the whistle or both.
        // Inherit the quieter of their two previous sends until explicitly set.
        int ReadLevel(PresentationAudio.Channel channel)
        {
            var fallback = channel == PresentationAudio.Channel.Reactions
                ? Math.Min(ReadLevel(PresentationAudio.Channel.Percussion), ReadLevel(PresentationAudio.Channel.Atmosphere))
                : Default(channel);
            return Math.Clamp(ReadInt(config, ChannelKey(channel), fallback), 0, 100);
        }
        var mix = Levels.Read(ReadLevel);
        bool On(string key) => ReadInt(config, key, 0) == 1;
        settings = new Settings(volume, fullscreen, sizeId, larger, mix, On("reduced_motion"),
            new Access(On("disable_flashes"), On("reduced_lighting"), On("reduced_smoke"), On("reduced_crowd_motion"),
                On("disable_camera_shake"), On("mute_ambience"), On("neutral_symbols"), On("brief_notices")),
            ReadInt(config, "workspace_keys", 0) switch
            {
                1 => WorkspaceKeys.ControlShift,
                2 => WorkspaceKeys.Off,
                _ => WorkspaceKeys.Alt
            });
        return true;
    }

    private static int ReadInt(ConfigFile config, string key, int fallback)
    {
        var value = config.GetValue(Section, key, fallback);
        if (value.VariantType != Variant.Type.Int) return fallback;
        return (int)Math.Clamp(value.AsInt64(), 0L, 100000L);
    }

    private static string ReadString(ConfigFile config, string key)
    {
        var value = config.GetValue(Section, key, string.Empty);
        return value.VariantType == Variant.Type.String ? value.AsString() : string.Empty;
    }

    // True only when the file was saved and reads back as exactly what was asked for.
    private static bool Write(Settings settings)
    {
        var chosen = settings.SizeId > 0 ? WindowSizes[settings.SizeId - 1] : Vector2I.Zero;
        using var config = new ConfigFile();
        config.SetValue(Section, "version", 3);
        config.SetValue(Section, "disable_flashes", settings.Access.DisableFlashes ? 1 : 0);
        config.SetValue(Section, "reduced_lighting", settings.Access.ReducedLighting ? 1 : 0);
        config.SetValue(Section, "reduced_smoke", settings.Access.ReducedSmoke ? 1 : 0);
        config.SetValue(Section, "reduced_crowd_motion", settings.Access.ReducedCrowdMotion ? 1 : 0);
        config.SetValue(Section, "disable_camera_shake", settings.Access.DisableCameraShake ? 1 : 0);
        config.SetValue(Section, "neutral_symbols", settings.Access.NeutralSymbols ? 1 : 0);
        config.SetValue(Section, "brief_notices", settings.Access.BriefNotices ? 1 : 0);
        config.SetValue(Section, "mute_ambience", settings.Access.MuteAmbience ? 1 : 0);
        config.SetValue(Section, "reduced_motion", settings.ReducedMotion ? 1 : 0);
        foreach (var channel in Enum.GetValues<PresentationAudio.Channel>())
            config.SetValue(Section, ChannelKey(channel), settings.Mix.For(channel));
        config.SetValue(Section, "master_volume", settings.Volume);
        config.SetValue(Section, "mode", settings.Fullscreen ? "fullscreen" : "windowed");
        config.SetValue(Section, "window_width", chosen.X);
        config.SetValue(Section, "window_height", chosen.Y);
        config.SetValue(Section, "workspace_keys", (int)settings.Keys);
        config.SetValue(Section, "interface_scale", settings.Larger ? "larger" : "normal");

        var error = DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("user://"));
        if (error == Error.Ok) error = config.Save(SettingsPath);
        return error == Error.Ok && TryRead(out var written) && written == settings;
    }
}

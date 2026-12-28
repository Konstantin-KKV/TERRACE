using System;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private Button _faceButton;
    private StandTypeface _selectedTypeface;

    private string LetterFaceName(StandTypeface face) => face switch
    {
        StandTypeface.RobotoCondensed => "Roboto Condensed",
        StandTypeface.IBMPlexSans => "IBM Plex Sans",
        StandTypeface.PTSerif => "PT Serif",
        StandTypeface.PTSans => "PT Sans",
        _ => BiographyText("Club standard", "Клубный")
    };

    private void BuildLetterFaces(Container row)
    {
        _faceButton = AddButton(row, "", OpenLetterFaces);
        _faceButton.Name = "design-font";
        _faceButton.CustomMinimumSize = new Vector2(220,44);
        _faceButton.AddThemeFontSizeOverride("font_size",19);
        SetLetterFace(StandTypeface.Campaign);
    }

    private void SetLetterFace(StandTypeface face)
    {
        _selectedTypeface = face;
        var font = StandLetter.Face(face, _displayFont) ?? _displayFont;
        _faceButton.Text = BiographyText("Font · ", "Шрифт · ") + LetterFaceName(face);
        _faceButton.AccessibilityName = _faceButton.Text;
        _faceButton.TooltipText = BiographyText("Compare typefaces for this lettering", "Сравнить шрифты для этой надписи");
        _faceButton.AddThemeFontOverride("font",font);
        _elementLetters.AddThemeFontOverride("font",font);
    }

    private void OpenLetterFaces()
    {
        string T(string en, string ru) => BiographyText(en, ru);
        var host = new Window { Name = "design-fonts", Title = _faceButton.Text, Theme = _campaignFrame,
            Transient = true, Exclusive = true, Borderless = true, Visible = false };
        AddChild(host);
        void Close()
        {
            host.Hide();
            host.Name = "closing-fonts-" + host.GetInstanceId();
            host.QueueFree();
            _faceButton.GrabFocus();
        }
        host.CloseRequested += Close;
        host.WindowInput += e =>
        {
            if (e is not InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.Escape }) return;
            host.SetInputAsHandled();
            Close();
        };
        var frame = new PanelContainer();
        host.AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(frame,"panel",TerraceDesign.FlatStyle(TerraceDesign.Panel,TerraceDesign.Rule,28,20));
        var page = ColumnBody(frame);
        page.AddThemeConstantOverride("separation",14);
        var header = Columns(page);
        var title = BoldLabel(header, T("LETTERING · TYPE SAMPLES", "НАДПИСЬ · ОБРАЗЦЫ ШРИФТА"), 31, TerraceDesign.Text);
        title.AddThemeFontOverride("font",_displayFont);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddButton(header,T("Back to sketch", "К эскизу"),Close).CustomMinimumSize = new Vector2(160,46);

        var text = string.IsNullOrWhiteSpace(_elementLetters.Text) ? "СЕКТОР · STAND 12" : _elementLetters.Text;
        Button selected = null;
        bool missing = false, substitute = false;
        foreach (var style in Enum.GetValues<StandTypeface>())
        {
            var font = StandLetter.Face(style, _displayFont);
            var row = Columns(page,20);
            var key = AddButton(row,LetterFaceName(style),() =>
            {
                SetLetterFace(style);
                ApplyLayerForm("typeface");
                Close();
            });
            key.Name = "design-font-" + style;
            key.CustomMinimumSize = new Vector2(260,64);
            key.AddThemeFontSizeOverride("font_size",23);
            key.Disabled = font == null;
            if (key.Disabled)
            {
                OverviewLabel(row,T("Unavailable · printing with a substitute", "Недоступен · для печати выбран запасной шрифт"),
                    19,TerraceDesign.Focus);
                continue;
            }
            key.AddThemeFontOverride("font", font);
            if (style == _selectedTypeface)
            {
                selected = key;
                key.ToggleMode = true;
                key.ButtonPressed = true;
            }
            var sample = new Label { Text = "Аа Ёё  Aa Žž  09", MouseFilter = MouseFilterEnum.Ignore,
                VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(234,0) };
            sample.AddThemeFontOverride("font", font);
            sample.AddThemeFontSizeOverride("font_size",28);
            row.AddChild(sample);
            // Reuse cell resolution here as on the stand, including per-character fallback.
            var proof = new RichTextLabel { Name = "design-font-proof-" + style, BbcodeEnabled = false,
                AutowrapMode = TextServer.AutowrapMode.Arbitrary, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
                VerticalAlignment = VerticalAlignment.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            proof.AddThemeFontSizeOverride("normal_font_size",31);
            proof.AddThemeColorOverride("default_color",TerraceDesign.Focus);
            row.AddChild(proof);
            bool usedFallback = false;
            foreach (var letter in text)
            {
                var mark = new StandLetter(letter, style).Resolve(_displayFont);
                missing |= !mark.Supported;
                usedFallback |= mark.Substituted;
                proof.PushFont(mark.Font);
                proof.AddText(mark.Text);
                proof.Pop();
            }
            // Measure the composed sample, including each substituted face.
            // Short lines keep the large type. Longer lines use both rows.
            void FitSample()
            {
                if (proof.Size.X<=0 || proof.Size.Y<=0) return;
                for (int size=31;size>=13;size--)
                {
                    proof.AddThemeFontSizeOverride("normal_font_size",size);
                    if (proof.GetContentWidth()<=proof.Size.X && proof.GetContentHeight()<=proof.Size.Y) break;
                }
            }
            proof.Resized+=FitSample;
            proof.AccessibilityName=LetterFaceName(style);
            proof.AccessibilityDescription=proof.GetParsedText();
            if (usedFallback)
            {
                substitute = true;
                key.Text += " *";
            }
        }
        var note = missing ? T("“?” replaces missing characters. Original text kept.", "«?» заменяет недоступные знаки. Исходный текст сохранён.") : "";
        if (substitute)
            note += (missing ? "   " : "") + T("* Some letters use a substitute font.", "* Часть букв набрана запасным шрифтом.");
        if (text.Length>StandDesignGeometry.MaximumTextLength)
            note+=T(" Over 48 print cells."," Превышен предел в 48 ячеек.");
        if (note.Length == 0)
            note = T("Choose a face for this layer. Text and print costs stay the same.",
                "Выберите шрифт этого слоя. Надпись и стоимость печати сохранятся.");
        OverviewLabel(page,note,19,TerraceDesign.Text).Name = "design-font-note";
        host.PopupCentered(new Vector2I(1120,552));
        selected?.GrabFocus();
    }
}

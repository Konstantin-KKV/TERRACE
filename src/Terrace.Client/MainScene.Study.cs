using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using File = System.IO.File;

// Independent from game slots, achievements, receipts and the start menu's last selected career.
// Alternate between two files and publish the cursor last. A failed write never replaces the live pair.
internal sealed record StudyBookmark(int Bank, int Step, bool Complete, Guid Attempt)
{
    internal static readonly string[] Modules = ["career","join","council","finance","match","relations"];
    internal static string Folder(string module)
    {
        if (Array.IndexOf(Modules,module) < 0) throw new ArgumentOutOfRangeException(nameof(module));
        return ProjectSettings.GlobalizePath("user://practice-v1/" + module);
    }
    internal string Slot(string module) => Path.Combine(Folder(module), Bank == 0 ? "a.json" : "b.json");
    internal static StudyBookmark Read(string module)
    {
        try
        {
            var f = new FileInfo(Path.Combine(Folder(module), "bookmark.json"));
            if (f.Exists && f.Length is > 0 and < 1024 &&
                JsonSerializer.Deserialize<StudyBookmark>(File.ReadAllBytes(f.FullName)) is
                    { Bank: 0 or 1, Step: >= 0 and < 128 } page && page.Attempt != Guid.Empty && File.Exists(page.Slot(module)))
                return page;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return null;
    }
    internal void Publish(string module)
    {
        var path = Path.Combine(Folder(module),"bookmark.json");
        File.WriteAllBytes(path + ".next",JsonSerializer.SerializeToUtf8Bytes(this));
        File.Move(path + ".next",path,true);
    }
    private static string Preference => ProjectSettings.GlobalizePath("user://practice-v1/hints.txt");
    internal static bool ShowHints(bool? value = null)
    {
        try
        {
            if (value.HasValue)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Preference)!);
                File.WriteAllText(Preference + ".next",value.Value ? "on" : "off");
                File.Move(Preference + ".next",Preference,true);
            }
            return !File.Exists(Preference) || new FileInfo(Preference).Length > 16 || File.ReadAllText(Preference) != "off";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return value ?? true; }
    }
}

public partial class MainScene
{
    private sealed record StudyCue(string Text, bool ObjectiveMet, bool Last = false);
    private static readonly Terrace.Core.OrganizationId StudyNorth = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));

    private string _study;
    private Label _studyHint;
    private Button _studyGuidance;
    private Button _studyReturn;
    private int _studyStep;
    private Guid _attempt;
    private StudyBookmark _bookmark;
    private bool _studyComplete, _studyHints, _studyReady;
    private readonly HashSet<string> _studyActions = [];
    private double _studyWait;

    private string SessionSavePath() => _study == null ? ProjectSettings.GlobalizePath(SavePathFor(_saveSlot)) :
        _bookmark?.Slot(_study) ?? Path.Combine(StudyBookmark.Folder(_study),"unsaved.json");
    private string StudyFolder => _study == null ? "user://" : $"user://practice-v1/{_study}/{_attempt:N}/";
    internal void ConfigureStudy(string key)
    {
        _study = key;
        _studyHints = StudyBookmark.ShowHints();
        if (_launchResume) _bookmark = StudyBookmark.Read(key);
        _studyReady = !_launchResume;
        _launchResume = _bookmark != null;
        _attempt = _bookmark?.Attempt ?? Guid.NewGuid();
    }

    private void StartStudy()
    {
        if (_study == null) return;
        GetTree().NodeAdded += ObserveStudyButton;
        if (!_studyReady) return;
        switch (_study)
        {
            case "career": PrepareStudyCareer(); break;
            case "join": PrepareStudyJoin(); break;
            case "council": PrepareStudyCouncil(); break;
            case "match": PrepareStudyMatch(); break;
        }
    }

    private void ObserveStudyButton(Node node)
    {
        if (node is not BaseButton button || !IsAncestorOf(button) || button.HasMeta("study_observed")) return;
        button.SetMeta("study_observed",true);
        button.Pressed += () =>
        {
            if (_studyComplete || !IsInstanceValid(button) || button.Disabled) return;
            _studyActions.Add(button.Name.ToString());
            _studyWait = 0;
        };
    }

    private bool StudyVisible(string name) => FindChild(name,true,false) is Control field && field.IsVisibleInTree();
    private bool StudyTapped(string name) => _studyActions.Contains(name);

    private void BuildStudyBar(VBoxContainer page)
    {
        if (_study == null) return;
        var line = new HBoxContainer { Name = "study-strip" };
        page.AddChild(line);
        _studyHint = new Label { Name = "study-hint", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _studyHint.AddThemeColorOverride("font_color",new Color("f1cf98"));
        _studyHint.AddThemeFontSizeOverride("font_size",17);
        line.AddChild(_studyHint);
        _studyGuidance = new Button { Name = "study-guidance" };
        _studyReturn = new Button { Name = "study-return" };
        foreach (var b in new[] { _studyGuidance,_studyReturn })
        {
            TerraceDesign.Command(b,"secondary",16,6);
            line.AddChild(b);
        }
        _studyGuidance.Pressed += () =>
        {
            _studyHints = StudyBookmark.ShowHints(!_studyHints);
            _studyWait = 0;
        };
        _studyReturn.Pressed += () =>
        {
            if (_pendingCampaign != null || (_studyReady && !WriteCampaignSave(SessionSavePath()))) return;
            var menu = ProjectSettings.GetSetting("application/run/main_scene").AsString();
            if (GetTree().ChangeSceneToFile(menu) != Error.Ok) _statusLabel.Text = Ui("menu-open-failed");
        };
    }

    private void CommitStudy()
    {
        if (!_studyReady || _pendingCampaign != null) throw new IOException("Practice is still loading.");
        TickStudy(1);
        var previous = StudyBookmark.Read(_study);
        var next = new StudyBookmark(previous?.Bank == 0 ? 1 : 0,_studyStep,_studyComplete,_attempt);
        Directory.CreateDirectory(StudyBookmark.Folder(_study));
        _campaignStore.Save(_world,next.Slot(_study),writeSummary:false,compress:true);
        next.Publish(_study);
        _bookmark = next;
    }

    private void RestoreStudy()
    {
        _studyReady = true;
        _studyStep = _bookmark.Step;
        _studyComplete = _bookmark.Complete;
        _studyActions.Clear();
        _studyWait = 0;
    }

    private void TickStudy(double delta)
    {
        if ((_studyWait -= delta) > 0 || !IsInstanceValid(_studyHint)) return;
        _studyWait = .15;
        _studyGuidance.Visible = _studyReady;
        if (!_studyReady)
        {
            _studyHint.Text = BiographyText("Practice could not be restored. Your last save is unchanged. Choose Start over from Practice.",
                "Не удалось открыть занятие. Сохранение не изменено. В меню практики выберите «Сначала».");
            _studyReturn.Text = BiographyText("Exit without saving","Выйти без сохранения");
            return;
        }
        StudyCue cue = null;
        for (var pass = 0; pass < 2 && !_studyComplete; ++pass)
        {
            switch (_study)
            {
                case "career": StudyCareer(ref cue); break;
                case "join": StudyJoin(ref cue); break;
                case "council": StudyCouncil(ref cue); break;
                case "finance": StudyFinance(ref cue); break;
                case "match": StudyMatch(ref cue); break;
                case "relations": StudyRelations(ref cue); break;
            }
            if (pass > 0) break;
            if (cue?.ObjectiveMet == true)
            {
                _studyActions.Clear();
                if (cue.Last) _studyComplete = true;
                else { ++_studyStep; _studyWait = 0; }
            }
            else break;
        }
        _studyGuidance.Text = _studyHints ? BiographyText("Hide hints","Без подсказок") : BiographyText("Show hints","Подсказки");
        _studyReturn.Text = BiographyText("Save & exit practice","Сохранить и выйти");
        _studyHint.SetMeta("step",_studyStep);
        _studyHint.SetMeta("complete",_studyComplete);
        _studyHint.Text = _studyComplete ? BiographyText("Practice complete. You can keep playing in this copy.",
            "Занятие пройдено. Можно продолжать в учебной копии.") :
            BiographyText("PRACTICE","ПРАКТИКА") + "   /   " + (_studyHints && cue != null
                ? $"{_studyStep+1}   {cue.Text}" : BiographyText("Separate save","Отдельное сохранение"));
    }
}

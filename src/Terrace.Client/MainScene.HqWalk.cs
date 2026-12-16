using System;
using Godot;

public partial class MainScene
{
    // Each credit follows the existing RoomPoint.Open callback. Direct chapter
    // shortcuts and the guide's "locate" control cannot earn a credit.
    private Action<RoomPoint> _guideVisit;
    private static readonly string[] WalkPoints = { "hq-cashbook", "hq-history", "hq-agenda" };
    private const string WalkPreferences = "user://hq-walk-v1.cfg";

    private Button WalkPoint(int index) =>
        _overview.FindChild(WalkPoints[index], true, false) as Button;

    private void AddWalkCommand(Container binding, Action dismiss)
    {
        if (!_overview.IsVisibleInTree() || _guideVisit != null ||
            WalkPoint(0) == null || WalkPoint(1) == null || WalkPoint(2) == null) return;
        using var settings = new ConfigFile();
        var loaded = settings.Load(WalkPreferences) == Error.Ok;
        var index = loaded ? Math.Clamp(settings.GetValue("walk","next",0).AsInt32(),0,WalkPoints.Length) : 0;
        var tips = !loaded || settings.GetValue("walk","tips",true).AsBool();
        string T(string en, string ru) => BiographyText(en,ru);
        var label = index switch
        {
            0 => T("Show me around HQ","Знакомство со штабом"),
            3 => T("Replay the HQ tour","Пройти по штабу снова"),
            _ => T("Resume the HQ tour","Продолжить обход штаба")
        };
        var enter = AddButton(binding,label,() =>
        {
            dismiss();
            StartWalk(index == WalkPoints.Length ? 0 : index,tips);
        });
        enter.Name = "handbook-walk";
        enter.CustomMinimumSize = new Vector2(0,44);
        enter.AddThemeFontSizeOverride("font_size",19);
        enter.TooltipText = T("Use the objects in your own room. No time, rent or orders required.",
            "Найдите предметы в своём штабе. Время, оплата аренды и заказы не потребуются.");
    }

    private void StartWalk(int progress, bool tips)
    {
        var nav = _workspaceNavigation;
        var rail = Columns(_masthead.GetParent<Container>(),14);
        rail.Name = "hq-walk";
        var step = BoldLabel(rail,"",21,TerraceDesign.Focus);
        step.AutowrapMode = TextServer.AutowrapMode.Off;
        step.AddThemeFontOverride("font",_figureFont);
        step.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var line = OverviewLabel(rail,"",20,TerraceDesign.Text);
        line.Name = "hq-walk-prompt";
        line.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        string T(string en, string ru) => BiographyText(en,ru);
        void SaveProgress()
        {
            using var state = new ConfigFile();
            state.SetValue("walk","next",progress);
            state.SetValue("walk","tips",tips);
            if (state.Save(WalkPreferences) == Error.Ok) return;
            _statusLabel.Text = T("Could not save your HQ tour.","Не удалось сохранить обход штаба.");
        }
        void End()
        {
            if (_guideVisit != Visit) return;
            _guideVisit = null;
            rail.Hide();
            rail.QueueFree();
        }
        void PauseIfAway()
        {
            if (!nav.IsVisibleInTree()) End();
        }
        bool reviewing = false;
        Button Command(string name, string title, Action run)
        {
            var button = AddButton(rail,title,run);
            button.Name = "hq-walk-" + name;
            button.CustomMinimumSize = new Vector2(0,44);
            QuietSystemControl(button);
            return button;
        }
        Action locate = null;
        var next = Command("locate","",() => locate());
        var explain = Command("tips",T("Hints","Подсказки"),() => { });
        explain.ToggleMode = true;
        explain.ButtonPressed = tips;
        Command("restart",T("Restart","Сначала"),() =>
        {
            progress = 0;
            SaveProgress();
            locate();
        });
        Button leave = null, skip = null;
        leave = Command("pause",T("Pause","Пауза"),() =>
        {
            End();
            _toolSwitch.GrabFocus();
        });
        skip = Command("skip",T("Skip","Пропустить"),() =>
        {
            progress = 0;
            SaveProgress();
            End();
            _toolSwitch.GrabFocus();
        });
        void Display()
        {
            var complete = progress == WalkPoints.Length;
            step.Text = T("HQ","ШТАБ") + "   " + Math.Min(progress + (reviewing ? 0 : 1),WalkPoints.Length) + " / " + WalkPoints.Length;
            rail.SetMeta("completed",progress);
            if (complete)
            {
                line.Text = T("You found the agenda. Check the deadline before choosing an option.",
                    "Вы нашли повестку. Перед выбором варианта проверьте срок решения.");
                next.Text = T("Finish","Завершить");
            }
            else if (reviewing)
            {
                line.Text = progress == 1
                    ? T("The ledger lists actual payments. Compare the balance with upcoming commitments.",
                        "В книге кассы видны реальные платежи. Сравните остаток с предстоящими расходами.")
                    : T("The museum keeps the group’s history. The first visit adds to the match album.",
                        "В музее хранится история группы. После первого посещения стадиона пополнится альбом матчей.");
                next.Text = T("Back to HQ","Вернуться в штаб");
            }
            else if (WalkPoint(progress) is { } point)
            {
                var clue = tips ? "   /   " + point.AccessibilityDescription : "";
                line.Text = point.Disabled
                    ? T("The agenda is empty. Pause and resume when a decision is available.",
                        "Повестка пуста. Поставьте обход на паузу и вернитесь, когда появится вопрос для решения.")
                    : point.AccessibilityName + clue + (tips ? T("   ·   Click or press Space","   ·   Щелчок или пробел") : "");
                next.Text = T("Locate","Найти");
            }
            else
            {
                line.Text = T("Return to the room to resume.","Вернитесь в штаб, чтобы продолжить.");
                next.Text = T("Back to HQ","Вернуться в штаб");
            }
            explain.Visible = !complete && !reviewing;
            skip.Visible = leave.Visible = !complete;
            next.AccessibilityDescription = line.Text;
        }
        void Visit(RoomPoint point)
        {
            if (progress >= WalkPoints.Length || point.Name != WalkPoints[progress]) return;
            var reached = progress switch
            {
                0 => _workspaces[Workspace.Records].IsVisibleInTree() && _cashbookOpening.IsVisibleInTree(),
                1 => _workspaces[Workspace.Museum].IsVisibleInTree(),
                _ => _overview.IsVisibleInTree() && RoomAgendaTarget()?.HasFocus() == true
            };
            if (!reached) return;
            ++progress;
            reviewing = true;
            SaveProgress();
            Display();
            next.GrabFocus();
        }
        async void CentrePoint()
        {
            if (WalkPoint(progress) is not { Disabled:false } point || !point.IsVisibleInTree()) return;
            point.GrabFocus();
            // The chapter above the room changes height after it becomes visible.
            // Re-anchor only during layout and stop as soon as the player moves on.
            for (var pass = 0; pass < 4; pass++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (!IsInstanceValid(rail) || !rail.IsVisibleInTree() || !IsInstanceValid(point)
                    || !point.IsVisibleInTree() || !point.HasFocus()) return;
                _campaignScroll.ScrollVertical += Mathf.RoundToInt(
                    point.GetGlobalRect().GetCenter().Y - _campaignScroll.GetGlobalRect().GetCenter().Y);
            }
        }
        locate = () =>
        {
            if (progress == WalkPoints.Length)
            {
                End();
                _navigationButtons[Workspace.Overview].GrabFocus();
                return;
            }
            reviewing = false;
            ShowWorkspace(Workspace.Overview);
            Display();
            CentrePoint();
        };
        explain.Toggled += opened =>
        {
            tips = opened;
            SaveProgress();
            Display();
            CentrePoint();
        };
        _guideVisit = Visit;
        nav.VisibilityChanged += PauseIfAway;
        rail.TreeExiting += () =>
        {
            if (_guideVisit == Visit) _guideVisit = null;
            if (IsInstanceValid(nav)) nav.VisibilityChanged -= PauseIfAway;
        };
        SaveProgress();
        locate();
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // One mark per group member. The ticket office has its own figures below
    // this inset. No inferred spectators or imaginary seat assignments.
    private void BuildVisitingDetail(VBoxContainer sheet, Organization group, Fixture fixture,
        GroundReading reading, AwayForecast forecast)
    {
        var open = RosterSwitch(sheet, "visiting-detail-switch",
            BiographyText("Visiting end · group detail", "Гостевой сектор · крупный план"), false);
        open.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        var section = ColumnBody(sheet);
        section.Name = "visiting-detail";
        section.Hide();
        var summary = SpreadLabel(section, "", 20, TerraceDesign.Text);
        summary.Name = "visiting-group-size";
        var line = Columns(section, 18);
        var marks = new Control
        {
            Name = "visiting-marks", CustomMinimumSize = new Vector2(0, 130),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore
        };
        line.AddChild(marks);
        var people = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Name = "visiting-people" };
        line.AddChild(people);
        var legend = SpreadLabel(section, "", 17, TerracePlanView.Pencil);
        legend.Name = "visiting-scale";
        var actual = reading.Phase == GroundLocator.Phase.Actual;
        int n = 0;
        marks.Resized += marks.QueueRedraw;
        marks.Draw += () =>
        {
            if (n <= 0 || marks.Size.X < 1) return;
            int cols = Math.Min(n, Math.Max(1, (int)Math.Ceiling(Math.Sqrt(n * marks.Size.X / marks.Size.Y))));
            int rows = (n + cols - 1) / cols;
            float spacing = Math.Min(56f, Math.Min(marks.Size.X / cols, marks.Size.Y / rows));
            float size = spacing * .33f;
            for (var i = 0; i < n; i++)
            {
                var point = marks.Size / 2 + new Vector2(i % cols - (cols - 1) / 2f, i / cols - (rows - 1) / 2f) * spacing;
                if (actual) marks.DrawCircle(point, size, TerraceDesign.Focus, true, -1, true);
                else marks.DrawArc(point, size, 0, Mathf.Tau, 22, TerraceDesign.Focus, Math.Min(3, size / 2), true);
            }
        };
        void Paint()
        {
            if (!section.Visible) return;
            var plan = _simulator.MatchdayPlanFor(group.Id, fixture.Id);
            var outcome = plan?.Outcome;
            n = forecast?.Current.ProjectedAttendance ?? outcome?.Attendance ?? reading.People;
            var pool = _simulator.GuestTickets(fixture.Id, group.Id);
            var phase = actual ? BiographyText("Present", "На трибуне")
                : reading.Phase is GroundLocator.Phase.Unarranged or GroundLocator.Phase.Withdrawn
                    ? BiographyText("No group booking", "Нет брони группы") : BiographyText("Expected", "По прогнозу");
            summary.Text = OrganizationName(group.Id) + "   /   " + phase + "   " + n +
                (pool is null ? "" : BiographyText($"   ·   Visiting allocation {pool.Capacity}", $"   ·   Гостевая квота {pool.Capacity}"));
            marks.SetMeta("people", n);
            marks.SetMeta("actual", actual);
            if (pool != null) marks.SetMeta("quota", pool.Capacity);
            marks.AccessibilityName = summary.Text;
            marks.Visible = n > 0;
            marks.QueueRedraw();
            ClearChildren(people);
            if (n > 0)
            {
                IReadOnlyList<CharacterId> names = actual ? outcome?.Attendees ?? Array.Empty<CharacterId>()
                    : forecast?.Order ?? _simulator.ProjectedMatchdayMembers(group.Id, fixture.Id);
                foreach (var id in names.Take(Math.Min(n, 6)))
                    AddSupporterMark(people, id, n <= 2 ? 110 : 66);
                if (n > 6 && names.Count > 6)
                {
                    var more = BoldLabel(people, "+" + (Math.Min(names.Count, n) - 6), 22, TerraceDesign.Text);
                    more.Name = "visiting-more";
                    more.AutowrapMode = TextServer.AutowrapMode.Off;
                    more.VerticalAlignment = VerticalAlignment.Center;
                }
            }
            legend.Text = n == 0 ? BiographyText("No members of this group to show.", "Участников группы на схеме нет.")
                : actual ? BiographyText("Each dot is one recorded group member.", "Одна точка — один участник группы на матче.")
                : BiographyText("Each ring is one expected group member.", "Одно кольцо — один ожидаемый участник группы.");
            legend.Text += BiographyText(" Total attendance is separate.", " Общая посещаемость считается отдельно.");
        }
        open.Toggled += visible =>
        {
            section.Visible = visible;
            if (!visible)
            {
                // Return to the chosen fare after reading the enlarged stand.
                if (forecast?.FareBook is { } book)
                    Callable.From(() =>
                    {
                        if (!IsInstanceValid(book) || !book.IsVisibleInTree()) return;
                        var selected = book.FindChild("travel-preview-" + forecast.Current.Option.Id, true, false) as Button;
                        selected?.GrabFocus();
                        _campaignScroll.EnsureControlVisible(book);
                    }).CallDeferred();
                return;
            }
            Paint();
            RevealVisitingParty(section, open);
        };
        if (forecast != null) forecast.Changed += _ => Paint();
    }

    private async void RevealVisitingParty(Control section, Button toggle)
    {
        // After a wheel click the hidden flow has no height until the parent
        // has laid out both the faces and the wrapped scale a second time.
        for (int i = 0; i < 2; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(this) || !IsInsideTree() || !IsInstanceValid(section)
                || !section.IsVisibleInTree() || !_campaignScroll.IsAncestorOf(section)) return;
        }
        var view = _campaignScroll.GetGlobalRect();
        var box = section.GetGlobalRect().Merge(toggle.GetGlobalRect());
        var room = Math.Max(0, view.Size.Y - box.Size.Y);
        _campaignScroll.ScrollVertical += (int)Math.Floor(box.Position.Y - view.Position.Y - room * .35f);
    }
}

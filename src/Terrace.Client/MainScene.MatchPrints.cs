using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // One order reads like a quote. A comparison only makes sense when several
    // alternatives can actually be bought. Closed offers retain their reasons.
    private void ProgrammeOffers(VBoxContainer paper, Organization group, Fixture game, MatchdayPlanPreview[] terms)
    {
        var available = terms.Where(p => p.UnavailableReason == null).ToArray();
        paper.Name = "programme-offers";
        paper.SetMeta("available", available.Length);
        if (available.Length == 0)
        {
            PressBand(paper, BiographyText("No open booking", "Бронь недоступна"));
            if (terms.Length == 0) OverviewLabel(paper, Ui("matchday-not-served"), 20, Ink);
        }
        else if (available.Length == 1)
        {
            var quote = available[0];
            EditorialLabel(paper, OptionLabel(quote.Option.Id), 28, Ink).Name = "programme-order";
            Rule(paper, Ink, 2);
            var total = Columns(paper, 7);
            foreach (var (label, cost, key) in new[] {
                (BiographyText("Cash now", "В кассе"), group.Cash, "cash"),
                (BiographyText("Cost", "Расход"), -quote.Option.Cost, "cost"),
                (BiographyText("Cash left", "Останется"), quote.BalanceAfter, "balance") })
            {
                var cell = ColumnBody(total);
                cell.AddThemeConstantOverride("separation", 1);
                OverviewLabel(cell, label, 18, MutedInk);
                var value = BoldLabel(cell, Money(cost).Replace('-', '−'), 26, cost < 0 ? Burgundy : Ink);
                value.AddThemeFontOverride("font", _figureFont);
                value.Name = "programme-" + key;
            }
            Rule(paper, RuleInk, 1);
            OverviewLabel(paper, BiographyText("Expected from our group", "Ожидаем от группы")
                + $"   {quote.ProjectedAttendance} / {quote.EligibleRoster}", 19, Ink);
        }
        else
        {
            PressBand(paper, BiographyText("Compare travel", "Сравнить выезд"));
            var head = Columns(paper);
            void Terms(Container line, string order, string price, string count, string balance)
            {
                foreach (var (value, ratio) in new[] { (order, 1.4f), (price, 1f), (count, 1f), (balance, 1.2f) })
                {
                    var cell = OverviewLabel(line, value, 19, line == head ? Burgundy : Ink);
                    if (ratio < 1.4f)
                    {
                        cell.HorizontalAlignment = HorizontalAlignment.Right;
                        cell.AddThemeFontOverride("font", _figureFont);
                    }
                    cell.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    cell.SizeFlagsStretchRatio = ratio;
                }
            }
            Terms(head, BiographyText("Plan", "Вариант"), BiographyText("Cost", "Цена"),
                BiographyText("Party", "Явка"), BiographyText("Cash left", "Остаток"));
            foreach (var q in available)
            {
                Rule(paper, RuleInk, 1);
                Terms(Columns(paper), TravelOrStandName(q.Option.Id), Money(q.Option.Cost),
                    $"{q.ProjectedAttendance}/{q.EligibleRoster}", Money(q.BalanceAfter));
            }
        }
        foreach (var q in terms.Where(p => p.UnavailableReason != null))
            OverviewLabel(paper, TravelOrStandName(q.Option.Id) + " · " +
                MatchdayBookingReason(q.UnavailableReason, game, q), 18, Burgundy);
        if (available.Length == 0) return;
        var inspect = SeasonLink(paper, BiographyText("Review booking terms", "Проверить условия брони"), "programme-options",
            () => OpenMatchday(game.Id, legacy:true));
        PrimaryStyle(inspect);
    }

    // A keepsake of the ORDER, even if the group could only deploy part of it.
    // Always use the booked revision. A later edit must not rewrite this spread.
    private void PrintFiledDesign(Container page, Choreography show, string name)
    {
        if (show?.Design is not { } terms || show.Outcome is not { } outcome) return;
        var source = _simulator.GetStandDesign(terms.DesignId);
        var revision = source.Revisions.Single(r => r.Number == terms.Revision);
        var cells = StandDesignGeometry.Compose(revision.Rows, revision.Columns, revision.Layers);
        var record = Columns(page, 12);
        record.Name = name;
        record.SetMeta("design_id", source.Id.Value.ToString("N"));
        record.SetMeta("revision", terms.Revision);
        var preview = new Control { CustomMinimumSize = new Vector2(114, 60), MouseFilter = MouseFilterEnum.Ignore };
        record.AddChild(preview);
        preview.Resized += preview.QueueRedraw;
        preview.Draw += () =>
        {
            var box = preview.Size;
            float size = Math.Min((box.X-6) / revision.Columns, (box.Y-6) / revision.Rows);
            var cell = new Vector2(size, size);
            var start = (box - new Vector2(revision.Columns, revision.Rows) * size) / 2;
            preview.DrawRect(new Rect2(Vector2.Zero, box), Ink);
            for (int r = 0; r < revision.Rows; r++)
                for (int c = 0; c < revision.Columns; c++)
                {
                    if (cells[r,c] < 0) continue;
                    var anchor = start + new Vector2(c * size, r * size);
                    var ink = CultureCellColour(show.Pattern[r][c]);
                    preview.DrawRect(new Rect2(anchor, cell), ink);
                    var glyph = StandLetter.At(revision.Layers[cells[r,c]], r, c);
                    if (size >= 8 && glyph is { } mark)
                    {
                        var letter = mark.Resolve(_displayFont);
                        preview.DrawString(letter.Font, anchor + new Vector2(0, size * .82f), letter.Text,
                            HorizontalAlignment.Center, size, (int)(size * .84f), TerraceDesign.ReadableTextOn(ink));
                    }
                }
        };
        var text = ColumnBody(record);
        text.AddThemeConstantOverride("separation", 2);
        var note = BiographyText($"Design · {source.Name} / v{terms.Revision}",
            $"Эскиз · {source.Name} / в. {terms.Revision}");
        BoldLabel(text, note, 18, Ink);
        OverviewLabel(text, ResultLabel(outcome.Result) + $"   {outcome.Participants} / {show.MinimumParticipants}", 18, Burgundy);
    }
}

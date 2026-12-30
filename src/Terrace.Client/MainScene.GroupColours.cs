using Godot;
using System;
using System.Linq;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // One stripe repeat per supporters' group. The club supplies the colours.
    // Use a stable spelling-based pattern even if the campaign was saved on a different platform.
    private void GroupColours(Container parent, Organization group, string id, string caption)
    {
        var club = _world.Clubs[group.ClubId];
        var palette = TerraceDesign.ResolveClubTheme(club).Palette;
        var cloth = TerraceKitArt.Photo("material_cloth");
        var repeat = group.Name.Aggregate(17u, (n, c) => unchecked(n * 31 + c));
        var ribbon = new Control { Name = id, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 98), ClipContents = true,
            TooltipText = OrganizationName(group.Id) + "    /    " + caption, AccessibilityName = OrganizationName(group.Id) + " · " + caption };
        parent.AddChild(ribbon);
        var crest = ClubBadge(group.ClubId);
        // Only current private bindings carry the two patches. Old programmes,
        // personal journals and an outsider's dossier retain their own artwork.
        var marks=new System.Collections.Generic.List<(string[] Cells,GroupMark Mark)>();
        if (group.Id==_world.SelectedOrganizationId && id is "hq-knit" or "register-members-knit")
        {
            foreach(var clubSeries in new[]{false,true})
            {
                if(_world.CurrentMark(group.Id,clubSeries) is not {} mark) continue;
                var art=_world.StandDesigns.Single(d=>d.Id==mark.Design);
                var cut=art.Revisions.Single(r=>r.HistoryId==mark.Edition);
                marks.Add((GroupMark.Silhouette(cut),mark));
                ribbon.SetMeta(clubSeries?"club_print":"group_print",mark.Record.Value.ToString("N"));
                ribbon.TooltipText+="\n"+MarkCaption(mark);
            }
            ribbon.AccessibilityName=ribbon.TooltipText;
        }
        ribbon.Draw += () =>
        {
            var w = ribbon.Size.X;
            if (w < 100) return;
            ribbon.DrawRect(new Rect2(0, 0, w, 98), palette.Deep.Darkened(.24f));
            var width = 8 + (int)(repeat % 9);
            for (var i = 0; i < 6 && (marks.Count==0 || w<=310); i++)
            {
                float x = w - i * (width + 6);
                var skew = (repeat & 16) != 0 ? 31 : -31;
                var dye = ((repeat >> i) & 1) == 0 ? palette.Accent : Sheet;
                ribbon.DrawColoredPolygon(new[] { new Vector2(x, 0), new Vector2(x+width, 0),
                    new Vector2(x+width+skew,98), new Vector2(x+skew,98) }, dye);
            }
            if (crest != null) ribbon.DrawTextureRect(crest, new Rect2(13,13,72,72),false);
            if(w>310)
            {
                for(int patch=0;patch<marks.Count;patch++)
                {
                    var (cells,mark)=marks[patch];
                    var plate=new Rect2(w-69-64*patch,21,56,56);
                    var ink=CultureCellColour(StandDesignGeometry.Code(mark.Ink));
                    ribbon.DrawRect(plate.Grow(3),new Color("18100f"));
                    ribbon.DrawRect(plate,CultureCellColour(StandDesignGeometry.Code(mark.Field)));
                    var seam=plate.Grow(-3);
                    Vector2[] corners=[seam.Position,new(seam.End.X,seam.Position.Y),seam.End,new(seam.Position.X,seam.End.Y)];
                    for(int i=0;i<4;i++)
                        ribbon.DrawDashedLine(corners[i],corners[(i+1)%4],ink,1.3f,3);
                    float scale=40f/Math.Max(cells[0].Length,cells.Length);
                    var origin=plate.GetCenter()-new Vector2(cells[0].Length,cells.Length)*scale*.5f;
                    for(int y=0;y<cells.Length;y++)
                    for(int x=0;x<cells[y].Length;x++)
                        if(cells[y][x]=='#')
                            ribbon.DrawRect(new Rect2(origin+new Vector2(x,y)*scale,Vector2.One*(scale+.1f)),ink);
                }
            }
            foreach (var y in new[] {5,92})
                ribbon.DrawDashedLine(new Vector2(0,y), new Vector2(w,y), new Color("e6dac691"),1.5f,6);
            if (cloth != null) ribbon.DrawTextureRect(cloth, new Rect2(0,0,w,98),false,new Color(1,1,1,.17f));
        };
        ribbon.Resized += ribbon.QueueRedraw;
        foreach (var (text, size, offset, font) in new[] { (OrganizationName(group.Id).ToUpper(UiCulture), 34, 10, _displayFont), (caption, 18, 57, _labelFont) })
        {
            var line = new Label { Text = text, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = MouseFilterEnum.Ignore };
            ribbon.AddChild(line);
            line.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
            line.OffsetLeft = 98;
            line.OffsetRight = -145;
            line.OffsetTop = offset;
            line.AddThemeFontOverride("font", font);
            line.AddThemeFontSizeOverride("font_size", size);
            line.AddThemeColorOverride("font_color", Sheet);
            line.AddThemeColorOverride("font_shadow_color", Colors.Black);
        }
    }

    private void BindRoomObject(Control mount, string key, string hint, Action open)
    {
        var link = new Button { Name = key, TooltipText = hint, AccessibilityName = hint, Flat = true,
            MouseDefaultCursorShape = CursorShape.PointingHand };
        mount.AddChild(link);
        link.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (string state in new[] { "normal", "pressed", "hover", "focus" })
        {
            var line = new StyleBoxFlat { DrawCenter = false, BorderColor = TerraceDesign.Focus };
            line.SetBorderWidthAll(state == "normal" ? 0 : 3);
            link.AddThemeStyleboxOverride(state, line);
        }
        link.Pressed += open;
    }

    private void BuildRoomAccount(Container strip, Organization group)
    {
        if(_world.IsDissolved(group.Id))
        {
            var held=PhotoLink(strip,"hq-cash-proof",TerraceKitArt.Photo("hq_native"),
                BiographyText("Treasury held","В кассе"),Money(group.Cash),()=>OpenAccounts("audit"),116);
            held.TooltipText=held.AccessibilityName=BiographyText("Check the original account","Сверить сохранённый счёт");
            return;
        }
        var preview = _simulator.PreviewHeadquarters(group.Id);
        var hasLease = HasRentedRoom(group);
        var due = hasLease ? preview.WeeklyRent : preview.CostToRent;
        string label = hasLease ? BiographyText("After rent", "После аренды") : BiographyText("If rented", "Если арендовать");
        var cash = PhotoLink(strip, "hq-cash-proof", TerraceKitArt.Photo("hq_native"), label, Signed(group.Cash - due),
            () => OpenAccounts("audit"), 116);
        cash.TooltipText = cash.AccessibilityName = label + "    " + Money(group.Cash) + " − " + Money(due) + " = " + Signed(group.Cash - due);
        var sum = cash.GetChild<VBoxContainer>(0).GetChild<Label>(1);
        sum.AddThemeFontOverride("font", _figureFont);
        sum.AddThemeFontSizeOverride("font_size", 26);
        sum.AddThemeColorOverride("font_color", group.Cash < due ? new Color("ff9382") : new Color("f6d195"));
    }

    private void BuildRoomHistory(VBoxContainer room, Organization group)
    {
        var stamps = _world.PassportStamps.Where(s => s.OrganizationId == group.Id)
            .GroupBy(s => s.FixtureId).OrderByDescending(set => set.First().Date).Take(3).ToArray();
        if (stamps.Length == 0) return;
        var wall = new VBoxContainer { Name = "hq-last-games" };
        room.AddChild(wall);
        GroupColours(wall, group, "hq-knit", BiographyText("Last visits", "Последние посещения") + "   /   " + ClubTableName(group.ClubId));
        var photos = Columns(wall, 6);
        foreach (var visit in stamps)
        {
            var mark = visit.First();
            var game = _world.Fixtures.FirstOrDefault(f => f.Id == mark.FixtureId);
            if (game?.Result is not { } result) continue;
            // A passport stamp establishes the venue. It cannot prove a train journey.
            var site = _world.GroundIdOf(game);
            var view = StandSectionProof.ForFixture(site?.Value);
            var subject = view != null ? PrintSubject.Ground : PrintSubject.Turnstiles;
            var photo = ArchivePhotograph(new HistoricalPrint(subject, 0), view);
            var source = PrintSource(subject, view);
            var ground = Terrace.Application.PilotNames.Ground(site, mark.Ground).In(_russian);
            var score = $"{result.HomeGoals}–{result.AwayGoals}";
            var link = PhotoLink(photos, "hq-visit-" + game.Id.Value, photo, MatchDate(game.Date) + "   " + score,
                AtlasCityLabel(mark.City) + "   /   " + visit.Select(s => s.CharacterId).Distinct().Count(),
                () => OpenVisit(game.Id), 132);
            link.SetMeta("illustration", source);
            link.TooltipText = link.AccessibilityName = FixtureLabel(game) + "   " + score + "   /   " + ground + "   /   " +
                BiographyText("People with stamps", "Людей со штампом") + "   " + visit.Select(s => s.CharacterId).Distinct().Count()
                + "\n" + PrintCredit(source);
        }
    }
}

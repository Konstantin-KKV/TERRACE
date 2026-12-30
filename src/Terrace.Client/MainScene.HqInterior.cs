using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private ArrayMesh _interiorMesh;
    private (int Level, Color Colour, Color Trim, EventId? Group, EventId? Club) _interiorKey;

    // One retained drawing per active desk. The actions, quote, next fixture and
    // exhibits are deliberately rebuilt from the live world independently of it.
    private ArrayMesh InteriorFor(int level, Color colour, Color trim, GroupMark banner, GroupMark plaque)
    {
        ClubInterior.Print Approved(GroupMark mark)
        {
            if (mark == null) return null;
            var design = _world.StandDesigns.Single(d => d.Id == mark.Design);
            var cut = design.Revisions.Single(r => r.HistoryId == mark.Edition);
            return new ClubInterior.Print(GroupMark.Silhouette(cut),
                CultureCellColour(StandDesignGeometry.Code(mark.Field)),
                CultureCellColour(StandDesignGeometry.Code(mark.Ink)));
        }
        var key = (level, colour, trim, banner?.Record, plaque?.Record);
        if (_interiorMesh == null || _interiorKey != key)
        {
            _interiorMesh = new ClubInterior(level, colour, trim, Approved(banner), Approved(plaque)).Make();
            _interiorKey = key;
        }
        return _interiorMesh;
    }

    private sealed partial class HqPage
    {
        private void InteriorPage()
        {
            var programme = game._simulator.InspectRoomProgramme(group.Id);
            var (tier, key) = RoomDevelopment(rented, programme);
            var premises = game._simulator.PreviewHeadquarters(group.Id);
            var place = game.PremisesTitle(rented, programme);
            var tint = colours.Palette;
            Fill(0,0,Width,Height,new Color("191d1f"));
            var own = group.Id == World.SelectedOrganizationId;
            var banner = own ? World.CurrentMark(group.Id) : null;
            var plaque = own ? World.CurrentMark(group.Id,true) : null;
            var mesh = game.InteriorFor(tier,tint.Accent,colours.TextOnAccent,banner,plaque);
            if (banner != null) page.SetMeta("group_print",banner.Record.Value.ToString("N"));
            if (plaque != null) page.SetMeta("club_print",plaque.Record.Value.ToString("N"));
            layers.Add(() => page.DrawMesh(mesh, null));
            page.SetMeta("premises_tier",tier);
            page.SetMeta("premises_key",key);
            page.SetMeta("premises_group",group.Id.Value.ToString("N"));
            page.SetMeta("premises_mesh",mesh.GetSurfaceCount());
            var organisation = game.OrganizationName(group.Id);
            var city = game.AtlasCityLabel(group.Locality ?? club.City);
            Badge(club.Id,12,12,80);
            Text(game.ClubTableName(club.Id).ToUpper(game.UiCulture),104,40,399,27,Chalk);
            Text(organisation,104,75,371,28,Brass);
            Rule(14,101,224,tint.Accent,4);
            Text(city,16,134,228,23,Dust,Body);
            Text(T("Members","Состав"),16,173,136,24,Chalk);
            Text(Members.ToString(),150,173,91,24,Chalk,Mono,true);
            Meter(210,T("Confidence","Доверие"),group.LeadershipConfidence);
            Meter(271,T("Impact","Вклад группы"),game._simulator.CommunityStanding(group.Id));
            var explanation = T("Open the roster. Confidence in leadership. Impact is earned from completed community events, excluding tournaments.",
                "К составу группы. Доверие к руководству. Вклад учитывает завершённые мероприятия, кроме турниров.");
            Hit("group",organisation + " · " + explanation,6,6,243,300,() => game.ShowWorkspace(Workspace.Group));
            CoverRecord(true);

            void Marker(string id, string label, string hint, float x, float y, float width, Action action)
            {
                var left = x - width/2;
                Fill(left+3,y+3,width,39,new Color("00000080"));
                Fill(left,y,width,39,new Color("151715f5"));
                Frame(left,y,width,39,new Color("d7b681"),1.4f);
                Text(label.ToUpper(game.UiCulture),left+11,y+27,width-21,22,Chalk);
                layers.Add(() =>
                {
                    var p = new Vector2(x,y+53);
                    page.DrawLine(new Vector2(x,y+39),p,Chalk,2);
                    page.DrawCircle(p,10,Chalk);
                    page.DrawCircle(p,7,new Color("d28023"));
                    page.DrawCircle(p,2,Chalk);
                });
                Hit(id,label+" · "+hint,left,y,width,67,action);
            }

            Marker("board",T("Match board","Доска матчей"),Date(next)+" · "+FixtureName(next),
                596,117,166,() => Inspect(next));
            Marker("archive",T("Archive","Архив"),T("Read the club archive","К записям группы"),
                899,234 - tier*30,108,() => game.OpenAccounts("archive"));
            Marker("council",T("Council table","Стол совета"),Topic,705,316,155,game.OpenMeetingTable);
            var editions = T("Open the workshop","В мастерскую");
            if (banner != null) editions += "\n" + T("Wall cloth · ","На полотне · ") + game.MarkCaption(banner);
            if (plaque != null) editions += "\n" + T("Club print · ","В рамке · ") + game.MarkCaption(plaque);
            Marker("workshop",T("Workbench","Верстак"),editions,
                414,344,136,game.OpenWorkBench);
            Marker("cash",T("Till","Касса")+" · "+Cash,T("Group accounts","Касса группы"),
                949,365,238,() => game.OpenAccounts("audit"));

            void Card(string id,string label,string detail,float x,float y,float width,Action run)
            {
                Fill(x,y,width,49,new Color("242b2c"));
                Rule(x,y,width,new Color("545650"));
                Text(label+"  →",x+13,y+33,width-26,23,Chalk);
                Hit(id,label+" · "+detail,x,y,width,49,run);
            }
            Card("week",T("Week book","Недельник"),Topic,9,465,236,game.OpenHeadquartersWeek);
            Card("contacts",T("Relationships","Отношения"),T("Supporter groups","Движения"),9,518,236,
                () => game.ShowWorkspace(Workspace.Relationships));
            var book = game._simulator.OrganizationPassport(group.Id);
            var entry = book.Entries.LastOrDefault();
            Card("album",T("Match album","Альбом матчей"),T("Grounds","Арены")+" · "+book.Grounds.Count,
                9,571,236,() =>
                {
                    if (entry != null) game.OpenVisit(entry.FixtureId);
                    else
                    {
                        game.ShowWorkspace(Workspace.Museum);
                        game.ReadPaper(game._collectionBook,"visits");
                    }
                });
            Fill(1194,3,405,469,Soot);
            ClubDayBook();
            Card("away",T("Away","Выезд")+" · "+Date(away)+" · "+City(away),
                FixtureName(away),1196,480,400,() => Inspect(away));

            var charge = rented ? premises.WeeklyRent : premises.CostToRent;
            var terms = rented && premises.NextRentDueOn is { } due
                ? T("Rent due ", "Аренда до ") + game.OverviewDate(due)
                : !rented ? T("Deposit and first week", "Залог и первая неделя") : T("Weekly rent","Аренда за неделю");
            var left = group.Cash - charge;
            var remainder = left < 0 ? T("Short by ", "Не хватает ") + game.Money(-left)
                : T("After payment ","После оплаты ") + game.Money(left);
            // The thumbnail is the genuine room photograph from the journal.
            var texture = UseRoomLibrary ? PhaseSixArt.Environment(key) : null;
            var photo = new TextureRect
            {
                Name = "hq-front-plate", Texture = texture ?? Room, MouseFilter = Control.MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                AccessibilityName = place, SelfModulate = RoomDaylight(World.CurrentDate)
            };
            page.AddChild(photo);
            photo.SetAnchor(Side.Left, 1086/Width, false);
            photo.SetAnchor(Side.Right, 1207/Width, false);
            photo.SetAnchor(Side.Top, 550/Height, false);
            photo.SetAnchor(Side.Bottom, 676/Height, false);
            if (texture != null) RoomTextiles(photo,key).SetShaderParameter("dye",tint.Accent);
            Fill(1078,542,518,142,new Color("282927"));
            Frame(1078,542,518,142,new Color("75664f"));
            var level = T($"Level {tier} of 4", $"Уровень {tier} из 4");
            var shortName = programme.TemporaryMeeting != null && !rented
                ? T("Meeting today", "Встреча сегодня")
                : tier switch
                {
                    1 => T("Informal HQ", "Без аренды"),
                    2 => T("Rented room", "Аренда"),
                    3 => T("Fitted HQ", "Обустроенный штаб"),
                    _ => T("Cultural centre", "Культурный центр")
                };
            Text(level+"   /   "+shortName,1219,571,364,23,Brass);
            Text(terms+" · "+game.Money(charge),1219,603,364,19,Chalk,Body);
            Text(remainder,1219,632,364,19,left < 0 ? new Color("ffa28b") : Chalk,Body);
            Text(T("Premises and terms   →","Помещение и условия   →"),1219,666,364,23,Chalk);
            Hit("room",level+" · "+place+" · "+terms+" · "+game.Money(charge)+" · "+remainder,
                1078,542,518,142,() => read(null));
        }
    }
}

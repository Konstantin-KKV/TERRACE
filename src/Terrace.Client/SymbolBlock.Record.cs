using Godot;
using System;
using Terrace.Core;

internal static partial class SymbolBlock
{
    internal const string RegistryGroup="terrace-symbol-thumbnails";

    // Update mounted thumbnails immediately. Never replace a stencil, a stand proof or an archived print.
    internal static void Refresh(SceneTree tree)
    {
        if (tree==null) return;
        foreach (var node in tree.GetNodesInGroup(RegistryGroup))
        {
            if (node is TextureRect box && box.HasMeta("plate"))
                Set(box,SymbolRegistry.Resolve(box.GetMeta("plate").AsString()),box.GetMeta("ru").AsBool(),
                    DateOnly.FromDayNumber(box.GetMeta("asof").AsInt32()));
            else if (node is OptionButton menu)
                for (int i=0;i<menu.ItemCount;i++)
                    if (SymbolRegistry.Resolve(menu.GetItemMetadata(i).AsString()) is { } plate)
                        menu.SetItemIcon(i,PresentationSettingsDialog.NeutralSymbols ? null : Print(plate,4));
        }
    }

    internal static Button DetailsButton(Container parent,string name)
    {
        var info=new Button { Name=name, Text="i", CustomMinimumSize=new Vector2(32,32),
            SizeFlagsVertical=Control.SizeFlags.ShrinkCenter };
        TerraceDesign.Command(info,"secondary",7,3);
        info.AddThemeFontSizeOverride("font_size",17);
        parent.AddChild(info);
        return info;
    }

    internal static void Open(Button origin,SymbolRecord plate,bool russian,DateOnly date,WorldState world=null,OrganizationId? owner=null)
    {
        string T(string en,string ru)=>russian ? ru : en;
        string Yes(bool on)=>on ? T("yes","да") : T("no","нет");
        string Day(DateOnly day)=>day.ToString("dd.MM.yyyy",System.Globalization.CultureInfo.InvariantCulture);
        var status=SymbolRegistry.Standing(plate,date,world,owner);
        if (origin.GetNodeOrNull<Window>("symbol-record")!=null) return;
        var dialog=new Window { Name="symbol-record", Title=T("Symbol register","Реестр символов"), Visible=false,
            Transient=true, Exclusive=true, Borderless=true };
        origin.AddChild(dialog);
        var frame=new PanelContainer();
        dialog.AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        TerracePresentation.UseStyle(frame,"panel",TerraceDesign.WayfindingStyle(TerraceDesign.Panel,new Color("ac3840"),8,0,26,18));
        var face=GD.Load<Font>("res://fonts/IBMPlexSans.ttf");
        var page=new VBoxContainer { Theme=new Theme {DefaultFont=face,DefaultFontSize=19} };
        page.AddThemeConstantOverride("separation",10);
        frame.AddChild(page);
        var gold=new Color("efcd94");
        Label Text(Container parent,string name,string text,int size,bool accent=false)
        {
            var line=new Label { Name="symbol-record-"+name,Text=text,AutowrapMode=TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
            line.AddThemeFontSizeOverride("font_size",size);
            line.AddThemeColorOverride("font_color",accent ? gold : TerraceDesign.Text);
            if (size>=25) line.AddThemeFontOverride("font",TerraceKitArt.Typeface("oswald",face));
            parent.AddChild(line);
            return line;
        }
        var top=new HBoxContainer();
        page.AddChild(top);
        Text(top,"day",T("SYMBOL REGISTER   /   FICTIONAL WORLD","РЕЕСТР СИМВОЛОВ   /   ВЫМЫШЛЕННЫЙ МИР")+"   /   "+Day(date),22,true);
        var close=new Button {Name="symbol-record-close",Text=T("Back   Esc","Назад   Esc")};
        TerraceDesign.Command(close,"secondary",14,7);
        top.AddChild(close);
        void Close()
        {
            dialog.Hide();
            dialog.QueueFree();
            if (GodotObject.IsInstanceValid(origin) && origin.IsVisibleInTree()) origin.GrabFocus();
        }
        close.Pressed+=Close;
        dialog.CloseRequested+=Close;
        dialog.WindowInput+=e=>
        {
            if (e is not InputEventKey { Pressed:true,Echo:false,Keycode:Key.Escape }) return;
            dialog.SetInputAsHandled();
            Close();
        };
        var mast=new HBoxContainer();
        mast.AddThemeConstantOverride("separation",18);
        page.AddChild(mast);
        if (!PresentationSettingsDialog.NeutralSymbols && status.Archive)
            mast.AddChild(new TextureRect { Name="symbol-record-image",Texture=Print(plate,15),AccessibilityName=plate.Name(russian) });
        var kind=plate.Kind switch
        {
            SymbolKind.Country=>T("Country","Страна"),SymbolKind.Association=>T("Association","Ассоциация"),
            SymbolKind.Cultural=>T("Culture","Культура"),SymbolKind.Historical=>T("Historic","История"),
            SymbolKind.Regional=>T("Region","Регион"),SymbolKind.Club=>T("Club","Клуб"),
            SymbolKind.Organization=>T("Group","Группа"),_=>T("Personal","Личный знак")
        };
        Text(mast,"title",kind+"   /   "+plate.Name(russian),30);
        Text(page,"meaning",plate.Context(russian),21);
        var period=Day(plate.Since)+(plate.Until is { } end ? " – "+Day(end.AddDays(-1)) : T(" onward"," и далее"));
        var role=status.Country ? T("Country identifier","Обозначение страны") :
            status.Association ? T("Association seal","Печать ассоциации") :
            plate.Kind==SymbolKind.Country && status.ReplacedBy is { } next ? T("Replaced by ","Сменился на знак «")+
                next.Name(russian)+T(" on ","» с ")+Day(next.Since) :
            plate.Current(date) ? T("Cultural motif only","Только культурный мотив") :
                T("Historic edition","Историческая версия");
        Text(page,"role",period+"   /   "+role,20,true);
        if (status.Country && plate.Since>DateOnly.MinValue &&
            SymbolRegistry.Official(plate.Country,plate.Since.AddDays(-1)) is { } older)
            Text(page,"previous",T("Earlier edition · ","Прежняя версия · ")+Caption(older,russian),18);
        Text(page,"official",T("Country","Страна")+" · "+Yes(status.Country)+"     /     "+
            T("Association","Ассоциация")+" · "+Yes(status.Association)+"     /     "+
            T("Archive","Архив")+" · "+Yes(status.Archive),19);
        // Availability today and the first permitted future use are different facts.
        var creative=plate.Uses.HasFlag(SymbolUse.Workshop) && plate.CreativeFrom is { } from ? T("Artwork from ","Для эскизов с ")+Day(from) : T("Excluded from artwork","Для эскизов не предусмотрен");
        Text(page,"uses",creative+"   /   "+T("Personal covers","Личные обложки")+" · "+Yes(status.Private)+"   /   "+
            (status.Local is { } local ? T("This workshop","Эта мастерская")+" · "+Yes(local)
                : T("Workshop library","Каталог мастерской")+" · "+Yes(status.Creative)),19);

        if (owner is { } id && world!=null)
        {
            var records=SymbolRegistry.Sources(world,id,plate,date);
            if (records.Count==0)
                Text(page,"sources",T("No saved group editions with this motif.","В эскизах группы этот мотив ещё не использован."),19,true);
            else
            {
                var history=new OptionButton { Name="symbol-record-sources",FitToLongestItem=false,ClipText=true,
                    CustomMinimumSize=new Vector2(0,42), AccessibilityName=T("Group editions","Эскизы группы") };
                page.AddChild(history);
                foreach(var entry in records)
                    history.AddItem(entry.Design+"   /   r"+entry.Revision+"   /   "+Day(entry.Saved)+
                        (entry.Paid is { } paid ? T("   /   Paid ","   /   Оплата ")+Day(paid) : ""));
                var use=Text(page,"outcome","",18,true);
                void Show(SymbolSourceUse entry)
                {
                    var outcome=entry.Result switch
                    {
                        ChoreographyResult.Complete=>T("Full display","Полный показ"),
                        ChoreographyResult.Partial=>T("Partial display","Частичный показ"),
                        ChoreographyResult.NotDisplayed=>T("Not displayed","Показ не состоялся"),
                        _=>entry.Withdrawn!=null ? T("Cancelled","Отменён") : entry.Paid!=null ?
                            T("Awaiting the match","Ожидается матч") : T("Saved edition","Сохранённая версия")
                    };
                    use.Text=T("Design history","История эскиза")+"   /   "+outcome+"   ·   "+Day(entry.Played??entry.Withdrawn??entry.Paid??entry.Saved);
                    use.SetMeta("revision",entry.Source.Value.ToString());
                }
                history.ItemSelected+=index=>Show(records[(int)index]);
                Show(records[0]);
            }
        }
        page.AddChild(new Control {SizeFlagsVertical=Control.SizeFlags.ExpandFill});
        Text(page,"decision",T("The register gives no match approval. Check group, venue and competition rules for the chosen fixture.",
            "Реестр не даёт разрешения на показ. Для выбранного матча проверьте правила группы, стадиона и турнира."),18);
        var review=plate.Review==SymbolReview.OriginalInternal && (plate.Country==SymbolRegistry.Belarus || plate.Country==SymbolRegistry.Spain) ?
            T("Simplified reference · internal review only.","Условное изображение для внутренней проверки.") :
            plate.Review==SymbolReview.OriginalInternal ? T("Original pilot artwork · commercial rights unverified.",
            "Оригинал для пилота · коммерческие права не подтверждены.") : T("On hold","Ожидает проверки");
        Text(page,"review",review+"   /   "+plate.Attribution,17,true);
        dialog.PopupCentered(new Vector2I(1060,owner==null ? 448 : 530));
        close.GrabFocus();
    }
}

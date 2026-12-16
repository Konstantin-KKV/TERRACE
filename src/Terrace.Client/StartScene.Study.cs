using System;
using System.Collections.Generic;
using Godot;

public partial class StartScene
{
    private Button _studyOpen;
    private Control _studyMenu;

    private void StudyEntrance(HBoxContainer top)
    {
        _studyOpen = new Button { Name = "study-open" };
        TerraceDesign.Command(_studyOpen,"secondary",16,7);
        top.AddChild(_studyOpen);
        _studyOpen.Pressed += OpenStudyMenu;
    }

    private void OpenStudyMenu()
    {
        if (_launching || IsInstanceValid(_studyMenu)) return;
        string L(string en,string ru) => _russian ? ru : en;
        var shade = new ColorRect { Name = "study-list", Color = new Color("080b0ef2"), MouseFilter = MouseFilterEnum.Stop };
        _studyMenu = shade;
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var centre = new CenterContainer();
        shade.AddChild(centre);
        centre.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var sheet = new PanelContainer { CustomMinimumSize = new Vector2(882,0) };
        TerracePresentation.UseStyle(sheet,"panel",TerraceDesign.FlatStyle(Asphalt,GroundRule,24,18));
        centre.AddChild(sheet);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation",10);
        sheet.AddChild(body);
        var focus = new List<Button>();
        Label Line(Container host,string text,int size,bool title = false)
        {
            var label = new Label { Text = text, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center };
            label.AddThemeFontOverride("font",title ? TerraceKitArt.Typeface("oswald",_sans) : _sans);
            label.AddThemeFontSizeOverride("font_size",size);
            label.AddThemeColorOverride("font_color", title ? new Color("f1cf98") : TerracePresentation.Text);
            host.AddChild(label);
            return label;
        }
        Button Command(Container host,string id,string text,Action action)
        {
            var b = new Button { Name = id, Text = text, CustomMinimumSize = new Vector2(164,39) };
            TerraceDesign.Command(b,"secondary",17,7);
            host.AddChild(b);
            b.Pressed += action;
            focus.Add(b);
            return b;
        }
        void Close()
        {
            shade.QueueFree();
            _studyMenu = null;
            _studyOpen.GrabFocus();
        }
        var header = new HBoxContainer();
        body.AddChild(header);
        Line(header,L("PRACTICE   /   FIRST SEASON","ПРАКТИКА   /   ПЕРВЫЙ СЕЗОН"),30,true);
        Command(header,"study-back",L("Back","Назад"),Close);
        Line(body,L("Separate saves. Use Save & exit practice to keep your place. Your campaigns stay untouched.",
            "Учебные копии хранятся отдельно. Чтобы вернуться к занятию, нажмите «Сохранить и выйти»."),17)
            .AutowrapMode = TextServer.AutowrapMode.WordSmart;
        string[] titles = [L("A supporter's week","Неделя болельщика"), L("Join a group","Вступление в группу"),
            L("Council decisions","Решения совета"),L("Group finances","Касса группы"),
            L("From order to kick-off","От заказа до матча"), L("Check a relationship","Проверка связей")];
        int i = 0;
        foreach (var key in StudyBookmark.Modules)
        {
            var state = StudyBookmark.Read(key);
            body.AddChild(RuleLine(GroundRule,1));
            var row = new HBoxContainer();
            body.AddChild(row);
            var title = titles[i++];
            Line(row,$"{i:00}   /   {title}",21);
            if (state != null)
            {
                Line(row,state.Complete ? L("Complete","Пройдено") : L("Step ","Шаг ") + (state.Step+1),17,true);
                Command(row,"study-resume-"+key,L("Resume","Продолжить"),() => Launch(99,true,CampaignFormat.Classic,key));
            }
            Command(row,"study-start-"+key,state == null ? L("Begin","Начать") : L("Start over","Сначала"),
                () => Launch(99,false,CampaignFormat.Classic,key));
        }
        Line(body,L("A replay replaces that lesson only when you save it. The game never requires training.",
            "Повтор заменит прежнее занятие только при сохранении. Проходить практику необязательно."),17)
            .AutowrapMode = TextServer.AutowrapMode.WordSmart;
        for (i=0;i<focus.Count;++i)
        {
            var button = focus[i];
            button.FocusPrevious = button.FocusNeighborTop = button.GetPathTo(focus[(i+focus.Count-1)%focus.Count]);
            button.FocusNext = button.FocusNeighborBottom = button.GetPathTo(focus[(i+1)%focus.Count]);
            button.FocusNeighborLeft = button.FocusPrevious;
            button.FocusNeighborRight = button.FocusNext;
            button.GuiInput += input =>
            {
                if (input.IsActionPressed("ui_cancel"))
                {
                    GetViewport().SetInputAsHandled();
                    Close();
                }
            };
        }
        focus[1].GrabFocus();
    }
}

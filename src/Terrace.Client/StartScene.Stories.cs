using System;
using Godot;
using Terrace.Core;

internal static class StoryCopy
{
    internal static string Title(OpeningKind kind,bool ru)=>kind switch
    {
        OpeningKind.Pause=>ru?"После перерыва":"After the interruption",
        OpeningKind.Lock=>ru?"За шлюзам · пауза":"За шлюзам · dormant",
        OpeningKind.Drummers=>ru?"Любительский клуб":"An amateur club",
        OpeningKind.NorthBank=>ru?"Последний сезон North Bank":"North Bank farewell",
        OpeningKind.Berlin=>ru?"Письма в Берлин":"Letters to Berlin",
        OpeningKind.FirstSeason=>ru?"Первый сезон вместе":"A first season together",
        _=>ru?"Пустеющий сектор Tidegate":"A thinning Tidegate end"
    };

    internal static string Lead(OpeningKind kind,bool ru)=>kind switch
    {
        OpeningKind.Pause=>ru?"Поезд на 24 июля оплачен. Один человек взял паузу. До 17 июля откройте досье Railway Terrace Group и решите, как продолжить."
            :"The July 24 train is paid for. One member has stepped back. Read the Railway Terrace Group dossier by July 17 to decide how to proceed.",
        OpeningKind.Lock=>ru?"Участники встречаются у канала. На трибуну вместе пока не ходят. Соберите истории и обсудите возвращение."
            :"The canal library still opens. The group has no mandate to attend together. Record memories and discuss a return.",
        OpeningKind.Drummers=>ru?"Три человека и 64 в кассе у барабанщиков любительского Kettle Hill. На общий выезд пока не хватает."
            :"Three drummers and 64 in the till at amateur Kettle Hill. A group trip is still out of reach.",
        OpeningKind.NorthBank=>ru?"Заявка на сохранение ворот подана после первого показа. Впереди последний домашний матч на старой трибуне."
            :"After the first display the group applied to save the gate. There is one last home match at the old end.",
        OpeningKind.Berlin=>ru?"Два вечера историй и письма из Новополоцка. Трое открыли отделение в Берлине. В кассе 35 на первую встречу."
            :"Two story evenings and letters from Novopolotsk. Three readers opened the Berlin branch with 35 for a first gathering.",
        OpeningKind.FirstSeason=>ru?"Группа только собралась. Чтобы закрепиться на трибуне, нужны два матча и хотя бы один участник на обоих."
            :"The group has just formed. Establish a presence over two matches with at least one returning supporter.",
        _=>ru?"Двенадцать из 32 перестали участвовать. Взносов стало меньше. Кому достанутся места в дороге?"
            :"Twelve of 32 members have stepped back. Less money comes in. Who will get a seat on the road?"
    };
}

public partial class StartScene
{
    private OptionButton _storyChoice;
    private void BuildStories(Container box)
    {
        _storyChoice=new OptionButton { Name="start-story",FitToLongestItem=false,Visible=false };
        StyleField(_storyChoice);
        foreach(var story in Enum.GetValues<OpeningKind>()) _storyChoice.AddItem("",(int)story);
        _storyChoice.Select(0);
        _storyChoice.ItemSelected+=_=>ShowFormatDescription();
        box.AddChild(_storyChoice);
    }
    private void DescribeStory()
    {
        _storyChoice.Visible=(CampaignFormat)_format.GetSelectedId()==CampaignFormat.Stories;
        if(!_storyChoice.Visible) return;
        _storyChoice.AccessibilityName=_russian?"Стартовая ситуация":"Starting situation";
        foreach(var option in Enum.GetValues<OpeningKind>())
            _storyChoice.SetItemText((int)option,StoryCopy.Title(option,_russian));
        var current=(OpeningKind)_storyChoice.GetSelectedId();
        _formatTitle.Text=StoryCopy.Title(current,_russian);
        _formatDetail.Text=StoryCopy.Lead(current,_russian);
        _formatPlate.Texture=TerraceKitArt.Photo(current switch
        {
            OpeningKind.NorthBank=>"stadium_mountain_ground",
            OpeningKind.Berlin=>"world_station_hall",
            OpeningKind.Tidegate=>"world_station_platform",
            _=>"world_ground_gate"
        }) ?? _formatPlate.Texture;
    }
}

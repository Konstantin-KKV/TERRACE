using Godot;
using Terrace.Core;
using System.Linq;

public partial class MainScene
{
    private FoldableContainer _newsFold;
    private VBoxContainer _newsColumns;
    private EventId? _newsPinned;

    private void ShowInNewsDesk(EventId id)
    {
        if (_simulator.PublishedNewsItem(GetSelectedOrganization().Id, id) is null) return;
        if (_readingKey == "archive") CloseReading();
        _newsPinned = id;
        _newsFold.Folded = false;
        RefreshNewsDesk();
        if (_newsColumns.GetNodeOrNull<Button>($"news-record-{id.Value:N}") is { } headline)
        {
            headline.GrabFocus();
            _campaignScroll.EnsureControlVisible(headline);
        }
    }


    private void BuildNewsDesk(VBoxContainer records)
    {
        _newsFold = new FoldableContainer
        {
            Name = "news-desk", Folded = true,
            Title = _russian ? "Газета трибуны" : "The terrace paper"
        };
        records.AddChild(_newsFold);
        _newsColumns = new VBoxContainer { Name = "news-edition" };
        _newsFold.AddChild(_newsColumns);
        _newsFold.FoldingChanged += folded => { if (!folded) RefreshNewsDesk(); };
    }

    private void RefreshNewsDesk()
    {
        if (_newsFold is null || _newsFold.Folded) return;
        ClearChildren(_newsColumns);
        var mast = new HBoxContainer { Name = "news-masthead" };
        _newsColumns.AddChild(mast);
        PressName(mast, _russian ? "С ТРИБУН" : "FROM THE STANDS", _russian ? 74 : 52);
        var dispatch = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        mast.AddChild(dispatch);
        var runningTitle = BoldLabel(dispatch, BiographyText("TERRACE   /   CHRONICLE", "TERRACE   /   ХРОНИКА"), 18, Ink);
        runningTitle.AutowrapMode = TextServer.AutowrapMode.Off;
        runningTitle.AddThemeFontOverride("font", _figureFont);
        Rule(dispatch, Ink, 2);
        var dateLine = OverviewLabel(dispatch, MatchDate(_world.CurrentDate), 18, Burgundy);
        dateLine.HorizontalAlignment = HorizontalAlignment.Right;
        dateLine.Name = "news-date";
        dateLine.AutowrapMode = TextServer.AutowrapMode.Off;
        dateLine.AddThemeFontOverride("font", _figureFont);
        dateLine.VerticalAlignment = VerticalAlignment.Center;
        Rule(_newsColumns, Ink, 6);
        Rule(_newsColumns, Ink, 1);
        PressPrint(_newsColumns, "news-terrace-print", 225);
        var observer = GetSelectedOrganization().Id;
        var news = _simulator.PublicNews(observer).ToList();
        if (_newsPinned is { } id && news.All(article => article.Id != id)
            && _simulator.PublishedNewsItem(observer, id) is { } pinned)
            news.Insert(0, pinned);
        if (news.Count == 0)
            OverviewLabel(_newsColumns, _russian ? "Публичных сообщений пока нет." : "No public dispatches yet.", 19, MutedInk);
        bool lead = true;
        foreach (var article in news)
        {
            var date = MatchDate(article.Date);
            var rubrik = BoldLabel(_newsColumns, date + "   /   " + ArchiveKind(article.Type).ToUpper(UiCulture), 17, Burgundy);
            rubrik.AddThemeFontOverride("font", _figureFont);
            var headline = RoomLink(_newsColumns, ArchiveText(article), () => OpenArchiveRecord(article.Id));
            headline.AddThemeFontOverride("font", _editorialFont);
            headline.AddThemeFontSizeOverride("font_size", lead ? 32 : 22);
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            {
                var rest = state == "normal";
                var style = PaperStyle(rest ? Colors.Transparent : new Color("e1d3b8"), Burgundy, 8, 6);
                style.SetBorderWidthAll(0);
                if (!rest) style.BorderWidthLeft = 4;
                TerracePresentation.UseStyle(headline, state, style);
                headline.AddThemeColorOverride(rest ? "font_color" : "font_" + state + "_color", rest ? Ink : Burgundy);
            }
            headline.AddThemeColorOverride("font_focus_color", Burgundy);
            lead = false;
            headline.Name = $"news-record-{article.Id.Value:N}";
            headline.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            headline.Alignment = HorizontalAlignment.Left;
            headline.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            Rule(_newsColumns, TerracePresentation.Rule, 1);
        }
    }

}

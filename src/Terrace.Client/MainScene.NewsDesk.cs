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
        EditorialLabel(_newsColumns, _russian ? "С трибун" : "From the stands", 36, Ink);
        OverviewLabel(_newsColumns, MatchDate(_world.CurrentDate), 17, MutedInk);
        Rule(_newsColumns, Ink, 2);
        var observer = GetSelectedOrganization().Id;
        var news = _simulator.PublicNews(observer).ToList();
        if (_newsPinned is { } id && news.All(article => article.Id != id)
            && _simulator.PublishedNewsItem(observer, id) is { } pinned)
            news.Insert(0, pinned);
        if (news.Count == 0)
            OverviewLabel(_newsColumns, _russian ? "Публичных сообщений пока нет." : "No public dispatches yet.", 19, MutedInk);
        foreach (var article in news)
        {
            var date = FormatDate(article.Date);
            OverviewLabel(_newsColumns, date + "   " + ArchiveKind(article.Type), 17, MutedInk);
            var headline = RoomLink(_newsColumns, ArchiveText(article), () => OpenArchiveRecord(article.Id));
            headline.Name = $"news-record-{article.Id.Value:N}";
            headline.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            headline.Alignment = HorizontalAlignment.Left;
            headline.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            Rule(_newsColumns, TerracePresentation.Rule, 1);
        }
    }

}

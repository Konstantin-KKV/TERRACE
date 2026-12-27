using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void PrintGroundRetrospective(VBoxContainer newspaper,OrganizationId observer)
    {
        if(_simulator.DisplayRetrospective(observer) is not { } item) return;
        var match=_world.Fixtures.Single(f=>f.Id==item.Fixture);
        var label=BiographyText("In the same month","В этот месяц")+"   /   "+LongDate(item.Day)+"   /   "+GroundName(match);
        var note=RoomLink(newspaper,label+"   ·   "+FixtureLabel(match)+"   ·   "+
            BiographyText("Took part ","Участников ")+item.Participants,()=>OpenArchiveRecord(item.Report));
        note.Name="news-old-ground";
        note.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        note.Alignment=HorizontalAlignment.Left;
        note.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        note.SetMeta("source",item.Report.Value.ToString("N"));
    }

    private void PastGroundNotice(VBoxContainer board,OrganizationId observer)
    {
        if(_world.OldEnd is not {Settlement:{ } settlement} site || site.First.Group!=observer) return;
        var source=site.Refit?.Reopened??settlement.Record;
        var caption=site.Refit?.Reopened!=null ? BiographyText("Gate prints","Оттиски у ворот")
            : BiographyText("Heritage decision","Решение попечителей");
        var link=RoomLink(board,"North Bank Ground   /   "+caption+"   ·   "+MatchDate(site.Refit?.Reopened!=null ?
            site.Refit.Due():settlement.On),()=>OpenArchiveRecord(source));
        link.Name="atlas-former-ground";
        link.SetMeta("source",source.Value.ToString("N"));
        link.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        link.Alignment=HorizontalAlignment.Left;
        link.AutowrapMode=TextServer.AutowrapMode.WordSmart;
    }

    private void RoomArchiveLink(VBoxContainer room,OrganizationId owner)
    {
        var kept=_world.History.LastOrDefault(h=>h.Type is SeasonAlbum.Bound or SeasonAlbum.CelebrationBound or
            GateRefit.Open or GroundTransfer.ClosedKind && h.RestrictedTo is {Count:1} && h.RestrictedTo.Contains(owner));
        if(kept==null) return;
        var title=kept.Type is SeasonAlbum.Bound or SeasonAlbum.CelebrationBound
            ? ArchiveKind(kept.Type)+"   /   "+SeasonAlbum.FiledYear(kept)
            : "North Bank Ground   /   "+ArchiveKind(kept.Type);
        var link=RoomLink(room,title+"   ·   "+MatchDate(kept.Date),()=>OpenArchiveRecord(kept.Id));
        link.Name="hq-keeper";
        link.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        link.Alignment=HorizontalAlignment.Left;
        link.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        link.SetMeta("source",kept.Id.Value.ToString("N"));
    }
}

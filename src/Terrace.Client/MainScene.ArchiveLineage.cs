using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _lineageSheet;

    private void ShowArchiveLineage(VisibleHistoryEntry item)
    {
        ClearChildren(_lineageSheet);
        _lineageSheet.Visible=false;
        if(item?.Type is not (HarbourLease.Closed or PortRegistration.Registered or "BranchFounded" or "OrganizationSplit"
            or OrganizationLifecycle.DissolvedHistoryType or OrganizationLifecycle.RevivedHistoryType))
            return;
        var observer=GetSelectedOrganization().Id;
        foreach(var link in _simulator.ArchiveLineage(observer,item.Id))
        {
            var title=link.Role switch
            {
                LineageRole.Predecessor=>BiographyText("Original group","Прежняя группа"),
                LineageRole.Claimant=>BiographyText("New registration","Новая группа"),
                LineageRole.Continuity=>BiographyText("Group history","История группы"),
                LineageRole.Parent=>BiographyText("Founding group","Группа-учредитель"),
                _=>BiographyText("Independent group","Независимая группа")
            };
            _lineageSheet.Visible=true;
            if(link.FormerName!=null)
                OverviewLabel(_lineageSheet,BiographyText("Formerly ","До отделения — ")+link.FormerName,16,MutedInk);
            var button=RoomLink(_lineageSheet,title+"   /   "+OrganizationName(link.Group),()=>FollowLineage(link));
            button.Name="lineage-"+link.Role.ToString().ToLowerInvariant()+"-"+link.Group.Value.ToString("N");
            button.SetMeta("group",link.Group.Value.ToString("N"));
        }
    }

    private void FollowLineage(LineageLink link)
    {
        PrepareChronicle();
        if(_chronicle.GroupById(link.Group) is not { } target || !_chronicle.Matches(link.Anchor,target)) return;
        _archiveReturnPlace=CaptureArchivePlace();
        _archiveSource=null;
        _paymentBookmark=null;
        _archivePreferredYear=0;
        _archiveYear.Select(0);
        _archiveSearch.Text=string.Empty;
        _chronicleDrawer.Folded=false;
        RestoreChronicle(new(target,null,true));
        _archiveEntryId=link.Anchor;
        ApplyArchiveFilter();
        _historyList.GrabFocus();
        _campaignScroll.EnsureControlVisible(_historyList);
    }

    private void RegisterOrigins(VBoxContainer terms,Organization group)
    {
        var port=_world.PortRegistrations.FirstOrDefault(c=>c.Group==group.Id);
        var branch=_world.RegionalBranches.FirstOrDefault(b=>b.BranchOrganizationId==group.Id);
        if(port!=null)
            RoomLink(terms,BiographyText("Registration and origins","Регистрация и истоки"),
                ()=>OpenArchiveRecord(port.Record)).Name="register-origins";
        else if(branch?.Split is { } split)
            RoomLink(terms,BiographyText("Before independence","До отделения"),
                ()=>OpenArchiveRecord(split.HistoryId)).Name="register-origins";
    }
}

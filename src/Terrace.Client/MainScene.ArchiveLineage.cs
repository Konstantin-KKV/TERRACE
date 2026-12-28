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
        if(item?.Type is BranchRedress.Half or BranchRedress.Full)
        {
            PeaceSources(item);
            return;
        }
        if (item?.Type is "PolicyQuestionRaised" or "PolicySettled" &&
            _simulator.ReadMandate(GetSelectedOrganization().Id,item.Id) is { } trace)
        {
            ShowMandateTrail(item.Id,trace);
            return;
        }
        if(item==null) return;
        if(!PortReview.IsRecord(item.Type) && item.Type is not (HarbourLease.Closed or PortRegistration.Registered or "BranchFounded" or "OrganizationSplit"
            or OrganizationLifecycle.DissolvedHistoryType or OrganizationLifecycle.RevivedHistoryType
            or AssociationUnion.Accepted or AssociationUnion.Refused))
            return;
        var observer=GetSelectedOrganization().Id;
        if (_simulator.SeparationBook(observer,item.Id) is { } separation)
            SplitReceipts(separation,item.Id);
        foreach(var link in _simulator.ArchiveLineage(observer,item.Id))
        {
            var title=link.Role switch
            {
                LineageRole.Predecessor=>BiographyText("Original group","Прежняя группа"),
                LineageRole.Claimant=>BiographyText("New registration","Новая группа"),
                LineageRole.Receiver=>BiographyText("Receiving association","Принявшая группа"),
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

    private void ShowMandateTrail(EventId source, StandMandateHistory trace)
    {
        _lineageSheet.Visible=true;
        string T(string en,string ru)=>BiographyText(en,ru);
        void Source(EventId id,string title,string key)
        {
            RoomLink(_lineageSheet,title,()=>OpenArchiveRecord(id)).Name="mandate-"+key;
        }
        Rule(_lineageSheet,Burgundy,1);
        var route=trace.ByAgreement ? T("Leadership agreement","Соглашение о руководстве") :
            T("Members’ ballot","Голосование участников");
        BoldLabel(_lineageSheet,route+"   /   "+T($"Support {trace.Support} of {trace.Cast}",
            $"Поддержка {trace.Support} из {trace.Cast}"),18,Burgundy).Name="mandate-support";
        var rule=PolicyPositionTitle(TerraceMandate.Id,trace.Rule,string.Empty);
        OverviewLabel(_lineageSheet,T("Adopted ","Принято ")+MatchDate(trace.Effective)+" · "+rule,17,Ink)
            .Name="mandate-outcome";
        if(source==trace.Motion)
            Source(trace.Decision,T("Read the decision","Открыть решение"),"decision");
        else Source(trace.Motion,T("Proposal of ","Вопрос от ")+MatchDate(trace.Filed),"proposal");
        if(trace.Previous is { } prior)
            Source(prior,T("Earlier rule","Прежнее правило"),"previous");
        if(trace.Latest is { } print)
        {
            var title=print.Kind switch
            {
                DisplayStatement.Appeal=>T("Signed appeal","С обращением"),
                DisplayStatement.Compromise=>T("Art after a rejected appeal","Рисунок после отказа от обращения"),
                _=>T("Art reissued without the appeal","Повторный показ без обращения")
            };
            Source(print.Record,T($"Shown under this rule · {trace.Shown} · last ",
                $"Показов по этому правилу · {trace.Shown} · последний ")+MatchDate(print.Day)+" · "+title,"display");
        }
        if(trace.LastPartnerRecord is { } partner)
            Source(partner,T($"Joint agreements · {trace.Partnerships} · latest terms",
                $"Совместные показы · договорённостей {trace.Partnerships} · последние условия"),"partner");
    }

    private void FollowLineage(LineageLink link)
    {
        PrepareChronicle();
        if(_chronicle.GroupById(link.Group) is not { } target || !_chronicle.Matches(link.Anchor,target)) return;
        _archiveReturnPlace=CaptureArchivePlace();
        _archiveSource=null;
        _paymentBookmark=null;
        _pinnedOnly=false;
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

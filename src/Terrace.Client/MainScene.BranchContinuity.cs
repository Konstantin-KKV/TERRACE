using Godot;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _branchOrigins = null!;

    private string SettlementLabel(AllocationSettlement terms) => !_russian ? BranchPolicy.SettlementLabel(terms) : terms switch
    {
        AllocationSettlement.ReturnUnspent => "Вернуть остаток штабу",
        AllocationSettlement.RepayLater => $"Вернуть долг за {BranchPolicy.RepaymentDays} дн.",
        _ => "Оставить как безвозмездный взнос"
    };

    private string BranchTermsText(IndependenceForecast vote,AllocationSettlement terms)
    {
        var clauses=new List<string>();
        var amount=Money(vote.Outstanding);
        if(vote.Divergence!=null)
            clauses.Add(BiographyText("The two groups voted for different rules on signing appeals.",
                "Штаб и отделение выбрали разные правила подписи обращений."));
        clauses.Add(BiographyText(
            $"Forecast   /   Local support {vote.Local}, need {vote.Required}   ·   Undeclared weight {vote.Undeclared}   ·   HQ approval {vote.Parent}, need {vote.Consent}",
            $"Прогноз   /   За выход {vote.Local}, нужно {vote.Required}   ·   Вес скрытых голосов {vote.Undeclared}   ·   За условия в штабе {vote.Parent}, нужно {vote.Consent}"));
        if (vote.Outstanding>0)
            clauses.Add(terms switch
            {
                AllocationSettlement.ReturnUnspent => BiographyText($"HQ receives {amount} today.",$"Штаб получит {amount} сегодня."),
                AllocationSettlement.RepayLater => BiographyText($"We keep {amount} until {_world.CurrentDate.AddDays(BranchPolicy.RepaymentDays):yyyy-MM-dd}. Late payment creates a grievance.",
                    $"У нас остаётся {amount} до {_world.CurrentDate.AddDays(BranchPolicy.RepaymentDays):dd.MM.yyyy}. Просрочка вызовет претензию."),
                _=>BiographyText($"We keep {amount} without repayment.",$"Оставляем {amount} без обязательства вернуть деньги.")
            });
        clauses.Add(BiographyText(
            $"A failed vote costs {BranchPolicy.FailedIndependenceConfidenceCost} leadership confidence. If HQ objects after a local majority, we still leave with a grievance. People and objects stay with their groups.",
            $"При отказе участников доверие к руководству снизится на {BranchPolicy.FailedIndependenceConfidenceCost}. При местном большинстве выйдем и без согласия штаба, но останется претензия. Состав и вещи сохранятся за своими группами."));
        return string.Join("\n",clauses);
    }

    private IEnumerable<string> BranchLedger(RegionalBranch link)
    {
        var group=OrganizationName(link.BranchOrganizationId);
        if(link.Split is { } split)
        {
            yield return $"{split.FormerName}   →   {group}   /   {split.On:dd.MM.yyyy}   ·   "+
                (split.Kind==SplitKind.Negotiated?"По соглашению":"При возражении штаба");
            yield return $"За выход {split.LocalSupport} при пороге {split.LocalRequired}   ·   За условия в штабе {split.ParentConsent} при пороге {split.ParentRequired}";
            if(split.SettledAmount>0) yield return SettlementLabel(split.Settlement)+"   /   "+Money(split.SettledAmount);
        }
        else
        {
            yield return $"{group}   /   С {link.FoundedOn:dd.MM.yyyy}   ·   "+
                (link.Autonomy==BranchAutonomy.Supervised
                    ? $"Под контролем · {BranchPolicy.SupervisedRemittancePercent}% взносов в штаб, траты строго по назначению"
                    : $"Самоуправление · {BranchPolicy.SelfGoverningRemittancePercent}% взносов в штаб, смена цели под свою ответственность");
            foreach(var fund in _world.RestrictedFunds.Where(f=>f.HolderId==link.BranchOrganizationId && f.GrantorId==link.ParentId && f.IsOpen))
                yield return LedgerPurpose(fund.PurposeId)+"   /   Остаток "+Money(fund.Balance);
        }
        foreach(var request in link.Requests)
            yield return $"{request.On:dd.MM.yyyy}   /   {LedgerPurpose(request.FromPurposeId)} → {LedgerPurpose(request.ToPurposeId)}   ·   "+
                (request.Granted?"Штаб согласился":"Штаб отказал");
        foreach(var attempt in link.FailedIndependence)
            yield return $"{attempt.On:dd.MM.yyyy}   /   За выход {attempt.LocalSupport}, требовалось {attempt.LocalRequired}. Отделение осталось в объединении.";
    }

    private void BranchOrigins(OrganizationId viewer)
    {
        ClearChildren(_branchOrigins);
        foreach (var link in _world.RegionalBranches.Where(b=>b.Split!=null && (b.ParentId==viewer || b.BranchOrganizationId==viewer)))
        {
            var id=link.Split!.HistoryId;
            var open=RoomLink(_branchOrigins,BiographyText("Settlement and retained objects","Расчёт и опись при отделении")+
                "   /   "+OrganizationName(link.BranchOrganizationId),()=>OpenArchiveRecord(id));
            open.Name="split-book-"+link.BranchOrganizationId.Value.ToString("N");
            BranchPeace(link,viewer);
        }
    }

    private void SplitReceipts(BranchContinuity book,EventId source)
    {
        var link=book.Link;
        var split=link.Split!;
        _lineageSheet.Visible=true;
        var summary=BiographyText($"Local backing {split.LocalSupport}, needed {split.LocalRequired}   ·   HQ consent {split.ParentConsent}, needed {split.ParentRequired}",
            $"За выход {split.LocalSupport}, нужно {split.LocalRequired}   ·   За условия в штабе {split.ParentConsent}, нужно {split.ParentRequired}");
        if (split.SettledAmount>0) summary+="\n"+SettlementLabel(split.Settlement)+"   /   "+Money(split.SettledAmount);
        if (book.Divergence!=null)
            summary+="\n"+BiographyText("Different signing rules at separation","На момент отделения правила подписи обращений различались");
        var label=new Label{Name="split-terms",Text=summary,AutowrapMode=TextServer.AutowrapMode.WordSmart};
        _lineageSheet.AddChild(label);
        var other=source==split.HistoryId?link.FoundingHistoryId:split.HistoryId;
        RoomLink(_lineageSheet,source==split.HistoryId?BiographyText("Founding minutes","Протокол основания"):
            BiographyText("Separation minutes","Протокол отделения"),()=>OpenArchiveRecord(other)).Name="split-origin";
        if (book.Refusal is { } refused)
            RoomLink(_lineageSheet,BiographyText("Earlier spending refusal","Прежний отказ сменить назначение средств"),
                ()=>OpenArchiveRecord(refused)).Name="split-refusal";
        foreach (var item in book.Retained)
            RoomLink(_lineageSheet,BiographyText("Retained here","Осталось у нас")+"   /   "+item.Name,
                ()=>OpenArchiveRecord(item.Source)).Name="split-object-"+item.Id.ToString("N");
    }
}

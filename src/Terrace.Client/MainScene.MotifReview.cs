using Godot;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _motifBallot;

    private string MandateTerms(PolicyPosition? rule = null) => rule switch
    {
        PolicyPosition.For => BiographyText("Neutral stand. Local art stays. No political appeals in the group’s name.",
            "Нейтралитет. Местные рисунки остаются. Политические обращения от имени группы исключены."),
        PolicyPosition.Against => BiographyText("Each civic appeal needs a separate vote on the signed print.",
            "За каждое обращение на эскизе с подписью группы голосуем отдельно."),
        _ => BiographyText("May we sign an appeal for a seat on the city grounds board? Both options allow local art. Each member keeps their own views.",
            "Можно ли от имени группы потребовать место для болельщиков в городском совете стадионов? Это решение не затронет местные рисунки и личные взгляды участников.")
    };

    private string CivicAppeal() => BiographyText("A seat for supporters on the city grounds board",
        "Место болельщикам в городском совете стадионов");

    private string MotifReason(string reason)=>reason switch
    {
        WharfHearing.Row=>BiographyText(reason,"Оставьте нижний ряд свободным для фотогалереи Wharf Park."),
        WharfHearing.Edge=>BiographyText(reason,"Оставьте два правых столбца свободными для пандуса Wharf Park."),
        YardAllocation.Crew=>BiographyText(reason,"Для этого рисунка нужно больше людей, чем мест во временном секторе."),
        YardAllocation.Material=>BiographyText(reason,"На Mill Yard разрешены бумага, картон и лёгкая ткань. Замените фольгу и тяжёлую ткань."),
        YardAllocation.Section=>BiographyText(reason,"На Mill Yard группе выделили только один сектор."),
        StandCompact.Blocked or HomeMandate.Block=>MatchdayBookingReason(reason),
        CampaignSimulator.LocalMandate=>BiographyText(reason,"Группа больше не подписывает обращения. Сохраните новую версию без обращения."),
        CampaignSimulator.LocalVenue=>BiographyText(reason,"Эскиз с голосованием можно показать только на своём стадионе во внутреннем турнире."),
        CampaignSimulator.HeritageReview=>BiographyText(reason,"Для показа исторического знака нужен голос трибуны, даже без подписи."),
        CampaignSimulator.HeritageRefusal=>BiographyText(reason,"Трибуна против. Сохраните новую версию или выберите простой узор."),
        CampaignSimulator.LocalReview=>BiographyText(reason,"Вынесите общий знак на голосование или уберите подпись."),
        CampaignSimulator.LocalDeadline=>BiographyText(reason,"Для пояснения в программке нужен ещё один день подготовки."),
        CampaignSimulator.LocalRefusal=>BiographyText(reason,"Трибуна против. Сохраните новую версию или уберите подпись."),
        _=>reason
    };

    private string HearingLine(MotifReview review)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var what=review.Motion switch
        {
            MotifMotion.Civic=>CivicAppeal(),
            MotifMotion.Charter=>T("Standing rule","Правило группы"),
            MotifMotion.Programme=>T("Match programme","Программка матча"),
            MotifMotion.AsDrawn=>T("As drawn","Без пояснений"),
            _=>T("Submitted","На рассмотрении")
        };
        var detail=review.Verdict switch
        {
            MotifVerdict.Amend=>T("Add the story behind the motif","Нужна история знака"),
            MotifVerdict.Accepted=>T("Approved","Одобрено"),
            MotifVerdict.Rejected=>T("Declined","Отклонено"),
            _=>T($"Needs {review.Required} votes",$"Нужно голосов · {review.Required}")
        };
        return T("Revision ","Версия ")+review.Revision+"   /   "+what+" · "+detail+
            (review.Motion==MotifMotion.Submit ? "" : T($" · {review.Support} for, {review.Required} needed",
                $" · за {review.Support}, нужно {review.Required}")) +
            (review.Reprint is { } credit ? T(" · Backed the repeat after two shows · ", " · За повтор после двух показов · ") +
                string.Join(", ", credit.Returning.Select(id => CharacterName(id))) : "");
    }

    private string LocalCaption(StandDesignRevision cut)=>string.Join("  /  ",MotifReview.Visible(cut)
        .Where(p=>p.Kind is not (SymbolKind.Club or SymbolKind.Organization))
        .Select(p=>p.Name(_russian)+" · "+p.Context(_russian)));

    private string SignedCaption(StandDesignRevision cut, MotifReview approval) =>
        approval.Motion == MotifMotion.Civic ? CivicAppeal() + "  /  " + LocalCaption(cut) : LocalCaption(cut);

    private void EditorialSummary(VBoxContainer sheet,OrganizationId group,bool hearing)
    {
        var views=_simulator.EditorialStatements(group);
        if(views.Count==0) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        int N(PublicPerspective p)=>views.Count(v=>v.Voice==p);
        string Counts(bool state)
        {
            var values=views.Select(v=>state ? v.State : v.Heritage).ToArray();
            return T($"for {values.Count(i=>i>0)}  ·  indifferent {values.Count(i=>i==0)}  ·  against {values.Count(i=>i<0)}",
                $"за {values.Count(i=>i>0)}  ·  всё равно {values.Count(i=>i==0)}  ·  против {values.Count(i=>i<0)}");
        }
        var voices=T("Public views","Открытые позиции")+"   /   "+
            T("support the government ","поддерживают власть ")+N(PublicPerspective.Government)+
            T("   ·   opposition ","   ·   оппозиция ")+N(PublicPerspective.Opposition)+
            T("   ·   neutral ","   ·   нейтральные ")+N(PublicPerspective.Neutral)+
            T("   ·   independent ","   ·   независимые ")+N(PublicPerspective.Independent);
        OverviewLabel(sheet,voices,17,Ink).Name=hearing ? "print-statements" : "council-statements";
        if(!hearing) OverviewLabel(sheet,T("State flag in the yearbook","Государственный флаг в ежегоднике")+
            "   /   "+Counts(true),17,Ink).Name="state-opinions";
        OverviewLabel(sheet,T("Historical flag in artwork","Исторический флаг на эскизе")+
            "   /   "+Counts(false),17,Ink).Name=hearing ? "print-opinions" : "history-opinions";
    }

    private void RefreshHearing(Organization group,Fixture fixture,ChoreographyPreview preview)
    {
        var host=_motifBallot;
        ClearChildren(host);
        host.Hide();
        if (preview.Layout.Design is not { } target) return;
        var cut=_simulator.GetStandDesign(target.DesignId).Revisions.Single(r=>r.Number==target.Revision);
        var marks=MotifReview.Visible(cut);
        if (!MotifReview.NeedsVote(marks)) return;
        host.Show();
        string T(string en,string ru)=>BiographyText(en,ru);
        Rule(host,Burgundy,2);
        var last=_world.LastReview(group.Id,fixture.Id,cut.HistoryId);
        var historical=marks.Any(p=>p.Id==SymbolRegistry.HeritageFlag);
        var heading=historical ? T("STAND VOTE   /   Historical flag","ГОЛОСОВАНИЕ   /   Исторический флаг")
            : T("PUBLIC USE   /   Signed local motif","ПОКАЗ   /   Местный знак с подписью");
        BoldLabel(host,last==null ? heading : HearingLine(last),18,Burgundy).Name="motif-hearing";
        if (!MotifReview.Host(_world,group.Id,fixture,marks))
        {
            OverviewLabel(host,MotifReason(CampaignSimulator.LocalVenue),17,Ink);
            return;
        }
        if(historical && last is null or { Verdict:MotifVerdict.Submitted })
        {
            EditorialSummary(host,group.Id,true);
            if(CampaignSimulator.RepeatedPrint(cut))
                OverviewLabel(host,T("A single print may be easier to agree on.",
                    "Группе может быть легче договориться об одном изображении флага."),17,Ink);
            else if(_simulator.EditorialStatements(group.Id).Any(v=>v.Heritage==-1))
                OverviewLabel(host,T("A shared story evening can help editors agree on a single print with a note.",
                    "После совместного вечера историй редакции будет легче согласовать один флаг с пояснением."),17,Ink);
        }
        bool local=HarbourDesk(host,group,fixture,cut,last);
        var rule=_world.RequiresProgramme(group.Id);
        if (TerraceMandate.Signed(marks) && _world.Decision(group.Id) is { } mandate)
        {
            OverviewLabel(host, MandateTerms(mandate.SettledPosition), 17, Ink).Name = "motif-mandate";
            if (mandate.SettledPosition==PolicyPosition.Against && last?.Verdict is MotifVerdict.Submitted or MotifVerdict.Amend)
            {
                OverviewLabel(host, CivicAppeal(), 17, Burgundy).Name = "appeal-copy";
                if (_simulator.StandRecordOf(group.Id).Divided)
                    OverviewLabel(host,T("A signed appeal can strain working ties. Carrying a compromise together can build trust.",
                        "Спорное обращение может осложнить отношения. Совместный показ компромиссного рисунка укрепляет доверие."),
                        17,Ink).Name="appeal-ties";
                if (_simulator.PreviousAppealCrew(group.Id, fixture.Id) is { } crew)
                    OverviewLabel(host, MatchDate(crew.ResolvedOn) + T(
                        " · The previous league display carried an appeal. Some holders may want a break unless a trusted colleague from that match is here.",
                        " · На прошлом показе в лиге уже было обращение. Часть участников согласится повторить его только вместе со знакомым, которому доверяет."),
                        17,Ink).Name="appeal-repeat";
            }
        }
        if (last!=null && last.Voices.Length>0)
        {
            foreach (var groupVote in last.Voices.GroupBy(v=>v.Position))
            {
                if (last.Motion == MotifMotion.Civic)
                {
                    var position = groupVote.Key switch
                    {
                        MotifPosition.Back => T("Sign the appeal", "Подписать обращение"),
                        MotifPosition.Remove => T("Against signing", "Против подписи"),
                        _ => T("Sign with a programme note", "Подписать с пояснением в программке")
                    };
                    OverviewLabel(host,position + "   /   " + groupVote.Sum(v => v.Weight),17,Ink).Name="appeal-tally-"+groupVote.Key;
                    continue;
                }
                var reason=groupVote.Key switch
                {
                    MotifPosition.Back=>T("For the print","За эскиз"),
                    MotifPosition.Remove=>T("Remove the mark","Снять знак"),
                    _=>T("Explain its origin","Пояснить происхождение")
                };
                if(historical)
                {
                    OverviewLabel(host,reason+"   /   "+groupVote.Sum(v=>v.Weight),17,Ink).Name="print-tally-"+groupVote.Key;
                    continue;
                }
                OverviewLabel(host,reason+"   /   "+string.Join(", ",groupVote.Select(v=>CharacterName(v.Voter)+
                    (v.Weight==1 ? "" : $" ×{v.Weight}"))),17,Ink);
            }
        }
        if (last?.Verdict!=MotifVerdict.Rejected)
        {
            OverviewLabel(host,LocalCaption(cut),17,Ink);
            if (!local && (rule || last?.Verdict!=MotifVerdict.Accepted || last.Caption))
                OverviewLabel(host,rule
                    ? T("All future prints subject to a vote require a note. Allow one extra day.",
                        "Для всех следующих эскизов с голосованием нужно пояснение. Заложите ещё день.")
                    : T("A programme note takes one extra day. A standing rule also covers future proposals.",
                        "На пояснение в программке уйдёт ещё день. Правило группы охватит и следующие заявки."),17,Ink);
        }
        bool amend = last is { Motion:MotifMotion.Civic, Verdict:MotifVerdict.Rejected };
        if (amend)
            OverviewLabel(host,local ? T("Appeal declined. Vote on the registered artwork alone.",
                "Обращение отклонено. Можно проголосовать за зарегистрированный рисунок отдельно.")
                : T("Appeal declined. You can put the local design to a new vote without signing the appeal. Allow one extra day.",
                "Обращение отклонено. Можно проголосовать за местный рисунок без обращения. На пояснение в программке нужен ещё день."),17,Burgundy).Name="appeal-rejected";
        else if (preview.UnavailableReason is CampaignSimulator.LocalDeadline or CampaignSimulator.LocalRefusal or CampaignSimulator.LocalMandate or CampaignSimulator.HeritageRefusal)
            OverviewLabel(host,MotifReason(preview.UnavailableReason),17,Burgundy);
        void ShowCarriers(ReprintExperience work, bool filed)
        {
            var names = string.Join(", ", work.Returning.Select(id => CharacterName(id)));
            if (!filed)
                OverviewLabel(host, T("Two shows together. Ready to repeat this drawing without a new note · ",
                    "После двух показов за повтор без нового пояснения · ") + names, 17, Ink).Name = "motif-returning";
            var day = _world.Choreographies.First(c => c.Outcome?.HistoryId == work.Explained).Outcome!.ResolvedOn;
            RoomLink(host, MatchDate(day) + T(" · Last show with programme", " · Последний показ с программкой"),
                () => OpenArchiveRecord(work.Explained)).Name = "motif-carried-together";
        }
        if (last?.Reprint is { } credit) ShowCarriers(credit, true);
        if (last?.Verdict==MotifVerdict.Accepted) return;
        if (historical && last?.Verdict!=MotifVerdict.Rejected)
            OverviewLabel(host,T("The vote is free. A private sketch needs no approval.",
                "Голосование бесплатно. Для личного эскиза разрешение не нужно."),17,Ink);
        else if (!historical && !amend) OverviewLabel(host,T("For a neutral version remove the endorsement or choose a plain pattern. No payment at the vote.",
            "Для нейтрального варианта снимите подпись или выберите простой узор. Голосование бесплатно."),17,Ink);
        var choices=new HFlowContainer();
        host.AddChild(choices);
        void Motion(MotifMotion motion,string en,string ru)
        {
            if (_simulator.ProposeMotif(target.DesignId,target.Revision,fixture.Id,motion) is not { } proposal) return;
            if (proposal.Reprint is { } work)
            {
                ShowCarriers(work, false);
                host.MoveChild(choices, -1);
            }
            RoomLink(choices,T(en,ru),()=>
            {
                RunCultureAction(()=>
                {
                    _simulator.HoldMotifVote(proposal);
                    return HearingLine(proposal);
                });
                if (_homeOrderFixtureId==fixture.Id)
                {
                    ShowChoreography(fixture);
                    var next=_motifBallot.FindChildren("*","Button",true,false).OfType<Button>().FirstOrDefault();
                    if (next!=null) next.GrabFocus();
                    else if (!_choreoCommit.Disabled) _choreoCommit.GrabFocus();
                    else _homeOrderSheet.GrabFocus();
                }
            }).Name="motif-"+motion;
        }
        Motion(MotifMotion.Submit,"Submit to the stand","На обсуждение");
        Motion(MotifMotion.AsDrawn,"Vote as drawn","Голосовать как есть");
        if (amend) Motion(MotifMotion.Programme,"Vote on local history only","Голосовать за рисунок без обращения");
        else Motion(MotifMotion.Programme,"Note for one match","Пояснить на один матч");
        Motion(MotifMotion.Charter,"Propose a standing rule","Предложить правило группы");
        Motion(MotifMotion.Civic,"Vote on the appeal","Голосовать за обращение");
    }
}

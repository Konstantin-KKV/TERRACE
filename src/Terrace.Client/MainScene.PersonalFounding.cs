using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string PetitionText(CareerCommitment item)
    {
        if(item.Petition.Branch is { } branch)
            return BiographyText($"Founded {OrganizationName(branch)} · first local leader",
                $"Основано отделение «{OrganizationName(branch)}» · вы стали первым руководителем");
        var vote=_world.BranchFoundingAttempts.Single(a=>a.HistoryId.Value==item.Subject);
        return vote.Founders<vote.FoundersRequired
            ? BiographyText($"Meeting ended · {vote.Founders} of {vote.FoundersRequired} founders",
                $"Для открытия не хватило участников · {vote.Founders} из {vote.FoundersRequired}")
            : BiographyText($"Headquarters withheld consent · {vote.Consent} of {vote.Required} votes",
                $"Штаб не одобрил отделение · голосов {vote.Consent} из {vote.Required}");
    }

    private void BuildLocalMeeting(VBoxContainer desk,PersonalCareer c,Organization group)
    {
        if(c.Commitments.LastOrDefault(a=>a.Petition!=null && (a.Petition.Branch??a.OrganizationId)==group.Id) is { } last &&
            last.On==_world.CurrentDate)
            BoldLabel(desk,PetitionText(last),19,Burgundy).Name="local-founding-result";
        if(_simulator.LocalBranchMeeting(group.Id) is not { } meeting) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var place=AtlasCityLabel(BranchPolicy.FindSite(meeting.Site).Locality);
        var cost=Money(BranchPetition.Cost);
        var hours=BranchPetition.Hours;
        var title=T($"Local branch · {place}",$"Местное отделение · {place}");
        var fold=new FoldableContainer {Name="local-founding",Title=title,Folded=true};
        desk.AddChild(fold);
        var box=new VBoxContainer();
        fold.AddChild(box);
        OverviewLabel(box,T($"About {meeting.Expected} of {meeting.Residents} locals may join. You need {meeting.Required} founders and approval from headquarters. If agreed, you leave the parent roster to lead the branch.",
            $"Могут прийти {meeting.Expected} из {meeting.Residents} местных. Нужно собрать {meeting.Required} человек и получить согласие штаба. При одобрении вы выйдете из основной группы и возглавите отделение."),18,Ink);
        OverviewLabel(box,T($"The meeting takes {hours} h and costs you {cost} even if the vote fails. Personal savings · {Money(meeting.Savings)}",
            $"Встреча займёт {hours} ч и обойдётся вам в {cost} даже при отказе. Личные деньги · {Money(meeting.Savings)}"),18,Burgundy);
        var terms=new OptionButton{Name="local-founding-terms",FitToLongestItem=false,ClipText=true};
        terms.AddItem(T("Supervised · half of dues go to HQ","Под надзором · штабу 50% взносов"));
        terms.AddItem(T("Self-governing · one fifth goes to HQ","Самоуправление · штабу 20% взносов"));
        box.AddChild(terms);
        var note=OverviewLabel(box,"",17,Ink);
        void Explain()=>note.Text=terms.Selected==0
            ? T("Grants must be spent as awarded.","Целевые деньги можно тратить только по назначению.")
            : T("You may redirect grants and answer for them at review.","Можно перенаправить средства и объяснить решение при проверке.");
        terms.ItemSelected+=_=>Explain();
        Explain();
        var reason=meeting.Block switch
        {
            PetitionBlock.Service=>T("Work a group shift first. It counts from the next day for 90 days.",
                "Сначала отработайте смену в группе. Она учитывается со следующего дня в течение 90 дней."),
            PetitionBlock.Meetings=>T("Too few local residents.","В городе пока недостаточно участников."),
            PetitionBlock.Time=>T("Keep three hours free on a day without travel.","Нужны три свободных часа в день без поездки."),
            PetitionBlock.Date=>T("Only one meeting a day.","Сегодня встреча уже прошла."),
            PetitionBlock.Funds=>T("You cannot cover the meeting from personal savings.","Личных денег на встречу не хватает."),
            _=>null
        };
        var apply=AddButton(box,T($"Call meeting · {hours} h · {cost}",$"Провести встречу · {hours} ч · {cost}"),()=>
        {
            var choice=(BranchAutonomy)terms.Selected;
            RunCareerAction(()=>
            {
                var outcome=_simulator.PetitionForBranch(meeting,choice);
                if(outcome.Petition.Branch is { } branch) _careerGroup=branch;
                return PetitionText(outcome);
            },"career-group");
        });
        apply.Name="local-founding-apply";
        SetAvailability(apply,reason);
        if(reason!=null) OverviewLabel(box,reason,18,Burgundy);
    }
}

using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private const string EveningInvitationRu="Приглашение на совместный вечер историй";

    private string ExhibitionMailText(ExhibitionMail mail)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var host=OrganizationName(mail.Host);
        var guest=OrganizationName(mail.Guest);
        var sender=CharacterName(mail.Sender);
        return mail.Kind switch
        {
            CampaignSimulator.MuseumExhibitionContactHistoryType=>
                T($"Exhibition letter from {host} to {sender} · {guest}",
                  $"Письмо с выставки · {host} → {sender} · {guest}"),
            CampaignSimulator.MuseumCollaborationInvitedHistoryType=>
                T($"{sender} · {guest} invited {host} to read stories together.",
                  $"{sender} · {guest} предлагает группе «{host}» совместное чтение."),
            CampaignSimulator.MuseumCollaborationAgreedHistoryType=>
                T($"{host} agreed to read stories sent by {sender} · {guest}.",
                  $"Группа «{host}» включила в программу истории от {sender} · {guest}."),
            CampaignSimulator.MuseumCollaborationHeldHistoryType=>
                T($"Joint reading · {host} read stories from {sender} · {guest}.",
                  $"Совместное чтение · в группе «{host}» прочитали истории от {sender} · {guest}."),
            _=>T($"{host} could not staff the reading with {guest}.",
                $"Группе «{host}» не хватило участников для чтения с «{guest}».")
        };
    }

    private void ShowEveningProposal(TriggeredEvent request)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        ClearChoiceButtons();
        var id=request.Id;
        var cash=_simulator.PreviewMuseumEvening(id,MuseumCollaborationPolicy.FundFromCash);
        var fund=_simulator.PreviewMuseumEvening(id,MuseumCollaborationPolicy.FundFromCommunityFund);
        var other=request.CounterpartOrganizationId is { } partner ? OrganizationName(partner) : "";
        var brief=other+" · "+MatchDate(request.TriggeredOn);
        if (cash is { } proposal)
        {
            var date=MatchDate(proposal.LetterOn);
            var expected=proposal.Expected;
            var required=proposal.Required;
            var who=CharacterName(proposal.Sender);
            brief+=T($"\n{who} replied to our exhibition letter of {date}. Read their stories alongside ours.",
                $"\n{who} отвечает на наше письмо о выставке от {date}. Прочтём их истории вместе с нашими.");
            brief+="\n"+MatchDate(proposal.Date)+" · "+FiledPlace(proposal.Venue)+
                T($" · Expected {expected}, need {required}.",$" · Ожидается {expected}, нужно {required}.");
            brief+=T($"\nPay {Money(proposal.Cost)} now. No refund if the evening falls through.",
                $"\nОплата сейчас · {Money(proposal.Cost)}. Если вечер сорвётся, деньги не вернутся.");
            if (expected<required) brief+=T(" Short of volunteers."," Не хватает участников.");
        }
        else brief+="\n"+T("No date is available. Review the community calendar or decline the invitation.",
            "Свободной даты нет. Проверьте календарь встреч или отклоните приглашение.");
        if (_simulator.PreviousExhibitionAnswer(request.OrganizationId,id) is { } earlier)
        {
            var title=earlier.Type switch
            {
                CampaignSimulator.MuseumCollaborationHeldHistoryType=>T("Last reading","Прошлое чтение"),
                CampaignSimulator.MuseumCollaborationMissedHistoryType=>T("Last reading fell through","Прошлое чтение сорвалось"),
                _=>T("We declined","Наш прошлый отказ")
            };
            var source=RoomLink(_choiceButtons,title+" · "+MatchDate(earlier.Date),()=>OpenArchiveRecord(earlier.Id));
            source.Name="evening-previous";
            source.SetMeta("source",earlier.Id.Value.ToString("N"));
        }
        _pendingEventDetails.Text=brief;

        void Option(string key,string label,MuseumEveningQuote terms)
        {
            var reason=_simulator.ChoiceUnavailableReason(id,key);
            var pay=key!=MuseumCollaborationPolicy.Decline;
            if (pay && terms is { } offer)
            {
                label+=offer.Balance<offer.Cost
                    ? T(" · short "," · не хватает ")+Money(offer.Cost-offer.Balance)
                    : T(" · leaves "," · останется ")+Money(offer.Balance-offer.Cost);
            }
            else if (pay && key==MuseumCollaborationPolicy.FundFromCommunityFund && cash!=null)
                label=T("No community fund","Нет целевого фонда");
            var action=AddButton(_choiceButtons,label,()=>SubmitEventChoice(id,key,terms));
            action.Name="evening-"+key;
            action.Disabled=reason!=null || pay && terms==null;
            if (action.Disabled) action.TooltipText=_russian ? label : reason ?? label;
        }
        Option(MuseumCollaborationPolicy.Decline,T("Decline with thanks","Поблагодарить и отказаться"),null);
        Option(MuseumCollaborationPolicy.FundFromCash,T("Pay from cash","Оплатить из кассы"),cash);
        Option(MuseumCollaborationPolicy.FundFromCommunityFund,T("Pay from the fund","Оплатить из фонда"),fund);
    }

    private string EveningAnswer(MuseumEveningQuote terms)
    {
        if (terms==null) return BiographyText("Invitation declined","Приглашение отклонено");
        return MatchDate(terms.Date)+BiographyText(" · story evening · "," · вечер историй · ")+
            (terms.Fund.HasValue ? BiographyText("from the fund ","из фонда ") : BiographyText("from cash ","из кассы "))+
            Money(terms.Cost);
    }
}

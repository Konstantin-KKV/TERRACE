using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private decimal FoodHeld(OrganizationId owner) =>
        _world.RestrictedFunds.FirstOrDefault(f=>f.HolderId==owner && f.PurposeId==DepotPantry.Appeal &&
            f.IsOpen && f.Source==FundSource.Fundraising)?.Balance ?? 0m;

    public FoodCall? PreviewFoodCall(OrganizationId owner, CommunityEventScale scale, DateOnly drive, bool allowSmaller)
    {
        var group = GetOrganization(owner);
        var today = _world.CurrentDate;
        if (!Enum.IsDefined(scale) || allowSmaller && scale!=CommunityEventScale.Open ||
            _world.IsDissolved(owner) || FundraiserUnavailableReason(owner,DepotPantry.Appeal)!=null ||
            _world.FoodCalls.FindLast(c=>c.Owner==owner) is { } recent &&
                today.DayNumber-recent.Asked.DayNumber<FoodCall.Wait) return null;
        var template=CommunityEventCatalog.Find(CommunityEventKind.Charity);
        var terms=CommunityTerms(template,scale);
        if (CommunityCalendarReason(group,template.Kind,drive,terms.LeadDays+1)!=null) return null;
        var prior=FoodHeld(owner);
        if (prior>=terms.Cost || allowSmaller && prior>=FoodCall.Cost(CommunityEventScale.Local)) return null;
        var draft=new FoodCall(owner,today,drive,scale,allowSmaller,prior,[],default);
        var people=VotingMembers(group).Where(id=>id!=_world.Career?.CharacterId && GetCharacter(id).Age(today)>=18)
            .Take(draft.Needed).ToArray();
        return people.Length==0 ? null : draft with {Signers=people};
    }

    public FoodCall AskForFood(FoodCall request)
    {
        if (request==null || PreviewFoodCall(request.Owner,request.Scale,request.Drive,request.AllowSmaller) is not {} actual ||
            actual with {Signers=request.Signers}!=request || !actual.Signers.SequenceEqual(request.Signers))
            throw new InvalidOperationException("Review the current dates and pledges.");
        var proof=RecordInternal(GetOrganization(actual.Owner),FoodCall.Opened,actual.Request(),null,actual.Sources());
        var signed=actual with {Record=proof.Id};
        _world.FoodCalls.Add(signed);
        return signed;
    }

    public void CancelFoodCall(OrganizationId owner, EventId request)
    {
        var index=_world.FoodCalls.FindLastIndex(c=>c.Owner==owner);
        if (!IsPlayerControlled(owner) || index<0 || _world.FoodCalls[index] is not {Answer:null} call ||
            call.Record!=request || call.Asked!=_world.CurrentDate)
            throw new InvalidOperationException("This food drive is no longer collecting pledges.");
        FinishFoodCall(index,DriveDecision.Cancelled,[]);
    }

    private void CloseFoodCalls(DateOnly date)
    {
        for (int i=_world.FoodCalls.Count-1;i>=0;--i)
        {
            var call=_world.FoodCalls[i];
            if (call.Due<date) break;
            if (call.Answer!=null || call.Due!=date) continue;
            var group=GetOrganization(call.Owner);
            var active=VotingMembers(group).ToHashSet();
            var present=call.Signers.Where(id=>active.Contains(id) && !ResidentBusy(id,date) &&
                !_world.CourtDuty(id,date) && !_world.SectionDuty(id,date)).ToArray();
            var template=CommunityEventCatalog.Find(CommunityEventKind.Charity);
            var verdict=call.Decide(present.Length);
            if (_world.IsDissolved(call.Owner) || FoodHeld(call.Owner)!=call.Prior ||
                CommunityCalendarReason(group,template.Kind,call.Drive,CommunityTerms(template,call.Scale).LeadDays)!=null)
                verdict=DriveDecision.Unavailable;
            FinishFoodCall(i,verdict,present);
        }
    }

    private void FinishFoodCall(int index, DriveDecision decision, CharacterId[] confirmed)
    {
        var call=_world.FoodCalls[index];
        var owner=GetOrganization(call.Owner);
        var result=new FoodDecision(decision,_world.CurrentDate,confirmed,default);
        if (result.Scale is { } scale)
        {
            var template=CommunityEventCatalog.Find(CommunityEventKind.Charity);
            var quote=CommunityPreviewFor(owner,template,scale,call.Drive,[]);
            var gift=CreditDonations(owner,DepotPantry.Appeal,quote.Cost-call.Prior);
            var payment=new CommunityFundingOption(gift.Id,DepotPantry.AppealName,null);
            var booking=WriteCommunityEvent(owner,scale,quote,payment,gift.Id);
            result=result with {Booking=booking.Id,Donation=gift.Movements[^1].TransactionId};
        }
        var settled=call with {Answer=result};
        var proof=RecordInternal(owner,FoodCall.Closed,settled.Verdict(),null,settled.Evidence());
        _world.FoodCalls[index]=settled with {Answer=result with {Record=proof.Id}};
    }
}

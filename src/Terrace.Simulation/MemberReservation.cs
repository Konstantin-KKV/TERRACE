using Terrace.Core;

namespace Terrace.Simulation;

public sealed record MemberOrder(Guid Run,CharacterId Buyer,DateOnly Today,decimal Price,decimal CashAfter,
    DateOnly Earliest,bool NeedsBalance);

public sealed partial class CampaignSimulator
{
    // One first-copy reservation per run. A cancelled buyer may still buy in
    // person after delivery. No serial or group income exists before handover.
    public MemberOrder? QuoteMemberOrder(Guid run)
    {
        if (_world.GoodsRuns.FirstOrDefault(r=>r.Id==run) is not
            { Open:true,Reservation:null,Received:0 } job || !CanSeeCounter(job)) return null;
        var buyer=ActiveCareer().CharacterId;
        return new(run,buyer,_world.CurrentDate,job.Rate.Unit,
            _world.PersonalBalance(buyer)-job.Rate.Unit,job.DeliveryOn(1),job.Awaiting);
    }

    public void ReserveMemberCopy(MemberOrder quote)
    {
        if (quote.CashAfter<0 || QuoteMemberOrder(quote.Run)!=quote)
            throw new InvalidOperationException("Review the current first-copy terms.");
        int index=_world.GoodsRuns.FindIndex(r=>r.Id==quote.Run);
        var job=_world.GoodsRuns[index];
        var debit=PersonalPayment(quote.Buyer,-quote.Price,MemberReservation.Charge);
        var held=new MemberReservation(quote.Today,quote.Buyer,quote.Price,debit,default);
        var note=AddPersonalHistory(MemberReservation.Held,"First member copy paid.",held.Links(job));
        _world.GoodsRuns[index]=job with {Reservation=held with {Record=note.Id}};
    }

    public void CancelMemberCopy(Guid run,MemberReservation order)
    {
        int index=_world.GoodsRuns.FindIndex(r=>r.Id==run);
        if (index<0 || _world.GoodsRuns[index] is not {Open:true,Received:0} job ||
            job.Reservation!=order || order.Refund!=null || order.Buyer!=ActiveCareer().CharacterId)
            throw new InvalidOperationException("No outstanding member order.");
        _world.GoodsRuns[index]=ReverseReservation(job,order);
    }

    private GoodsRun ReverseReservation(GoodsRun job,MemberReservation order)
    {
        var credit=PersonalPayment(order.Buyer,order.Price,MemberReservation.Return);
        var note=AddPersonalHistory(MemberReservation.Reversed,"First member copy refunded.",order.ReturnLinks(job,credit));
        return job with {Reservation=order with {Refund=new(_world.CurrentDate,credit,note.Id)}};
    }
}

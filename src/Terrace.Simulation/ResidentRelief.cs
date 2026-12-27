using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ReliefNotice(CharacterId Person,DateOnly Due,string Stage);

public sealed partial class CampaignSimulator
{
    // Only the person who did both jobs can take the offer. An old call
    // cannot qualify someone twice, and arrears cannot create a chain of jobs.
    private void OfferRelief(HistoricalEvent latest)
    {
        if(latest.Date is {Year:9999,Month:12}) return;
        var id=new CharacterId(latest.RelatedEntityIds.ElementAt(1));
        var end=latest.Date.AddMonths(1);
        var person=GetCharacter(id);
        if(person.Age(end)>=StandHandover.MentorAge || !OutingFree(id,LocalityOf(person),end)) return;
        var first=EvidenceOf(ResidentShift.Type).LastOrDefault(h=>ResidentShift.Covers(h,id,h.Date) &&
            ResidentCover.Qualifies(h,latest));
        if(first==null || EvidenceOf(ResidentCover.Accepted).Any(h=>h.RelatedEntityIds.Contains(first.Id.Value))) return;
        _world.History.Add(new ResidentCover(id,first,latest).Contract());
    }

    private void SettleRelief(DateOnly day)
    {
        if(day.Year==1 && day.Month==1) return;
        var start=day.AddMonths(-1);
        foreach(var record in EvidenceOf(ResidentCover.Accepted).Where(h=>h.Date==start).ToArray())
        {
            var refs=record.RelatedEntityIds.ToArray();
            var id=new CharacterId(refs[0]);
            var shifts=EvidenceOf(ResidentShift.Type);
            var duty=new ResidentCover(id,shifts.First(h=>h.Id.Value==refs[1]),shifts.First(h=>h.Id.Value==refs[2]));
            // Use the local gathering, not the last away ground, as the job site.
            var invite=EvidenceOf(CityOuting.Notice).First(h=>h.Id.Value==duty.Latest.RelatedEntityIds.First());
            var city=_world.PassportStamps.First(s=>s.CharacterId==id && s.FixtureId.Value==invite.RelatedEntityIds.First()).City;
            _world.History.Add(duty.Settlement(OutingFree(id,city,day,checkingContract:true)));
        }
    }

    private bool ReliefReserved(CharacterId person,DateOnly day)
    {
        if(day.Day!=8 || day is {Year:1,Month:1}) return false;
        var booked=day.AddMonths(-1);
        return EvidenceOf(ResidentCover.Accepted).Any(h=>h.Date==booked && h.RelatedEntityIds.First()==person.Value) &&
            !EvidenceOf(ResidentCover.Released).Any(h=>h.Date==day && h.RelatedEntityIds.First()==person.Value);
    }

    private decimal ReliefReserve(CharacterId person,DateOnly day) =>
        ResidentCover.Reserve(person,day,EvidenceOf(ResidentCover.Worked),EvidenceOf(ResidentShift.Type));

    // Only dates and actual availability are shared with the member's own
    // group. Private quotes and the travel receipts never enter the view.
    public IReadOnlyList<ReliefNotice> GroupRelief(OrganizationId id)
    {
        if(!IsPlayerControlled(id)) return [];
        var group=GetOrganization(id);
        var day=_world.CurrentDate;
        var recent=_world.History.Where(h=>h.Type is ResidentCover.Accepted or ResidentCover.Worked or ResidentCover.Released &&
            day.DayNumber-h.Date.DayNumber is >=0 and <=62).ToList();
        return recent.Where(h=>h.Type==ResidentCover.Accepted).Select(h=>
        {
            var result=recent.FirstOrDefault(e=>e.Type!=ResidentCover.Accepted && e.RelatedEntityIds.ElementAt(1)==h.Id.Value);
            return new ReliefNotice(new CharacterId(h.RelatedEntityIds.First()),h.Date.AddMonths(1),result?.Type??h.Type);
        }).Where(a=>day.DayNumber-a.Due.DayNumber<=30 && group.Members.TryGetValue(a.Person,out var role) &&
            WorldState.IsCurrentMember(role)).OrderBy(a=>a.Due).ThenBy(a=>a.Person.Value).ToList();
    }
}

using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ReflectionOffer(SharedReflection Evidence,Conviction Previous,Conviction Next);

public sealed partial class CampaignSimulator
{
    // Do not infer the host's stance from a symbol, a hometown, a private
    // score or the group charter. Either participant can keep working regardless.
    public IReadOnlyList<ReflectionOffer> AfterWorkingTogether()
    {
        if (_world.Career is not {IsPersonalMode:true,CityVisits:{Count:>0} visits,Descriptions:{Count:>0} notes} ||
            visits[^1] is not { } visit || visit.On!=_world.CurrentDate ||
            CityReply(visit) is not {Type:CityVisit.FollowUp} shift ||
            notes.Any(r=>r.Reflection?.Visit==visit.Receipt)) return [];
        var career=_world.Career;
        var earlier=visits.Any(v=>v.Host==visit.Host && v.On<visit.On);
        var visitIndex=_world.History.FindLastIndex(h=>h.Id==visit.Receipt);
        var offers=new List<ReflectionOffer>();
        foreach(var spoken in IntroductionOf(visit.Host).Statements)
        {
            if (!SharedReflection.Relevant(visit.Activity,spoken.Topic) ||
                notes.FindLast(n=>n.View?.Topic==spoken.Topic) is not {View:{} prior} page) continue;
            if(page.Day==visit.On)
            {
                var proof=page.Entry(career).Id;
                if (_world.History.FindLastIndex(h=>h.Id==proof)>=visitIndex) continue;
            }
            foreach (var choice in Enum.GetValues<ReflectionChoice>())
            {
                if (SharedReflection.Change(prior,spoken,earlier,choice) is not { } next) continue;
                offers.Add(new(new(visit.Receipt,shift.Id,visit.Host,spoken,choice),prior,next));
            }
        }
        return offers;
    }

    public void NoteDifference(ReflectionOffer expected)
    {
        var career=ActiveCareer();
        if (!AfterWorkingTogether().Contains(expected))
            throw new InvalidOperationException("Recheck this visit and the earlier statement.");
        RecordDescription(career,new(career.Descriptions!.Count,_world.CurrentDate,null,expected.Next)
            {Reflection=expected.Evidence});
    }
}

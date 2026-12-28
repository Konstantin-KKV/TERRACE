using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum WharfPreference { Gallery, Ramp }
public enum WharfPlan { Gallery, Ramp, Original }

/// <summary>One trial of the layout for the inaugural home match.
/// Six places can be exchanged under each arrangement. Season ownership and
/// ordinary gate admission never move into the crew allocation.</summary>
public sealed record WharfHearing(FixtureId Match, DateOnly Opens, DateOnly Filed, EventId Notice,
    EventId Closure, WharfPreference Request, WharfPlan Verdict)
{
    public const string Decision="WharfInauguralLayout";
    public const string Row="Leave the bottom row clear for the Wharf Park gallery.";
    public const string Edge="Keep the last two columns clear for the Wharf Park ramp.";
    public const int Days=7;

    public static Fixture? Opening(WorldState w,GroundTransfer site) =>
        w.Fixtures.Where(f=>GroundTransfer.Home(f) && f.Date>site.LastMatch)
            .OrderBy(f=>f.Date).ThenBy(f=>f.Id.Value).FirstOrDefault();

    public static WharfHearing? Read(WorldState w,GroundTransfer site,WharfPreference request,DateOnly on)
    {
        if (!Enum.IsDefined(request) || site.Settlement is not {} close || on<close.On ||
            Opening(w,site) is not {} next || next.Date.DayNumber-on.DayNumber<Days ||
            w.GroundIdOf(next)!=GroundTransfer.Wharf.Id) return null;
        // The venue needs more than an isolated recollection to rebuild a
        // gallery. A ramp instead requires evidence of a group arrival.
        var decision=request==WharfPreference.Gallery ?
            close.Review is {Returned:true,Art:not null} ? WharfPlan.Gallery : WharfPlan.Original :
            w.MatchdayPlans.Any(p=>p.FixtureId==site.Farewell && p.OrganizationId==site.First.Group &&
                p.Outcome is {Attendance:>0}) ? WharfPlan.Ramp : WharfPlan.Original;
        return new(next.Id,next.Date,on,site.Notice,close.Record,request,decision);
    }

    public HomeExchange Inventory()=>Verdict switch
    {
        WharfPlan.Gallery=>new(GroundTransfer.Wharf.Id,4,1,1),
        WharfPlan.Ramp=>new(GroundTransfer.Wharf.Id,3,0,3),
        _=>new(GroundTransfer.Wharf.Id,4,0,2)
    };

    // The full paper template is kept. Only the visible part can project into
    // an exit. The centre is a different physical block.
    public string? Refusal(IReadOnlyList<DesignElement> layers,int rows,int columns)
    {
        if (Verdict==WharfPlan.Original || rows!=StandSurface.Lower.Rows || columns!=StandSurface.Lower.Columns) return null;
        var field=StandDesignGeometry.Compose(rows,columns,layers);
        if (Verdict==WharfPlan.Gallery)
            return Enumerable.Range(0,columns).Any(c=>field[rows-1,c]>=0) ? Row : null;
        for(int r=0;r<rows;r++)
            if (field[r,columns-1]>=0 || field[r,columns-2]>=0) return Edge;
        return null;
    }

    public HistoricalEvent Paper(OrganizationId owner)
    {
        Guid[] links=[owner.Value,Match.Value,Notice.Value,Closure.Value,GroundTransfer.Wharf.Id.Value];
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {Decision,links,Filed,Opens,Request,Verdict});
        var key=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(key,Filed,Decision,FormattableString.Invariant($"Wharf Park · {Opens:yyyy-MM-dd} · {Request} · {Verdict}"),links) { RestrictedTo=[owner] };
    }

    public static WharfHearing? For(WorldState w,Fixture game) =>
        w.OldEnd?.Hearing is {} hearing && hearing.Match==game.Id ? hearing : null;
}

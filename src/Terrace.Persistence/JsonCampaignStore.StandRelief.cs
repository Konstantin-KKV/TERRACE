using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadStandRelief(CampaignSnapshot snapshot,WorldState world)
    {
        var moves=world.Banners.SelectMany(c=>c.Trail).Count(t=>t.Kind==BannerProvenanceKind.Deferred);
        if (moves!=(snapshot.StandBreaks?.Count(b=>b?.Move!=null)??0))
            throw new InvalidDataException("A banner transfer lacks its duty record.");
        var papers=world.History.Where(h=>StandRelief.IsRecord(h.Type)).Select(h=>h.Id).ToHashSet();
        if (snapshot.StandBreaks is not {Count:>0} cases)
        {
            if (papers.Count>0 || snapshot.FormatVersion==StandReliefVersion)
                throw new InvalidDataException("A stand duty record is missing.");
            return;
        }
        var index=IndexFor(world);
        var results=new HashSet<EventId>();
        var shifts=new HashSet<EventId>();
        foreach(var b in cases)
        {
            if (snapshot.FormatVersion<StandReliefVersion || b==null || b.Started>world.CurrentDate ||
                DateOnly.MaxValue.DayNumber-b.Started.DayNumber<28 || !results.Add(b.CupResult) ||
                world.StandDebates.SingleOrDefault(d=>d.Owner==b.Group && d.Latest().Record==b.CupResult)?.Latest()
                    is not {Reply:StandReply.Played, People.Count:4} outcome ||
                outcome.People[1]!=b.Member || outcome.On!=b.Started ||
                world.StandBreaks.Any(a=>a.Group==b.Group && a.ReturnOn()>b.Started) ||
                world.Banners.FirstOrDefault(c=>c.Id==b.Cloth && c.OwnerId==b.Group) is not {WidthMetres:>3} cloth ||
                world.Fixtures.FirstOrDefault(f=>f.Id==b.First) is not { } first ||
                first.Date<=b.Started || first.Date>b.Started.AddDays(7) ||
                !ValidBooking(b.Booking,b.First,b.Started))
                throw new InvalidDataException("Missing tournament, carrier or paid banner booking.");
            bool ValidBooking(EventId id,FixtureId game,DateOnly by)
            {
                if (index.History[id].Count()!=1) return false;
                var h=index.History[id].Single();
                return h.Type=="BannerBooked" && h.Date<=by &&
                    world.Banners.Any(c=>c.Id==b.Cloth &&
                        h.RelatedEntityIds.SequenceEqual(BannerBooking.Keys(c,game,h.RelatedEntityIds.Count==4)) &&
                        c.Trail.Any(t=>t.HistoryId==id && t.Kind==BannerProvenanceKind.Booked)) &&
                    world.MatchdayPlans.Any(p=>p.OrganizationId==b.Group && p.FixtureId==game && p.ConfirmedOn<=h.Date);
            }
            void Check(EventId id,string kind,DateOnly on,params Guid[] extra)
            {
                Guid[] refs=kind==StandRelief.Helped ? extra :
                    [..b.References(),..kind==StandRelief.Opened ? Array.Empty<Guid>() : [b.Notice.Value],..extra];
                OrganizationId[] audience=kind==StandRelief.Helped ? [] : [b.Group];
                if (!papers.Remove(id) || index.History[id].Count()!=1 ||
                    index.History[id].Single() is not {Provenance:DataProvenance.Simulated,RestrictedTo:{ } readers} h ||
                    h.Type!=kind || h.Description!=b.Caption(kind) || h.Date!=on || on>world.CurrentDate ||
                    !h.RelatedEntityIds.SequenceEqual(refs) || !readers.SequenceEqual(audience))
                    throw new InvalidDataException("Invalid duty date, source or audience.");
            }
            Check(b.Notice,StandRelief.Opened,b.Started);
            if (b.Cover is { } shift)
            {
                if (shift.Day<b.Started || shift.Day>=b.ReviewOn() || shift.Helper!=outcome.People[0] ||
                    !shifts.Add(shift.Activity) || world.Career is not { } career || career.CharacterId!=shift.Helper ||
                    !career.Activities.Any(a=>a.RecordId==shift.Activity && a.Kind==PersonalActionKind.Volunteer &&
                        a.On==shift.Day && a.Hours==3 && a.TransactionId==null))
                    throw new InvalidDataException("The private workshop shift has no volunteer time.");
                Check(shift.Proof,StandRelief.Helped,shift.Day,shift.Helper.Value,b.Member.Value,b.Notice.Value,shift.Activity.Value);
            }
            if (b.Move is { } move)
            {
                if (move.Day<b.Started || move.Day>=first.Date || !ValidBooking(move.Booking,move.Target,move.Day) ||
                    index.History[move.Booking].Single().Date!=move.Day ||
                    world.Fixtures.FirstOrDefault(f=>f.Id==move.Target) is not { } later ||
                    later.Date<(b.Cover!=null && b.Cover.Day<=move.Day ? b.ReviewOn() : b.Started.AddDays(28)) ||
                    cloth.Trail.Count(t=>t.Kind==BannerProvenanceKind.Deferred && t.On==move.Day && t.HistoryId==move.Record)!=1 ||
                    cloth.Bookings.Any(q=>q.FixtureId==b.First) || cloth.Appearances.Any(a=>a.FixtureId==b.First))
                    throw new InvalidDataException("The postponed cloth must have one later booking.");
                Check(move.Record,StandRelief.Deferred,move.Day,move.Target.Value,move.Booking.Value);
            }
            if ((b.ReviewOn()<=world.CurrentDate)!=b.Review.HasValue ||
                (b.ReturnOn()<=world.CurrentDate)!=b.Closed.HasValue ||
                world.MatchdayPlans.Any(p=>p.OrganizationId==b.Group && p.Outcome is { } o &&
                    b.Out(o.ResolvedOn) && o.Attendees.Contains(b.Member)))
                throw new InvalidDataException("Missing review or conflicting group attendance.");
            if (b.Review is { } review) Check(review,StandRelief.Reviewed,b.ReviewOn());
            if (b.Closed is { } end) Check(end,StandRelief.Ended,b.ReturnOn(),b.Review!.Value.Value);
            world.StandBreaks.Add(b);
        }
        if (papers.Count!=0) throw new InvalidDataException("Unlinked stand duty records.");
    }
}

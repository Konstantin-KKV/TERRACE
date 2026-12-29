using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateFestivals(WorldState world,int version)
    {
        var entries=world.InternationalPrograms.Where(p=>p.Festival!=null).ToArray();
        if (entries.Length>0 ? version<FestivalVersion : version==FestivalVersion)
            throw new InvalidDataException("The festival register requires its own compatible format.");
        if (entries.Any(p=>p.Festival!.Kind==FestivalKind.PrintDuel) ? version<PrintDuelVersion : version==PrintDuelVersion)
            throw new InvalidDataException("A print contest requires its own compatible format.");
        if (entries.Any(p=>p.Festival!.Recollection!=null) ? version<FestivalRecollectionVersion : version==FestivalRecollectionVersion)
            throw new InvalidDataException("A joint account needs the exchange recollection format.");
        var papers=world.History.Where(h=>h.Type is SupporterFestival.Reserved or SupporterFestival.Answered
            or SupporterFestival.Finished).Select(e=>e.Id).ToHashSet();
        var payments=world.Transactions.Where(t=>t.Category==SupporterFestival.Category).Select(t=>t.Id).ToHashSet();
        var index=IndexFor(world);
        void Check(HistoricalEvent target)
        {
            if (!papers.Remove(target.Id) || index.History[target.Id] is not [{ RestrictedTo:null } row] ||
                row.Type!=target.Type || row.Date!=target.Date || row.Provenance!=DataProvenance.Simulated ||
                row.Description!=target.Description || !row.RelatedEntityIds.SequenceEqual(target.RelatedEntityIds))
                throw new InvalidDataException("An exchange session lost its dated evidence.");
        }
        foreach (var p in entries.OrderBy(item=>item.Outcome?.On ?? DateOnly.MaxValue))
        {
            var f=p.Festival!;
            var day=index.Fixtures[p.FixtureId].Single().Date;
            bool PaidOn(OrganizationId group,DateOnly date) => world.MatchdayPlans.Any(plan=>
                plan.FixtureId==p.FixtureId && plan.OrganizationId==group && plan.ConfirmedOn<=date &&
                (plan.Cancellation==null || plan.Cancellation.CancelledOn>=date));
            if (p.PartnerId is not { } other || !Enum.IsDefined(f.Kind) || f.Booked<p.AgreedOn ||
                !FestivalPress.Valid(f.Kind==FestivalKind.PrintDuel,f.Cut) ||
                !FestivalPress.Valid(f.Kind==FestivalKind.PrintDuel && f.Reply is { Accepted:true },f.Reply?.Cut) ||
                f.Booked>world.CurrentDate || day.DayNumber-f.Booked.DayNumber<2 || !PaidOn(p.OrganizerId,f.Booked) ||
                f.ReturnVisit!=SupporterFestival.Prior(world,p,f.Booked) ||
                f.Recollection is { } prior && (f.Kind!=FestivalKind.StoryTable || f.ReturnVisit!=null ||
                    SupporterFestival.LastBeforeBreak(world,p,f.Booked)?.Festival?.Result?.Record!=prior) ||
                f.Fee!=SupporterFestival.Price(f.Kind,f.ReturnVisit!=null) || !payments.Remove(f.Debit) ||
                index.Transactions[f.Debit] is not [var transfer] || transfer!=f.Payment(p))
                throw new InvalidDataException("Invalid festival venue, date, organiser or return tariff.");
            Check(f.Notice(p));
            if (f.Reply is { } reply)
            {
                if (reply.On<f.Booked || reply.On>=day || reply.On>world.CurrentDate ||
                    reply.Accepted && (!PaidOn(other,reply.On)||!PaidOn(p.OrganizerId,reply.On)))
                    throw new InvalidDataException("The invited stand could not accept this session.");
                Check(f.Answer(p,reply));
            }
            if ((p.Outcome!=null)!=(f.Result!=null))
                throw new InvalidDataException("The festival must settle with the fixture.");
            if (f.Result is { } final)
            {
                if (!f.Resolve(world,p,final.Record).Same(final))
                    throw new InvalidDataException("Incorrect festival participants or results.");
                Check(f.Report(p,final));
            }
        }
        if (papers.Count!=0 || payments.Count!=0)
            throw new InvalidDataException("Orphan festival records.");
    }
}

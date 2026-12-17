using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Match imagery references a single historical display. Keep the stamp and
    // private receipt out of the copy submitted to the board.
    private static void ValidateFilm(WorldState world,int version)
    {
        var named=world.Career?.Press;
        var count=world.History.Count(h=>h.Type==Negative.Evidence);
        if (world.Career is not { } career || named?.Film is not { } shots)
        {
            if (version==FilmVersion || count!=0 || named?.Reports.Exists(a=>a.Post?.Photo!=null)==true)
                throw new InvalidDataException("A photograph requires its private original.");
            return;
        }
        if (version<FilmVersion || shots.Count==0 || count!=shots.Count)
            throw new InvalidDataException("Missing photograph receipts or incompatible album.");
        var file=new OfficialPressFile(world);
        var index=IndexFor(world);
        var tickets=world.PassportStamps.Where(s=>s.CharacterId==career.CharacterId).ToDictionary(s=>s.FixtureId);
        var shows=world.Choreographies.Where(c=>c.Outcome!=null).ToDictionary(c=>c.Outcome!.HistoryId);
        var records=world.History.Select((h,i)=>(h.Id,i)).ToDictionary(h=>h.Id,h=>h.i);
        var used=new Dictionary<FixtureId,Negative>();
        var signatures=(career.Names??[]).Where(a=>a!=null)
            .Select(a=>(Name:a,Position:records.GetValueOrDefault(a.Entry(career).Id,-1)))
            .Where(s=>s.Position>=0).OrderBy(s=>s.Position).ToArray();
        var last=career.StartedOn;
        foreach (var shot in shots)
        {
            if (shot?.Print is not {Moment:{Subject:PressSubject.Display,Participants:>0} subject} print ||
                !Enum.IsDefined(print.Lens) || !PressBook.ValidCopy(print.Byline) ||
                shot.Owner!=career.CharacterId || shot.Developed<last || shot.Developed>world.CurrentDate ||
                shot.Developed<subject.Day || shot.Developed.DayNumber-subject.Day.DayNumber>SectionSwap.FilmDays(career,shot.Fixture) ||
                shot.Id!=PressBook.Key(career.StartedId,shot.Fixture,shot.Developed,Negative.Evidence) ||
                !used.TryAdd(shot.Fixture,shot) || !tickets.TryGetValue(shot.Fixture,out var stamp) ||
                stamp.HistoryId!=shot.Stamp || stamp.Ground!=print.Ground || stamp.Date!=subject.Day ||
                subject.Day<career.StartedOn || file.Find(subject.Source)!=subject ||
                !shows.TryGetValue(subject.Source,out var display) || display.FixtureId!=shot.Fixture ||
                display.Outcome?.Result is not (ChoreographyResult.Partial or ChoreographyResult.Complete) ||
                index.Fixtures[shot.Fixture].SingleOrDefault() is not {Result:not null} game || game.Date!=subject.Day ||
                index.History[shot.Result] is not [{Type:"FixtureResult",RestrictedTo:null} score] || score.Date!=game.Date ||
                !score.RelatedEntityIds.SequenceEqual([game.Id.Value,game.HomeClubId.Value,game.AwayClubId.Value]) ||
                index.History[shot.Id] is not [{Type:Negative.Evidence,RestrictedTo:{Count:0}} receipt] ||
                receipt.Date!=shot.Developed || receipt.Provenance!=DataProvenance.Simulated ||
                records[subject.Source]>=records[shot.Id] || records[shot.Result]>=records[shot.Id] ||
                !records.TryGetValue(shot.Stamp,out var issued) || issued>=records[shot.Id])
                throw new InvalidDataException("The photograph needs an attended public performance on the stated day.");
            var expected=shot.Receipt();
            if (expected.Description!=receipt.Description || !expected.RelatedEntityIds.SequenceEqual(receipt.RelatedEntityIds))
                throw new InvalidDataException("The photograph has changed since development.");
            var signer=signatures.LastOrDefault(s=>s.Position<records[shot.Id]).Name;
            var byline=signer is {Public:true} ? signer.Nickname : world.Characters[career.CharacterId].Name;
            if (print.Byline!=byline) throw new InvalidDataException("The photographer's original signature is missing.");
            last=shot.Developed;
        }
        foreach (var article in named.Reports)
        {
            used.TryGetValue(article.Fixture,out var original);
            if (article.Post?.Photo is { } publicPrint && original?.Print!=publicPrint ||
                original!=null && (article.Post is { } post &&
                    (original.Developed>post.Day || records[original.Id]>=records[post.Id]) ||
                    article.Circle is { } copy && (original.Developed>copy.Day || records[original.Id]>=records[copy.Id])))
                throw new InvalidDataException("A share can only include an existing print from that fixture.");
        }
    }
}

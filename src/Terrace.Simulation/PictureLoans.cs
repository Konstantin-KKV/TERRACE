using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Credited inventory visible to the host. A record is not a licence to render the photo.</summary>
public sealed record PrintFiling(EventId Opening, OrganizationId Host, string Credit, string Ground, DateOnly Taken,
    DateOnly Granted, DateOnly Through, EventId? Return, DateOnly? Returned);

public sealed partial class CampaignSimulator
{
    // Build both paths in one pass per archive refresh. No stamp, private negative, owner ID or pixels.
    public IReadOnlyDictionary<EventId, PrintFiling> FiledPrints()
    {
        var index = new Dictionary<EventId, PrintFiling>();
        if (_world.SelectedOrganizationId is not { } host || !IsPlayerControlled(host) ||
            _world.Career?.Press?.Film is not { Count: > 0 } film) return index;
        var originals = film.Where(n => n.Print.Moment.Group == host).ToLookup(n => n.Print.Moment.Source.Value);
        foreach (var paper in _world.History)
        {
            if (paper.Type is not (ArchivePrint.Lent or ArchivePrint.Recalled) ||
                paper.RestrictedTo is not { Count: 1 } || !IsHistoryVisibleTo(paper, host) || paper.Date > _world.CurrentDate)
                continue;
            var ids = paper.RelatedEntityIds.ToArray();
            if (paper.Type == ArchivePrint.Lent && ids.Length == 3 && ids[0] == host.Value &&
                originals[ids[2]].Take(2).ToArray() is [{ } shot] && shot.Fixture.Value == ids[1] &&
                shot.Developed <= paper.Date && paper.Date.DayNumber <= DateOnly.MaxValue.DayNumber - ArchivePrint.Days + 1)
            {
                var loan = ArchivePrint.Grant(shot, paper.Date);
                if (loan.Opening != paper.Id) continue;
                index[paper.Id] = new(paper.Id, host, shot.Print.Byline, shot.Print.Ground, shot.Print.Moment.Day,
                    paper.Date, loan.Through, null, null);
            }
            else if (paper.Type == ArchivePrint.Recalled && ids.Length == 2 && ids[0] == host.Value &&
                index.TryGetValue(new(ids[1]), out var prior) && prior.Return == null &&
                prior.Granted <= paper.Date && paper.Date <= prior.Through)
            {
                index[prior.Opening] = index[paper.Id] = prior with { Return = paper.Id, Returned = paper.Date };
            }
        }
        return index;
    }
    public ArchivePrint? OfferArchivePrint(Negative shot)
    {
        var day=_world.CurrentDate;
        var host=shot.Print.Moment.Group;
        if(_world.Career is not { IsPersonalMode:true } career || career.CharacterId!=shot.Owner ||
            career.Press?.Film?.Contains(shot)!=true || shot.Developed>day || _world.IsDissolved(host) ||
            day.DayNumber>DateOnly.MaxValue.DayNumber-ArchivePrint.Days+1 || ArchivePrint.Find(_world,shot)!=null) return null;
        return ArchivePrint.Grant(shot,day);
    }

    public void LendArchivePrint(Negative shot,ArchivePrint reviewed,bool shareCredit)
    {
        if(!shareCredit || reviewed==null || OfferArchivePrint(shot)!=reviewed)
            throw new InvalidOperationException("Review the byline, venue and last day of the display.");
        _world.History.Add(reviewed.OpeningPaper(shot.Fixture));
    }

    public void RecallArchivePrint(Negative shot,ArchivePrint reviewed)
    {
        if(_world.Career is not { IsPersonalMode:true } career || career.CharacterId!=shot.Owner ||
            career.Press?.Film?.Contains(shot)!=true || reviewed==null || !reviewed.Active(_world.CurrentDate) ||
            ArchivePrint.Find(_world,shot)!=reviewed)
            throw new InvalidOperationException("No active display of this photograph.");
        _world.History.Add(reviewed.ReturnPaper(_world.CurrentDate));
    }

    public MatchPrint? ArchivePhotograph(EventId accession)
    {
        if(_world.Career?.Press?.Film is not { } film || _world.SelectedOrganizationId is not { } owner ||
            !IsPlayerControlled(owner)) return null;
        foreach(var shot in film.Where(p=>p.Print.Moment.Group==owner))
            if(ArchivePrint.Find(_world,shot) is { } loan && loan.Opening==accession && loan.Active(_world.CurrentDate))
                return loan.Image;
        return null;
    }
}

using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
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

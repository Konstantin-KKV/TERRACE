using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public bool CanRememberPort() => _world.Career is {IsPersonalMode:true,Port:null} career &&
        _world.NorthportLease is {Ruling.Renewed:false} file &&
        GetCharacter(career.CharacterId).ClubAffinity==file.Club &&
        PersonalFreeHours(_world.CurrentDate)>=PortLoyalty.MeetingHours;

    public PortLoyalty RememberPort()
    {
        if (!CanRememberPort()) throw new InvalidOperationException("Recheck the hearing and your free time.");
        var file=_world.NorthportLease!;
        var person=ActiveCareer();
        var story=new PortLoyalty(file.Club,file.Ruling!.Id,file.Fixture,_world.CurrentDate,new(_world.NextDeterministicGuid()));
        _world.History.Add(story.Entry(person.CharacterId,false));
        return person.Port=story;
    }

    public bool CanChangePort(PortRegistration filing) =>
        filing!=null && _world.Career is {IsPersonalMode:true,Port:{Change:null} story,IsRetired:false} career &&
        _world.CurrentDate>story.Gathering && filing.Predecessor==story.Original && filing.Ruling==story.Ruling &&
        _world.PortRegistrations.Contains(filing) && !_world.IsDissolved(filing.Group) &&
        !_world.ClubDissolved(filing.Club,_world.CurrentDate) &&
        !_world.Organizations.Values.Any(g=>g.Members.TryGetValue(career.CharacterId,out var status) && WorldState.IsCurrentMember(status)) &&
        PersonalFreeHours(_world.CurrentDate)>=PortLoyalty.ChoiceHours;

    public PortAllegiance ChangePort(PortRegistration filing)
    {
        if (!CanChangePort(filing)) throw new InvalidOperationException("Recheck your membership and the registration.");
        var person=ActiveCareer();
        var change=new PortAllegiance(filing.Club,filing.Record,_world.CurrentDate,new(_world.NextDeterministicGuid()));
        person.Port=person.Port! with {Change=change};
        _world.History.Add(person.Port.Entry(person.CharacterId,true));
        return change;
    }
}

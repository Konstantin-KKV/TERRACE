using Terrace.Core;

namespace Terrace.Simulation;

public sealed record OfficialOpportunity(CharacterId Signer, PublicBrief Subject, OfficialStatement Basic,
    OfficialStatement? WithEvidence);

public sealed partial class CampaignSimulator
{
    // Acting for the organization is distinct from a supporter filing personal copy.
    private bool CanSignPress(Organization group, CharacterId id) => IsPlayerControlled(group.Id)
        && group.LeaderId == id && IsEligibleLeader(group, id) && GetCharacter(id).SteppedBackOn == null
        && !LeadershipQuestionPending(group.Id);

    public IReadOnlyList<OfficialOpportunity> OfficialPressOpportunities(OrganizationId owner)
    {
        var group = GetOrganization(owner);
        if (group.LeaderId is not { } signer || !CanSignPress(group,signer)) return [];
        var file = new OfficialPressFile(_world);
        var day = _world.CurrentDate;
        var choices = new List<OfficialOpportunity>();
        foreach (var subject in file.Current(owner,day))
        {
            if (file.Compose(owner,signer,subject.Source,null,day) is not { } basic) continue;
            var citation = file.Evidence(subject,day);
            var revised = citation == null ? null : file.Compose(owner,signer,subject.Source,citation.Source,day);
            choices.Add(new(signer,subject,basic.Statement,revised?.Statement));
        }
        return choices;
    }

    public OfficialStatement PublishOfficialStatement(OrganizationId owner, CharacterId signer,
        EventId source, EventId? evidence = null)
    {
        if (!CanSignPress(GetOrganization(owner), signer))
            throw new InvalidOperationException("The selected organization's current representative must sign.");
        var file = new OfficialPressFile(_world);
        var mail = file.Compose(owner,signer,source,evidence,_world.CurrentDate)
            ?? throw new InvalidOperationException("The public source, evidence or publication window has changed.");
        _world.OfficialLetters.Add(mail);
        _world.History.Add(mail.Statement.Receipt());
        return mail.Statement;
    }

    public int OfficialReadership(OrganizationId owner) =>
        _world.OfficialLetters.Where(m => m.Statement.Owner == owner && m.Statement.Issued <= _world.CurrentDate
            && _world.CurrentDate.DayNumber - m.Statement.Issued.DayNumber < OfficialStatement.AudienceDays)
            .SelectMany(m => m.Delivered).Distinct().Count();
}

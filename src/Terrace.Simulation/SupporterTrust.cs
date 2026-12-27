using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public SupporterTrust? ConsultTrust(OrganizationId id, bool guarantee)
    {
        var group = GetOrganization(id);
        var today = _world.CurrentDate;
        if (_world.ClubTrust != null || !IsPlayerControlled(id) || group.LeaderId is not { } leader ||
            DomesticInstitutionOf(id) is not { TransferId: not null, Federation: null, Regional: null } transfer ||
            transfer.ClubId != group.ClubId || transfer.ObserverId != id ||
            today.DayNumber - transfer.TransferOn.DayNumber is < 0 or > 14 ||
            SupporterTrust.HomeDate(_world,group.ClubId,today) is not { } match) return null;
        var (panel,threshold) = ConsentRule(Politics(group));
        if (panel.Count < 2 || threshold < 1 || !panel.Any(p => p.Id == leader)) return null;
        var roster = panel.OrderBy(p => p.Id.Value).Select(p =>
        {
            var skills = GetCharacter(p.Id).Skills;
            var position = group.Cash < 2 * SupporterTrust.Required ? TrustPosition.Independent :
                BallotInstruction(p.Id,ticket:false) switch
                {
                    >= 60 => TrustPosition.MutualAid,
                    > 0 => TrustPosition.KeepReserve,
                    <= 0 => TrustPosition.Independent,
                    _ when skills.Contains(CharacterSkill.Strategy) => TrustPosition.MutualAid,
                    _ when skills.Contains(CharacterSkill.Finance) => TrustPosition.SoleBacker,
                    _ => TrustPosition.KeepReserve
                };
            return new TrusteeBallot(p.Id,p.Weight,position);
        }).ToList();
        return new(transfer.Id,group.ClubId,id,leader,group.Governance,threshold,roster,today,
            match.Id,match.Date,guarantee,default,null);
    }

    public SupporterTrust SubmitTrust(SupporterTrust proposal)
    {
        var current = ConsultTrust(proposal.Founder,proposal.Guarantee);
        if (current == null || !current.Roll.SequenceEqual(proposal.Roll) ||
            current with { Roll=proposal.Roll } != proposal)
            throw new InvalidOperationException("Reopen the community share offer.");
        var group = GetOrganization(current.Founder);
        if (current.Approved())
        {
            if (group.Cash < current.Pledge()) throw new InvalidOperationException("The deposit is no longer available.");
            var debit = _world.NextDeterministicGuid();
            _world.Organizations[group.Id] = group with { Cash = group.Cash - current.Pledge() };
            _world.Transactions.Add(new(debit,current.Opened,-current.Pledge(),group.Id.Value.ToString(),
                current.Account(),SupporterTrust.Fund));
            current = current with { Deposit = debit };
        }
        var vote = AddRestrictedHistory(SupporterTrust.Ballot,current.MotionText(),[current.Founder],current.BallotLinks());
        return _world.ClubTrust = current with { Minutes=vote.Id };
    }

    public bool CanSubscribeTrust() => _world.ClubTrust is { Deposit: not null, Subscription: null,
            Guarantee: false, Ruling: null } bid && _world.CurrentDate <= bid.Match &&
        _world.Career is { IsPersonalMode: true, IsRetired: false } career &&
        GetCharacter(career.CharacterId).ClubAffinity == bid.Club &&
        _world.PersonalBalance(career.CharacterId) >= SupporterTrust.Stake && PersonalFreeHours(_world.CurrentDate) >= 1;

    public void SubscribeTrust(EventId minutes)
    {
        if (!CanSubscribeTrust() || _world.ClubTrust is not { } t || t.Minutes != minutes)
            throw new InvalidOperationException("The personal subscription is unavailable.");
        var who = ActiveCareer().CharacterId;
        var debit = PersonalPayment(who,-SupporterTrust.Stake,SupporterTrust.Gift);
        var note = AddPersonalHistory(SupporterTrust.PrivatePledge,t.PrivateText(false),t.PrivateLinks(who,debit));
        _world.ClubTrust = t with { Subscription = new(who,_world.CurrentDate,debit,note.Id) };
    }

    private void SettleTrust(DateOnly today)
    {
        if (_world.ClubTrust is not { Deposit: not null, Ruling: null } t || today != t.Hearing()) return;
        var (decision,report) = t.Evaluate(_world);
        Guid? refund = null, personal = null, licence = null, share = null;
        EventId? privateReturn = null;
        if (decision == TrustDecision.Seated)
        {
            licence = _world.NextDeterministicGuid();
            share = _world.NextDeterministicGuid();
            _world.Transactions.Add(new(licence.Value,today,-SupporterTrust.LicenceCost,t.Account(),"Federation",SupporterTrust.Licence));
            _world.Transactions.Add(new(share.Value,today,-SupporterTrust.Stake,t.Account(),"Standbridge Cooperative",SupporterTrust.Equity));
        }
        else
        {
            var sponsor = GetOrganization(t.Founder);
            refund = _world.NextDeterministicGuid();
            _world.Organizations[t.Founder] = sponsor with { Cash = sponsor.Cash + t.Pledge() };
            _world.Transactions.Add(new(refund.Value,today,t.Pledge(),t.Account(),t.Founder.Value.ToString(),SupporterTrust.Returned));
            if (t.Subscription is { } donor)
            {
                personal = PersonalPayment(donor.Donor,SupporterTrust.Stake,SupporterTrust.Rebate);
                privateReturn = AddPersonalHistory(SupporterTrust.PrivateRefund,t.PrivateText(true),
                    t.PrivateLinks(donor.Donor,personal.Value)).Id;
            }
        }
        var outcome = new TrustRuling(decision,report,default,refund,personal,privateReturn,licence,share);
        var ruling = AddHistory(today,SupporterTrust.Judgement,t.ResultText(decision),t.ClosingLinks(outcome));
        _world.ClubTrust = t with { Ruling=outcome with { Record=ruling.Id } };
    }
}

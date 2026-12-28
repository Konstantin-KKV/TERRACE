using Terrace.Core;

namespace Terrace.Simulation;

public enum EndBlock { NoMandate, NoWitness, NoFixture, PriorBooking, Funds }

public sealed record EndProposal(OrganizationId Owner, DateOnly Today, EndMemory? First, CharacterId? Delegate,
    FixtureId? Farewell, DateOnly? LastMatch, HeritageGoal Goal, bool Guarantee, decimal Cash, EndBlock? Block);

public sealed partial class CampaignSimulator
{
    public EndProposal? ReviewEnd(OrganizationId owner, HeritageGoal goal, bool guarantee, string? sector=null)
    {
        if (!Enum.IsDefined(goal)) throw new ArgumentOutOfRangeException(nameof(goal));
        var group = GetOrganization(owner);
        if (!GroundTransfer.Pilot(_world) || group.ClubId != GroundTransfer.Club ||
            _world.OldEnd != null || _world.Venues.ContainsKey(GroundTransfer.Wharf.Id)) return null;
        var today = _world.CurrentDate;
        var first = new [] { StandSurface.LowerId,StandSurface.CentreId }
            .Where(s=>sector==null || s==sector).Select(s => EndMemory.First(_world,owner,s,today))
            .OfType<EndMemory>().OrderBy(x => x.On).ThenBy(x => x.Print.Value).FirstOrDefault();
        var last = GroundTransfer.NextFarewell(_world,today);
        EndBlock? blocked = !IsPlayerControlled(owner) || group.LeaderId == null ? EndBlock.NoMandate :
            first == null ? EndBlock.NoWitness : last == null ? EndBlock.NoFixture :
            GroundTransfer.PriorBookings(_world,last.Date,today.AddDays(1)) ? EndBlock.PriorBooking :
            group.Cash < GroundTransfer.FilingFee ? EndBlock.Funds : null;
        return new(owner,today,first,group.LeaderId,last?.Id,last?.Date,goal,guarantee,group.Cash,blocked);
    }

    private Guid PayEnd(OrganizationId owner, decimal cost, string category, string trust)
    {
        var group = GetOrganization(owner);
        if (group.Cash < cost) throw new InvalidOperationException("Insufficient funds for the heritage project.");
        var payment = _world.NextDeterministicGuid();
        _world.Organizations[owner] = group with { Cash = group.Cash - cost };
        _world.Transactions.Add(new(payment,_world.CurrentDate,-cost,owner.Value.ToString(),trust,category));
        return payment;
    }

    public GroundTransfer FileEnd(EndProposal reviewed)
    {
        if (reviewed.Block != null || reviewed != ReviewEnd(reviewed.Owner,reviewed.Goal,reviewed.Guarantee,reviewed.First?.Sector))
            throw new InvalidOperationException("Check the fixture, archive, delegate and budget again.");
        var plan = new GroundTransfer(reviewed.First!,reviewed.Delegate!.Value,reviewed.Goal,reviewed.Guarantee,
            reviewed.Farewell!.Value,reviewed.LastMatch!.Value,reviewed.Today,default,default);
        plan = plan with { Fee = PayEnd(reviewed.Owner,GroundTransfer.FilingFee,GroundTransfer.Filing,plan.Payee()) };
        var note = AddRestrictedHistory(GroundTransfer.FiledKind,plan.FilingText(),[reviewed.Owner],plan.FilingLinks());
        _world.Venues.Add(GroundTransfer.Wharf.Id,GroundTransfer.Wharf);
        return _world.OldEnd = plan with { Notice = note.Id };
    }

    private void MarkFarewell(Fixture fixture, HistoricalEvent result)
    {
        if (_world.OldEnd is not { FarewellRecord: null } plan || plan.Farewell != fixture.Id) return;
        var party = plan.ReturningParty(_world);
        var text = plan.FarewellText(party.Length);
        var record = AddRestrictedHistory(GroundTransfer.FarewellKind,text,[plan.First.Group],plan.FarewellLinks(result.Id,party));
        AddMemories(party,record,text,4,true);
        _world.OldEnd = plan with { FarewellRecord = record.Id };
    }

    private void SettleEnd(DateOnly day)
    {
        if (_world.OldEnd is not { Settlement: null } plan || day != plan.ClosedOn()) return;
        var owner = plan.First.Group;
        var group = GetOrganization(owner);
        var review = plan.Evaluate(_world,_world.IsDissolved(owner),group.Cash >= plan.Target());
        Guid? debit = review.Approved() ? PayEnd(owner,plan.Target(),plan.Category(),plan.Payee()) : null;
        var record = AddRestrictedHistory(GroundTransfer.ClosedKind,plan.ClosingText(review),[owner],plan.ClosingLinks(review,debit));
        _world.OldEnd = plan with { Settlement = new(review,day,debit,record.Id) };
    }

    public DateOnly? EndAnniversaryFor(OrganizationId owner)
    {
        var day = _world.CurrentDate;
        if (_world.OldEnd is not { Settlement: not null } plan || plan.First.Group != owner ||
            !IsPlayerControlled(owner) ||
            GetOrganization(owner).Cash < plan.EditionPrice(day) ||
            plan.Editions.Exists(e => e.On.Year == day.Year)) return null;
        return plan.Anniversary(day);
    }

    public EndAnniversary PublishEndAnniversary(OrganizationId owner, DateOnly today)
    {
        if (today != _world.CurrentDate || EndAnniversaryFor(owner) == null)
            throw new InvalidOperationException("The anniversary archive call is closed.");
        var plan = _world.OldEnd!;
        var debit = PayEnd(owner,plan.EditionPrice(today),GroundTransfer.Publication,plan.Payee());
        var note = RecordOrganizationEvent(GetOrganization(owner),GroundTransfer.AnniversaryKind,plan.EditionText(today),
            plan.EditionLinks(debit),[plan.First.Witness]);
        var edition = new EndAnniversary(today,debit,note.Id);
        plan.Editions.Add(edition);
        return edition;
    }
}

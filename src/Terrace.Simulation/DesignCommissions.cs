using Terrace.Core;

namespace Terrace.Simulation;

public enum ArtBlock { Form, Title, Hours, Unchanged, Closed }
public sealed record ArtPreview(ArtStudy? Study, ArtBlock? Block, int Available);

public sealed partial class CampaignSimulator
{
    /// <summary>A group posts one opportunity per real home match. Prefer an independent
    /// supporter before an insider and rotate eligible clients across the season.</summary>
    public ArtBrief? DesignOffer(bool compact, bool shared, ArtIssuer issuer = ArtIssuer.Group) =>
        FindArtBrief(compact,shared,null,issuer);

    /// <summary>Uncommitted design labour for the affiliated office or local publisher.
    /// A hold encumbers the year it was signed. Only a paid drawing consumes it permanently.
    /// The group itself has no annual allowance and still pays from its cash balance.</summary>
    public decimal ArtFunds(ArtIssuer issuer)
    {
        var career = ActiveCareer();
        var club = GetCharacter(career.CharacterId).ClubAffinity;
        return ArtBrief.PatronFor(_world,club,issuer) is { } patron ? ArtFunds(career,issuer,patron) : 0m;
    }

    private decimal ArtFunds(PersonalCareer career, ArtIssuer issuer, Guid patron)
    {
        decimal available = ArtBrief.AnnualLimit(issuer);
        if (career.DesignCommissions is not { } jobs) return available;
        int year = _world.CurrentDate.Year;
        for (int i = jobs.Count - 1; i >= 0; --i)
        {
            var job = jobs[i];
            if (job.Terms.Offered.Year < year) break;
            if (job.Terms.Issuer == issuer && job.Terms.Patron == patron &&
                (job.Open || job.Closure?.Result == ArtResult.Accepted)) available -= job.Terms.Budget;
        }
        return available;
    }

    /// <summary>Propose a motif for the furthest eligible fixture. A preview consumes
    /// neither money nor a place on the board. Only a signed proposal occupies the desk.</summary>
    public ArtBrief? DesignPitch(ArtMotif motif, bool compact, bool shared) => FindArtBrief(compact,shared,motif,ArtIssuer.Group);

    private ArtBrief? FindArtBrief(bool compact, bool shared, ArtMotif? pitch, ArtIssuer issuer)
    {
        if (!ArtBrief.Allows(issuer,compact,shared,pitch)) return null;
        var career = ActiveCareer();
        if (career.CurrentCommission != null) return null;
        var past = career.DesignCommissions ?? [];
        var club = GetCharacter(career.CharacterId).ClubAffinity;
        var date = _world.CurrentDate;
        var patron = ArtBrief.PatronFor(_world,club,issuer);
        if (issuer != ArtIssuer.Group && (patron == null || _world.ClubDissolved(club,date))) return null;
        var available = patron is { } key ? ArtFunds(career,issuer,key) : 0m;
        var answered = past.Select(c => c.Terms.Fixture).ToHashSet();
        int window = pitch.HasValue ? ArtBrief.PitchWindow : ArtBrief.Window;
        var fixtures = _world.Fixtures.Where(f => f.Result == null && f.HomeClubId == club &&
                f.Kind != FootballFixtureKind.NationalFriendly && !answered.Contains(f.Id) &&
                f.Date.DayNumber - date.DayNumber > ArtBrief.Lead && f.Date.DayNumber - date.DayNumber <= window)
            .OrderBy(f => f.Date).ThenBy(f => f.Id.Value);
        var game = pitch.HasValue ? fixtures.LastOrDefault() : fixtures.FirstOrDefault();
        if (game == null) return null;
        foreach (var group in _world.Organizations.Values.Where(g => g.ClubId == club && g.LeaderId != null &&
            g.LeaderId != career.CharacterId && !_world.IsDissolved(g.Id))
            .OrderBy(g => g.Members.TryGetValue(career.CharacterId,out var m) && WorldState.IsCurrentMember(m))
            .ThenBy(g => past.Count(c => c.Terms.Client == g.Id)).ThenBy(g => g.Id.Value))
        {
            var roster = MatchdayRoster(group);
            var reviewer = group.LeaderId!.Value;
            if (!roster.Contains(reviewer)) continue;
            var helper = shared ? roster.Where(id => id != reviewer && id != career.CharacterId &&
                    GetCharacter(id).Skills.Contains(CharacterSkill.CulturalWork)).Select(id => (CharacterId?)id).FirstOrDefault() : null;
            if (shared && helper == null) continue;
            var brief = new ArtBrief(group.Id,career.CharacterId,reviewer,helper,game.Id,date,game.Date.AddDays(-ArtBrief.Lead),
                compact,career.ArtistStanding) { Pitch = pitch, Issuer = issuer, Patron = patron };
            if (roster.Count >= brief.Crew && (issuer == ArtIssuer.Group
                ? group.Cash >= brief.Budget + brief.Materials : available >= brief.Budget)) return brief;
        }
        return null;
    }

    public ArtCommission AnswerDesignOffer(ArtBrief brief, bool accept)
    {
        var career = ActiveCareer();
        // Dismissing an unsent idea must never decline the client's actual notice.
        if (brief.Pitch.HasValue && !accept)
            throw new InvalidOperationException("Only a posted commission can be declined.");
        if (brief != FindArtBrief(brief.Compact,brief.Contributor.HasValue,brief.Pitch,brief.Issuer))
            throw new InvalidOperationException("The commission terms changed.");
        var client = GetOrganization(brief.Client);
        Guid? hold = accept ? _world.NextDeterministicGuid() : null;
        var record = AddPersonalHistory(accept ? ArtCommission.Signed : ArtCommission.Declined,
            $"{client.Name} · {brief.Width} × 2",brief.Links(hold));
        var job = new ArtCommission(brief,record.Id,hold,Array.Empty<ArtStudy>());
        if (hold is { } debit)
        {
            if (brief.Issuer == ArtIssuer.Group)
                _world.Organizations[client.Id] = client with { Cash = client.Cash-brief.Budget };
            _world.Transactions.Add(new(debit,brief.Offered,-brief.Budget,brief.FundingAccount,job.Account,ArtCommission.Held));
        }
        (career.DesignCommissions ??= []).Add(job);
        return job;
    }

    private bool ArtTeamAvailable(ArtBrief terms)
    {
        var group = GetOrganization(terms.Client);
        if (terms.Issuer != ArtIssuer.Group && _world.ClubDissolved(group.ClubId,_world.CurrentDate)) return false;
        var roster = MatchdayRoster(group);
        return !_world.IsDissolved(group.Id) && group.LeaderId == terms.Reviewer && roster.Contains(terms.Reviewer) &&
            (terms.Contributor is not { } helper || roster.Contains(helper)) && roster.Count >= terms.Crew;
    }

    public void KeepArtDraft(EventId brief, ArtCut cut)
    {
        var career = ActiveCareer();
        if (career.CurrentCommission is not { } job || job.Brief != brief || !cut.Valid())
            throw new InvalidOperationException("Choose a valid active brief and a named draft.");
        career.DesignCommissions![^1] = job with { Draft=cut };
    }

    public ArtPreview PreviewArtwork(ArtCut cut)
    {
        var today = _world.CurrentDate;
        int available = PersonalFreeHours(today);
        if (ActiveCareer().CurrentCommission is not { } job || job.Terms.Deadline < today || !ArtTeamAvailable(job.Terms))
            return new(null,ArtBlock.Closed,available);
        if (!cut.Valid()) return new(null,ArtBlock.Form,available);
        var b = job.Terms;
        var quote = EstimateStandDesign(b.Client,StandSurface.LowerId,cut.Layers(job.Brief,b.Contributor));
        if (!quote.IsValid) return new(null,ArtBlock.Form,available);
        int hours = job.Studies.Count == 0 ? b.Hours : 1;
        var previousArt = _world.Career!.DesignCommissions!.LastOrDefault(c =>
            c.Terms.Client == b.Client && c.Closure?.Drawing != null)?.Closure?.Drawing;
        var study = new ArtStudy(cut,today,hours,quote.Budget,quote.MinimumParticipants,quote.EstimatedQuality,
            cut.Verdict(b,quote.Budget,quote.MinimumParticipants,
                previousArt is { } id ? GetStandDesign(id).Revisions[0] : null));
        ArtBlock? block = _world.StandDesigns.Any(d => d.OwnerId == b.Client && string.Equals(d.Name,cut.Title,StringComparison.OrdinalIgnoreCase))
            ? ArtBlock.Title : job.Studies.LastOrDefault() is { } previous && (previous.Cut with { Title=cut.Title }) == cut
            ? ArtBlock.Unchanged : available < hours ? ArtBlock.Hours : null;
        return new(study,block,available);
    }

    public ArtCommission SubmitArtwork(EventId brief, ArtStudy reviewed, bool permitLocalUse)
    {
        var career = ActiveCareer();
        if (!permitLocalUse || career.CurrentCommission is not { } job || job.Brief != brief ||
            PreviewArtwork(reviewed.Cut) is not { Block:null, Study:{ } preview } || preview != reviewed)
            throw new InvalidOperationException("Review this edition, its time and permission first.");
        var terms = job.Terms;
        var record = AddPersonalHistory(ArtCommission.Reviewed,$"{Name(terms.Reviewer)} · {reviewed.Cut.Title}",
            reviewed.Links(job));
        job = job with { Draft = null, Studies = Array.AsReadOnly(job.Studies.Append(reviewed with { Review=record.Id }).ToArray()) };
        career.DesignCommissions![^1] = job;
        if (reviewed.Verdict == ArtVerdict.Approved)
        {
            // The client authorized only this validated deliverable. The author still has
            // no general permission to manage the group, spend its cash or order stock.
            var drawing = WriteStandDesign(terms.Client,null,reviewed.Cut.Title,StandSurface.LowerId,
                reviewed.Cut.Layers(brief,terms.Contributor),terms.Artist);
            return SettleArt(career,job,ArtResult.Accepted,drawing.Id);
        }
        return job.Studies.Count == 2 ? SettleArt(career,job,ArtResult.Rejected) : job;
    }

    public ArtCommission WithdrawArtwork(EventId brief)
    {
        var career = ActiveCareer();
        if (career.CurrentCommission is not { } job || job.Brief != brief)
            throw new InvalidOperationException("This commission is closed.");
        return SettleArt(career,job,ArtResult.Withdrawn);
    }

    private void AdvanceDesignDesk(PersonalCareer career, DateOnly on)
    {
        if (career.CurrentCommission is not { } job) return;
        if (on > job.Terms.Deadline) SettleArt(career,job,ArtResult.Late);
        else if (!ArtTeamAvailable(job.Terms)) SettleArt(career,job,ArtResult.ClientCancelled);
    }

    private ArtCommission SettleArt(PersonalCareer career, ArtCommission job, ArtResult result, StandDesignId? drawing = null)
    {
        var terms = job.Terms;
        var client = GetOrganization(terms.Client);
        var on = _world.CurrentDate;
        var payment = _world.NextDeterministicGuid();
        Guid? share = null;
        if (drawing.HasValue)
        {
            _world.Transactions.Add(new(payment,on,terms.ArtistPay,job.Account,terms.Artist.Value.ToString(),"Personal: "+ArtCommission.Fee));
            if (terms.Contributor is { } helper)
            {
                share = _world.NextDeterministicGuid();
                _world.Transactions.Add(new(share.Value,on,terms.ContributorPay,job.Account,helper.Value.ToString(),ArtCommission.Share));
            }
        }
        else
        {
            if (terms.Issuer == ArtIssuer.Group)
                _world.Organizations[client.Id] = client with { Cash = client.Cash + terms.Budget };
            _world.Transactions.Add(new(payment,on,terms.Budget,job.Account,terms.FundingAccount,ArtCommission.Returned));
        }
        var end = new ArtClosure(result,on,payment,share,drawing);
        var receipt = AddPersonalHistory(ArtCommission.Closed,$"{client.Name} · {terms.Width} × 2",end.Links(job));
        return career.DesignCommissions![^1] = job with { Draft = null, Closure = end with { Receipt = receipt.Id } };
    }
}

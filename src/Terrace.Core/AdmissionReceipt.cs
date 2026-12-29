namespace Terrace.Core;

/// <summary>Read the original visible record, including names used at the time.
/// Never query private ties, a later decision, or the group's current roster.</summary>
public sealed record AdmissionReceipt(AdmissionNote Kind, string Candidate, string? Group,
    string? Member = null, string? Fixture = null, int? Previous = null, int? Current = null)
{
    public static AdmissionReceipt? Read(string type, string text)
    {
        if (type is not ("CandidateAdmitted" or "CandidateDeclined" or "RecommendationRecorded"
            or "RecommendationDeclined" or "AdmissionRuleWaived") || !text.EndsWith('.')) return null;
        var body = text[..^1];
        switch (type)
        {
            case "CandidateAdmitted" when Split(body, " was admitted to ", out var person, out var admission):
                var bySponsor = Split(admission, " on the recommendation of ", out var club, out var member);
                var byMatch = Split(admission, " after standing with the group at ", out var side, out var match);
                var byLeader = Strip(admission, " with the admission rule set aside by the leader", out var team);
                if ((bySponsor ? 1 : 0) + (byMatch ? 1 : 0) + (byLeader ? 1 : 0) != 1) return null;
                if (bySponsor) return new(AdmissionNote.Sponsored, person, club, member);
                if (byMatch) return new(AdmissionNote.Trial, person, side, Fixture: match);
                return new(AdmissionNote.Exception, person, team);

            case "RecommendationRecorded" when Strip(body, " and answers for the bid", out var bid)
                && Split(bid, " recommended ", out var sponsor, out var request)
                && Split(request, " for membership of ", out var applicant, out var group):
                return new(AdmissionNote.Vouched, applicant, group, sponsor);

            case "RecommendationDeclined" when Strip(body, " and was not prepared to", out var answer)
                && Split(answer, " was asked to vouch for ", out var asked, out var candidate):
                return new(AdmissionNote.Unwilling, candidate, null, asked);

            case "CandidateDeclined" when Split(body, " declined ", out var movement, out var refusal):
                if (Strip(refusal, "'s bid for membership", out var rejected))
                    return new(AdmissionNote.Refused, rejected, movement);
                if (Strip(refusal, " had vouched for it", out var failed)
                    && Split(failed, "'s bid for membership, although ", out var declined, out var guarantor))
                    return new(AdmissionNote.Refused, declined, movement, guarantor);
                break;

            case "AdmissionRuleWaived" when Split(body, " set ", out var leader, out var notice)
                && Split(notice, "'s admission rule aside for ", out var organization, out var change)
                && Split(change, ", on the leader's own responsibility. Leadership confidence fell from ",
                    out var beneficiary, out var loss)
                && Split(loss, " to ", out var before, out var after)
                && int.TryParse(before, out var previous) && int.TryParse(after, out var current)
                && previous >= current && current >= 0:
                return new(AdmissionNote.Waived, beneficiary, organization, leader, Previous: previous, Current: current);
        }
        return null;
    }

    private static bool Split(string value, string marker, out string first, out string second)
    {
        var index = value.IndexOf(marker, StringComparison.Ordinal);
        first = second = string.Empty;
        if (index <= 0 || index != value.LastIndexOf(marker, StringComparison.Ordinal)) return false;
        first = value[..index];
        second = value[(index + marker.Length)..];
        return !string.IsNullOrWhiteSpace(first) && !string.IsNullOrWhiteSpace(second);
    }

    private static bool Strip(string value, string suffix, out string prefix)
    {
        prefix = value.EndsWith(suffix, StringComparison.Ordinal) ? value[..^suffix.Length] : string.Empty;
        return !string.IsNullOrWhiteSpace(prefix);
    }
}

public enum AdmissionNote { Vouched, Unwilling, Waived, Sponsored, Trial, Exception, Refused }

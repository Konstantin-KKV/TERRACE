using Terrace.Core;

namespace Terrace.Persistence.Tests;

public sealed class AdmissionReceiptTests
{
    [Theory]
    [InlineData("CandidateAdmitted", "was admitted to North Stand on the recommendation of Aïda", AdmissionNote.Sponsored)]
    [InlineData("CandidateAdmitted", "was admitted to North Stand with the admission rule set aside by the leader", AdmissionNote.Exception)]
    [InlineData("CandidateAdmitted", "was admitted to North Stand after standing with the group at Niš — Porto", AdmissionNote.Trial)]
    public void Admission_preserves_original_words_through_later_changes(string type, string decision, AdmissionNote kind)
    {
        var paper = AdmissionReceipt.Read(type, "D'Angelo " + decision + ".");
        Assert.NotNull(paper);
        Assert.Equal(kind, paper.Kind);
        Assert.Equal("D'Angelo", paper.Candidate);
        Assert.Equal("North Stand", paper.Group);
        Assert.Equal(kind == AdmissionNote.Sponsored ? "Aïda" : null, paper.Member);
        Assert.Equal(kind == AdmissionNote.Trial ? "Niš — Porto" : null, paper.Fixture);
    }

    [Fact]
    public void Refusal_does_not_invent_sponsor_or_expose_a_private_reason()
    {
        Assert.Equal(new AdmissionReceipt(AdmissionNote.Refused,"P.","G"),
            AdmissionReceipt.Read("CandidateDeclined","G declined P.'s bid for membership."));
        Assert.Equal(new AdmissionReceipt(AdmissionNote.Refused,"P.","G","M"),
            AdmissionReceipt.Read("CandidateDeclined","G declined P.'s bid for membership, although M had vouched for it."));
        Assert.Equal(new AdmissionReceipt(AdmissionNote.Unwilling,"P.",null,"M"),
            AdmissionReceipt.Read("RecommendationDeclined","M was asked to vouch for P. and was not prepared to."));
        Assert.Equal(new AdmissionReceipt(AdmissionNote.Vouched,"P.","G","M"),
            AdmissionReceipt.Read("RecommendationRecorded","M recommended P. for membership of G and answers for the bid."));
    }

    [Fact]
    public void Waiver_does_not_imply_acceptance()
    {
        const string rule = "Łukasz set G's admission rule aside for P., on the leader's own responsibility. Leadership confidence fell from 3 to 0.";
        Assert.Equal(new AdmissionReceipt(AdmissionNote.Waived,"P.","G","Łukasz",Previous:3,Current:0),
            AdmissionReceipt.Read("AdmissionRuleWaived",rule));
        Assert.Null(AdmissionReceipt.Read("AdmissionRuleWaived",rule.Replace("to 0","to 4")));
    }

    [Theory]
    [InlineData("Rumor", "A was admitted to G on the recommendation of B.")]
    [InlineData("CandidateAdmitted", "A was admitted to G.")]
    [InlineData("CandidateAdmitted", "A was admitted to G on the recommendation of B after standing with the group at X.")]
    [InlineData("CandidateAdmitted", "A was admitted to G on the recommendation of B")]
    [InlineData("RecommendationRecorded", "A recommended B recommended C for membership of G and answers for the bid.")]
    [InlineData("RecommendationDeclined", "Unavailable.")]
    [InlineData("CandidateDeclined", "G declined 's bid for membership.")]
    public void Unknown_or_ambiguous_stays_original(string type, string text) =>
        Assert.Null(AdmissionReceipt.Read(type,text));
}

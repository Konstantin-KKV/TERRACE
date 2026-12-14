using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

/// <summary>Directory membership alone does not establish a tie. Never index a different observer's evidence.</summary>
public readonly record struct ContactKnowledge(bool Public, bool Confirmed, bool Unverified)
{
    public bool Known => Public || Confirmed || Unverified;

    public static ContactKnowledge For(OrganizationId observer, RelationshipIcebergView dossier)
    {
        if (dossier.ObserverId != observer || dossier.SubjectId == observer) return default;
        return new ContactKnowledge(
            dossier.AboveSurface.Any(entry => entry.WordingKey is "shared-club" or "exchange"
                || entry.Basis is "Public partnership" or "Visible disagreement" or "Public meeting"),
            dossier.BelowSurface.Count > 0 || dossier.Claims.Any(claim => claim.Status == ClaimStatus.Confirmed),
            dossier.Claims.Any(claim => claim.Status != ClaimStatus.Confirmed));
    }
}

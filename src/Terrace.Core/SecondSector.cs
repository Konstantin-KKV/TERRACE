using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>The two pilot home surfaces, shared by the workshop and the receipt reader.</summary>
public sealed record StandSurface(string Id, int Rows, int Columns, int Capacity)
{
    public const string LowerId = "home-lower", CentreId = "home-centre";
    public static readonly StandSurface Lower = new(LowerId, 4, 12, 8);
    public static readonly StandSurface Centre = new(CentreId, 6, 16, 20);
    public static StandSurface? Find(string? id) => id switch { LowerId => Lower, CentreId => Centre, _ => null };
    public static StandSurface? Other(string? id) => id switch { LowerId => Centre, CentreId => Lower, _ => null };
}

/// <summary>One unscaled cut, repeated along a rail. Anchors are zero-based in the destination grid.
/// Only unused canvas margins are removed. A missing copy leaves its own space empty.</summary>
public sealed record SectorAssignment(StandDesignId DesignId, int Revision, string SectorId, int Row, int Column,
    int QuarterTurns, int Copies)
{
    public const int CopyLimit = 3;

    public IReadOnlyList<DesignElement>? Place(StandDesignRevision source, int? available = null)
    {
        if (StandSurface.Find(SectorId) is not { } target || source.Number != Revision ||
            QuarterTurns is < 0 or > 3 || Copies is < 1 or > CopyLimit ||
            Row < 0 || Row >= target.Rows || Column < 0 || Column >= target.Columns ||
            available < 0 || available > Copies) return null;
        var active = source.Layers.Where(l => !l.Hidden).ToArray();
        if (active.Length == 0) return null;
        int top = active.Min(l => l.Row), left = active.Min(l => l.Column);
        int height = active.Max(l => l.Row + l.Height) - top;
        int width = active.Max(l => l.Column + l.Width) - left;
        bool sideways = QuarterTurns % 2 == 1;
        int span = sideways ? height : width;
        if (Column + Copies * span > target.Columns || Row + (sideways ? width : height) > target.Rows) return null;
        var placed = new List<DesignElement>();
        for (int copy = 0; copy < (available ?? Copies); copy++)
        foreach (var layer in active)
        {
            int r = layer.Row - top, c = layer.Column - left;
            var (y, x) = QuarterTurns switch
            {
                1 => (c, height - r - layer.Height),
                2 => (height - r - layer.Height, width - c - layer.Width),
                3 => (width - c - layer.Width, r),
                _ => (r, c)
            };
            // A mirrored source has its rotation applied before reflection.
            placed.Add(layer with
            {
                Row = Row + y, Column = Column + span * copy + x,
                Width = sideways ? layer.Height : layer.Width, Height = sideways ? layer.Width : layer.Height,
                QuarterTurns = (layer.QuarterTurns + (layer.Mirrored ? -QuarterTurns : QuarterTurns) + 4) % 4
            });
        }
        return placed;
    }
}

public sealed record SectorDeployment(IReadOnlyList<CharacterId> Holders, EventId HistoryId);

/// <summary>Additional paid copies on the same match timeline as a priority solo display.
/// Each issue requires a whole crew. Unused stock remains tied to this order.</summary>
public sealed record SecondSectorPrint(SectorAssignment Assignment, DateOnly OrderedOn, DateOnly ReadyOn,
    decimal Cost, int HandsPerCopy, IReadOnlyList<Guid> ItemIds, Guid Payment, EventId Receipt, SectorDeployment? Deployment)
{
    public const string Category = "SecondSectorPrint", Ordered = "SecondSectorOrdered", Played = "SecondSectorPlayed";
    [JsonIgnore] public int Issued => (Deployment?.Holders.Count ?? 0) / HandsPerCopy;
    [JsonIgnore] public ChoreographyResult? Result => Deployment == null ? null : Issued == 0
        ? ChoreographyResult.NotDisplayed : Issued == Assignment.Copies ? ChoreographyResult.Complete : ChoreographyResult.Partial;

    // Untranslated immutable dispatch reference on the debit. Prices are historical,
    // so loading an old receipt never asks a newer catalog to reprice its artwork.
    [JsonIgnore] public string Dispatch => FormattableString.Invariant(
        $"{Assignment.DesignId.Value:N}@{Assignment.Revision}/{Assignment.SectorId}/{Assignment.Row},{Assignment.Column}/{Assignment.QuarterTurns}/{Assignment.Copies}/{HandsPerCopy}/{ReadyOn:yyyyMMdd}");

    public Guid[] ReceiptLinks(Choreography primary, StandDesignRevision revision) =>
        [primary.Id.Value, primary.OrganizationId.Value, primary.FixtureId.Value, primary.TransactionId,
         Assignment.DesignId.Value, revision.HistoryId.Value, Payment, ..ItemIds];

    public Guid[] ReportLinks(Choreography primary, EventId mainReport) =>
        [primary.Id.Value, primary.OrganizationId.Value, primary.FixtureId.Value, mainReport.Value, Receipt.Value,
         Assignment.DesignId.Value, ..ItemIds.Take(Issued), ..Deployment!.Holders.Select(c => c.Value)];
}

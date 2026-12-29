using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

public enum RunOption { Original, Economy, Reduced, Reserved, Centred, Quoted }

/// <summary>Visible positions on one layer. A fractional cloth seam is neither fully lifted nor absent.</summary>
public sealed record LayerLift(int Full, int Partial, int Missing)
{
    public int Visible => Full + Partial + Missing;
}

/// <summary>Read-only rehearsal. The match simulation decides the actual result on matchday.</summary>
public sealed record WorkshopRun(RunOption Option, int Rows, int Columns, IReadOnlyList<DesignElement> Layers,
    IReadOnlyList<string> Pattern, decimal Cost, int Hands, int Minimum, int PreparationDays, int Quality,
    bool Affordable, bool InTime, float Extent, IReadOnlyList<LayerLift> Lift, IReadOnlyList<float> Fractions,
    StandDesignId? DesignId = null, int? Revision = null, ChoreographyId? OrderId = null)
{
    public bool Complete => Extent >= 1;
    public int ProjectedQuality => Affordable && InTime ? ChoreographyCatalog.QualityAtAttendance(Quality,Hands,Minimum) : 0;
    public int Full => Lift.Sum(c => c.Full);
    public int Partial => Lift.Sum(c => c.Partial);
    public int Missing => Lift.Sum(c => c.Missing);

    /// <summary>Assess the current solo draft, compatible cheaper materials and an optional smaller run.
    /// No candidate creates or removes a layer. Only unlocked, visible layers can change.</summary>
    public static IReadOnlyList<WorkshopRun> Compare(CampaignSimulator simulation, Organization group, StandSector sector,
        IReadOnlyList<DesignElement> layers, IReadOnlySet<Guid> locked, int roster, int days)
    {
        if (layers.Count is < 1 or > StandDesignCatalog.MaximumLayers) return [];
        var source = layers.ToArray();
        var original = Quote(source);
        if (!original.IsValid) return [];
        int hands = Math.Clamp(roster,0,sector.Capacity);
        StandDesignEstimate Quote(DesignElement[] trial) => simulation.EstimateStandDesign(group.Id,sector.Id,trial);
        WorkshopRun Run(RunOption kind, DesignElement[] trial, StandDesignEstimate terms) =>
            Make(kind, sector.Rows, sector.Columns, trial, terms.Pattern, terms.Budget, hands,
                terms.MinimumParticipants,terms.PreparationDays,terms.EstimatedQuality,terms.Budget<=group.Cash,
                terms.PreparationDays<=days);
        var runs = new List<WorkshopRun> { Run(RunOption.Original,source,original) };
        var free = Enumerable.Range(0,source.Length).Where(i => !source[i].Hidden &&
            (source[i].LayerId is not Guid id || !locked.Contains(id))).ToArray();
        if (free.Length == 0) return runs;
        var economy = source.ToArray();
        foreach (var i in free)
        {
            var cut = source[i];
            var cheapest = StandDesignCatalog.MaterialsFor(cut.Kind).MinBy(m => StandDesignCatalog.Material(m).CostPerCell);
            if (StandDesignCatalog.Material(cheapest).CostPerCell < StandDesignCatalog.Material(cut.Material).CostPerCell)
                economy[i] = cut with { Material = cheapest };
        }
        var cheaper = Quote(economy);
        if (cheaper.IsValid && cheaper.Budget < original.Budget) runs.Add(Run(RunOption.Economy,economy,cheaper));
        if (hands == 0 || days < 1 || runs.Any(r => r.Complete)) return runs;

        // At most eight cuts, hence at most 255 subsets. Keep the original stock
        // whenever it fits. Recompute the full composition, since removing a top
        // cut can expose previously covered layers and increase holder demand.
        var top = StandDesignGeometry.Compose(sector.Rows,sector.Columns,source);
        (int Letters,int Positions,int Quality,int Unchanged,decimal Saving)? best = null;
        DesignElement[]? selected = null;
        StandDesignEstimate? chosen = null;
        for (int mask=1; mask<(1<<free.Length); mask++)
        {
            var trial = source.ToArray();
            for (int j=0; j<free.Length; j++)
                if ((mask & (1<<j))!=0) trial[free[j]] = source[free[j]] with { Hidden = true };
            if (trial.All(c => c.Hidden)) continue;
            var quote = Quote(trial);
            if (!quote.IsValid || quote.MinimumParticipants>hands || quote.PreparationDays>days) continue;
            if (quote.Budget>group.Cash)
            {
                foreach (var i in free) if (!trial[i].Hidden) trial[i]=economy[i];
                quote = Quote(trial);
                if (!quote.IsValid || quote.Budget>group.Cash || quote.MinimumParticipants>hands || quote.PreparationDays>days) continue;
            }
            int letters=0, positions=0;
            foreach (int i in top)
            {
                if (i<0 || trial[i].Hidden) continue;
                positions++;
                if (source[i].Kind == DesignElementKind.Text) letters++;
            }
            if (positions == 0) continue;
            int unchanged = free.Count(i => trial[i] == source[i]);
            var score = (letters,positions,quote.EstimatedQuality,unchanged,-quote.Budget);
            if (best.HasValue && score.CompareTo(best.Value)<=0) continue;
            best = score;
            selected = trial;
            chosen = quote;
        }
        if (selected != null && chosen != null) runs.Add(Run(RunOption.Reduced,selected,chosen));
        return runs;
    }

    /// <summary>Read the selected, still payable revision from the current quote. Never use the editor draft.</summary>
    public static WorkshopRun? Quoted(CampaignSimulator simulation, OrganizationId owner, FixtureId fixture,
        string layout, OrganizationId? partner = null)
    {
        if (simulation.ChoreographyFor(owner, fixture) != null ||
            !StandDesignCatalog.TryParseLayoutId(layout, out var design, out var revision)) return null;
        var quote = simulation.PreviewChoreographyOptions(owner, fixture, layout)
            .SingleOrDefault(p => p.Layout.Id == layout && p.PartnerId == partner);
        if (quote is not { UnavailableReason: null, Layout.Design: { } terms } ||
            terms.DesignId != design || terms.Revision != revision) return null;
        var saved = simulation.GetStandDesign(design).Revisions.Single(r => r.Number == revision);
        return Make(RunOption.Quoted, saved.Rows, saved.Columns, saved.Layers, quote.Layout.Pattern,
            quote.OrganizerCost + quote.PartnerCost, Math.Clamp(quote.ProjectedParticipants, 0, terms.Capacity),
            quote.Layout.MinimumParticipants, terms.PreparationDays, terms.EstimatedQuality, true, true)
            with { DesignId = design, Revision = revision };
    }

    /// <summary>Only the receipted, currently reserved lot authorizes a paid forecast.
    /// Preserve the contracted quantities, cost, crew and revision even when a newer print exists.</summary>
    public static WorkshopRun? Reserved(CampaignSimulator simulation, OrganizationId observer, FixtureId fixture)
    {
        if (simulation.PrintMaterialsFor(observer,fixture) is not { Custody: PrintCustody.Reserved } lot ||
            simulation.ChoreographyFor(observer,fixture) is not { Design: { } terms } order) return null;
        var option = simulation.PreviewChoreographyOptions(order.OrganizationId,fixture,order.LayoutId)
            .SingleOrDefault(p => p.Layout.Id==order.LayoutId && p.PartnerId==order.Partner?.OrganizationId);
        if (option == null) return null;
        var saved = simulation.GetStandDesign(lot.DesignId).Revisions.Single(r => r.Number==lot.Revision);
        return Make(RunOption.Reserved,saved.Rows,saved.Columns,saved.Layers,order.Pattern,
            order.Cost + (order.Partner?.Cost ?? 0),Math.Clamp(option.ProjectedParticipants,0,terms.Capacity),
            order.MinimumParticipants,terms.PreparationDays,terms.EstimatedQuality,true,true)
            with { DesignId=lot.DesignId, Revision=lot.Revision, OrderId=lot.OrderId };
    }

    private static WorkshopRun Make(RunOption option,int rows,int columns,IReadOnlyList<DesignElement> layers,
        IReadOnlyList<string> pattern,decimal cost,int hands,int minimum,int days,int quality,bool affordable,bool timely)
    {
        float extent = affordable && timely && minimum>0 ? Math.Clamp(hands/(float)minimum,0,1) : 0;
        var top = StandDesignGeometry.Compose(rows,columns,layers);
        var rollout = new StandDeployment(pattern,
            (r,c) => top[r,c] < 0 ? null : layers[top[r,c]].Material,
            (r,c) => top[r,c] < 0 ? null : layers[top[r,c]].Kind);
        var fractions = new float[rows*columns];
        var full = new int[layers.Count];
        var partial = new int[layers.Count];
        var missing = new int[layers.Count];
        for (int r=0; r<rows; r++)
        for (int c=0; c<columns; c++)
        {
            int i = top[r,c];
            if (i<0) continue;
            var raised = fractions[r*columns+c] = rollout.Fraction(r,c,extent);
            if (raised<=.0001f) missing[i]++;
            else if (raised>=.9999f) full[i]++;
            else partial[i]++;
        }
        var lift = Enumerable.Range(0,layers.Count).Select(i=>new LayerLift(full[i],partial[i],missing[i])).ToArray();
        return new WorkshopRun(option,rows,columns,Array.AsReadOnly(layers.ToArray()),Array.AsReadOnly(pattern.ToArray()),
            cost,hands,minimum,days,quality,affordable,timely,extent,Array.AsReadOnly(lift),Array.AsReadOnly(fractions));
    }
}

using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Private proof of the artist's choice. Only the credited plate, not
/// the sale, commission, royalties or witnesses, can appear in the directory.</summary>
public sealed record CoverListing(EventId Post, EventId Sale, DateOnly Since)
{
    public static PrintEntry? FirstSale(PersonalCareer career, Dispatch article) =>
        article.Post==null || article.Published==null || article.Reporter!=career.CharacterId ? null :
        career.Press?.Publication?.Find(row=>row.Fixture==article.Fixture &&
            row.Action is PrintAction.OpeningSale or PrintAction.LastSale &&
            row.Cover!=null && row.Royalty>0 && row.Sold>0);

    public static PublicCover? Credit(WorldState world, PersonalCareer career, Dispatch article, CoverListing choice)
    {
        if (article.Post?.Id!=choice.Post || choice.Since>world.CurrentDate ||
            FirstSale(career,article) is not {Cover:{ } joint} sale || sale.Id!=choice.Sale ||
            sale.Day>choice.Since || joint!=JointCover.Offer(world,career,article.Fixture) ||
            !world.History.Any(h=>h.Id==joint.Performance && h.Type=="ChoreographyOutcome" &&
                h.RestrictedTo==null && h.Date==article.Played)) return null;
        var design=world.StandDesigns.Single(d=>d.Id==joint.Design);
        return new(design.Id,design.Name,design.OwnerId,joint.Performance,article.Byline,joint.Partner,choice.Since);
    }
}

public sealed record PublicCover(StandDesignId Design, string Title, OrganizationId Client, EventId Performance,
    string Artist, CharacterId Partner, DateOnly Since);

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<CoverListing>? Portfolio {get;set;}
}

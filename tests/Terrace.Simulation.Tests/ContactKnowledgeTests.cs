using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class ContactKnowledgeTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(50)]
    [InlineData(200)]
    [InlineData(1000)]
    public void Directory_only_rows_and_other_observers_never_enter_a_known_network(int count)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var observer = new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000001"));
        var peer = new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002"));
        var tie = new CampaignSimulator(world).ViewIceberg(observer, peer);
        var known = Enumerable.Range(1, count).Select(i => tie with
        {
            SubjectId = new OrganizationId(new Guid(i, 0, 0, new byte[8])), SubjectName = $"Terrace {i}"
        });
        var directory = tie with { SubjectName = "Unrelated group", AboveSurface = [new IcebergEntry("Public identity", "Public", null)] };
        var other = tie with { SubjectName = "Private lead", ObserverId = peer, SubjectId = new OrganizationId(Guid.NewGuid()) };
        var contacts = known.Append(directory).Append(other).Where(row => ContactKnowledge.For(observer, row).Known).ToList();
        Assert.Equal(count, contacts.Count);
        Assert.All(contacts, item => Assert.Equal(new ContactKnowledge(true, false, false), ContactKnowledge.For(observer, item)));
        Assert.DoesNotContain(contacts, item => item.SubjectName is "Unrelated group" or "Private lead");
    }
}

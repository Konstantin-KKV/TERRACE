using System;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

[GlobalClass]
public partial class MainScene : Control
{
    public override void _Ready()
    {
        var world = new WorldState(new DateOnly(2026, 7, 1), 2026);
        var club = new FootballClub(ClubId.New(), "Red Stars", "Moscow");
        world.Clubs[club.Id] = club;
        var organization = new Organization(OrganizationId.New(), "North Stand Collective", club.Id, 1000m, GovernanceKind.Democratic);
        world.Organizations[organization.Id] = organization;

        var label = new Label
        {
            Text = $"TERRACE\n{world.CurrentDate:yyyy-MM-dd}\n{organization.Name}\nFictional pilot organization",
            Position = new Vector2(64, 48)
        };
        label.AddThemeFontSizeOverride("font_size", 32);
        AddChild(label);

        new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 7, 8));
        GD.Print($"TERRACE client headless verification: {world.CurrentDate:yyyy-MM-dd}");
    }
}

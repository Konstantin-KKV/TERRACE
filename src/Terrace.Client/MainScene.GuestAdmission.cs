using Godot;
using Terrace.Core;

public partial class MainScene
{
    private void GuestPlaces(VBoxContainer paper, Fixture fixture, OrganizationId? group = null)
    {
        if (_simulator.GuestTickets(fixture.Id, group) is not { } pool) return;
        var line = BiographyText($"Guest allocation · {pool.Remaining} of {pool.Capacity} open",
            $"Гостевая квота · свободно {pool.Remaining} из {pool.Capacity}");
        if (fixture.Result != null)
            line = BiographyText($"Guest allocation · {pool.Claimed} of {pool.Capacity} issued",
                $"Гостевая квота · выдано {pool.Claimed} из {pool.Capacity}");
        if (!group.HasValue && pool.Personal)
            line += BiographyText(" · your ticket issued", " · ваш билет оформлен");
        else if (pool.Returned > 0) line += BiographyText(" · group places returned", " · места группы возвращены");
        else if (pool.Allocated > 0)
        {
            line += BiographyText($" · group holds {pool.Allocated}", $" · у группы {pool.Allocated}");
            if (pool.Waiting > 0) line += fixture.Result == null
                ? BiographyText($" · waiting {pool.Waiting}", $" · в очереди {pool.Waiting}")
                : BiographyText($" · unfilled {pool.Waiting}", $" · не получили {pool.Waiting}");
        }
        else if (pool.Protected > 0)
            line += BiographyText($" · 1 for individuals until {OverviewDate(pool.Release)}",
                $" · одно место для личной покупки до {OverviewDate(pool.Release)}");
        else if (group.HasValue && pool.Remaining > 0)
            line += BiographyText(" · entry included", " · вход включён");
        OverviewLabel(paper, line, 17, pool.OpenTo(group) == 0 && pool.Allocated == 0 && !pool.Personal ? Burgundy : Ink)
            .Name = group.HasValue ? "guest-group-places" : "guest-individual-places";
    }
}

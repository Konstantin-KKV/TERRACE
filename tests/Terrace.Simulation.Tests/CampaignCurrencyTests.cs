using System.Globalization;
using Terrace.Application;
using Terrace.Core;

namespace Terrace.Simulation.Tests;

public class CampaignCurrencyTests
{
    [Theory]
    [InlineData("17.35", "17.35", "17,35")]
    [InlineData("-17.355", "-17.36", "-17,36")]
    [InlineData("99.995", "100", "100")]
    [InlineData("0.001", "0.001", "0,001")]
    [InlineData("-0.001", "-0.001", "-0,001")]
    [InlineData("0", "0", "0")]
    public void A_display_unit_does_not_convert_the_amount(string raw, string en, string ru)
    {
        var value = decimal.Parse(raw, CultureInfo.InvariantCulture);
        Assert.Equal(en + "\u00a0CU", CampaignCurrency.Format(value, CultureInfo.InvariantCulture, false));
        Assert.Equal(ru + "\u00a0ед.", CampaignCurrency.Format(value, CultureInfo.GetCultureInfo("ru-RU"), true));
    }

    [Fact]
    public void Receipt_precision_and_reader_language_never_post_or_move_cash()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var ledger = world.Transactions.ToArray();
        var pocket = world.PersonalBalance(group.LeaderId!.Value);
        Assert.Equal("1,000.00\u00a0CU", CampaignCurrency.Format(group.Cash, CultureInfo.InvariantCulture, false, true));
        Assert.Equal("1000\u00a0ед.", CampaignCurrency.Format(group.Cash, CultureInfo.GetCultureInfo("ru-RU"), true));
        Assert.Equal(1000m, world.Organizations[group.Id].Cash);
        Assert.Equal(pocket, world.PersonalBalance(group.LeaderId.Value));
        Assert.Equal(ledger, world.Transactions.ToArray());
    }
}

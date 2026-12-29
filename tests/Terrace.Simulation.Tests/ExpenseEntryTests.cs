using Terrace.Application;

namespace Terrace.Simulation.Tests;

public class ExpenseEntryTests
{
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("0")]
    [InlineData("-0.01")]
    [InlineData("17.")]
    [InlineData("17,356")]
    [InlineData("17.350")]
    [InlineData("25/2")]
    [InlineData("40+20")]
    [InlineData("6*8")]
    [InlineData("1e2")]
    [InlineData("100+0")]
    [InlineData("1,2.3")]
    [InlineData("1 000")]
    [InlineData("99\0")]
    [InlineData("10000000000000000.01")]
    [InlineData("79228162514264337593543950335")]
    public void Invalid_draft_cannot_fall_back_to_the_control(string text)
    {
        Assert.Null(ExpenseEntry.Amount(text, 100));
    }

    [Theory]
    [InlineData("17,35", 1735)]
    [InlineData(" 17.35 ", 1735)]
    [InlineData(",01", 1)]
    [InlineData("0018", 1800)]
    [InlineData("123.5", 12350)]
    public void Typed_amount_is_exact_even_before_focus_leaves(string text, int minor)
    {
        Assert.Equal(minor / 100m, ExpenseEntry.Amount(text, 100));
    }

    [Fact]
    public void Arrows_are_available_without_a_text_draft()
    {
        Assert.Equal(27.35m, ExpenseEntry.Amount(null, 17.35d + 10d));
        foreach (var amount in new[] { 0d, -5d, .001, 12.345, double.NaN, double.PositiveInfinity, double.MaxValue })
            Assert.Null(ExpenseEntry.Amount(null, amount));
    }
}

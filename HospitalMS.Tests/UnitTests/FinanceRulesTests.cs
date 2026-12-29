using HospitalMS.Business.Services;

namespace HospitalMS.Tests.UnitTests;

public sealed class FinanceRulesTests
{
    [Fact]
    public void Shares_AlwaysAddUpToTheTotal_AndAreThePrices_WithoutDiscountAndTax()
    {
        var random = new Random(7);
        for (var i = 0; i < 2000; i++)
        {
            var lines = Enumerable.Range(0, random.Next(1, 9)).Select(_ => (Id: Guid.NewGuid(), Price: random.Next(0, 100_000) / 100m)).ToList();
            var total = random.Next(0, 1_000_000) / 100m;
            var shares = FinanceRules.Shares(lines, total);
            Assert.Equal(total, shares.Values.Sum());
            Assert.All(shares.Values, s => Assert.True(s >= 0 && s == Math.Round(s, 2)));
            var plain = FinanceRules.Shares(lines, lines.Sum(l => l.Price));
            Assert.All(lines, l => Assert.Equal(l.Price, plain[l.Id]));
        }
        Assert.Empty(FinanceRules.Shares([], 0));
    }

    [Theory]
    [InlineData(-3, 0)]
    [InlineData(30, 0)]
    [InlineData(31, 1)]
    [InlineData(60, 1)]
    [InlineData(61, 2)]
    [InlineData(5000, 2)]
    public void Debts_FallIntoOneAgeGroup(int days, int group) => Assert.Equal(group, FinancialReportService.AgeGroup([30, 60], days));

    [Theory]
    [InlineData(true, 30, 60, 90)]
    [InlineData(true, 1)]
    [InlineData(false)]
    [InlineData(false, 0, 30)]
    [InlineData(false, 60, 30)]
    [InlineData(false, 30, 30)]
    [InlineData(false, 1, 2, 3, 4, 5, 6, 7)]
    public void AgeGroups_GoUp(bool valid, params int[] days) => Assert.Equal(valid, FinanceRules.AreDays(days));
}

using Mc3000Recharged.App.Charts;

namespace Mc3000Recharged.App.Tests;

public sealed class ValueSeriesTests
{
    #region Public Methods

    [Fact]
    public void Summarize_ManyValues_MatchesSimpleCalculation()
    {
        // More than one chunk, and not a multiple of any block size.
        var random = new Random(1);
        var values = Enumerable.Range(0, 10_007).Select(_ => (float)random.Next(1000)).ToArray();
        var series = new ValueSeries();
        Array.ForEach(values, series.Add);

        foreach (var (first, last) in new[] { (0, 10_006), (0, 0), (1, 2), (3, 4099), (4095, 4096), (5000, 10_006), (10_006, 10_006) })
        {
            var expected = values[first..(last + 1)];

            var block = series.Summarize(first, last);

            block.Count.Should().Be(expected.Length);
            block.Lowest.Should().Be(expected.Min());
            block.Highest.Should().Be(expected.Max());
            block.Mean.Should().BeApproximately(expected.Average(), 0.01f);
            block.First.Should().Be(expected[0]);
            block.Last.Should().Be(expected[^1]);
            block.IsLowestFirst.Should().Be(Array.IndexOf(expected, expected.Min()) <= Array.IndexOf(expected, expected.Max()));
        }
    }

    [Fact]
    public void Summarize_MissingValues_AreLeftOut()
    {
        var series = new ValueSeries();
        Array.ForEach([float.NaN, 3, float.NaN, 5, 4, float.NaN], series.Add);

        var all = series.Summarize(0, 5);
        var middle = series.Summarize(1, 4);
        var missing = series.Summarize(2, 2);

        all.Should().Be(new ValueBlock(3, 3, 5, 4, 3, 4, IsLowestFirst: true, StartsWithGap: true, EndsWithGap: true));
        middle.Should().Be(all with { StartsWithGap = false, EndsWithGap = false });
        missing.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void HasOnly_Block_IsTrueForEqualValuesOnly()
    {
        var series = new ValueSeries();
        Array.ForEach([2, 2, 2, 2, 2, 3, 2, float.NaN], series.Add);

        series.HasOnly(2, 2, 0).Should().BeTrue();
        series.HasOnly(3, 2, 0).Should().BeFalse();
        series.HasOnly(2, 1, 2).Should().BeFalse();
        series.HasOnly(2, 1, 3).Should().BeFalse();
        series.HasOnly(2, 3, 1).Should().BeFalse();
    }

    #endregion
}

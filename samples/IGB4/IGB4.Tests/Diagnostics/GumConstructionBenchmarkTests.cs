using IGB4.Diagnostics;
using Shouldly;

namespace IGB4.Tests.Diagnostics;

public class GumConstructionBenchmarkTests
{
    [Fact]
    public void IsRequested_DesktopArgOrWebQuery_True()
    {
        GumConstructionBenchmark.IsRequested("--diag=gumctor").ShouldBeTrue();
        GumConstructionBenchmark.IsRequested("?frames=10&diag=gumctor").ShouldBeTrue();
        GumConstructionBenchmark.IsRequested("?diag=perf").ShouldBeFalse();
        GumConstructionBenchmark.IsRequested(null).ShouldBeFalse();
    }

    [Fact]
    public void Summarize_UnsortedSamples_ReportsMedianMeanMinMax()
    {
        double[] samples = { 4, 1, 3, 2 };

        var stats = GumConstructionBenchmark.Summarize(samples);

        // Even count: median is the mean of the two middle values.
        stats.Median.ShouldBe(2.5);
        stats.Mean.ShouldBe(2.5);
        stats.Min.ShouldBe(1);
        stats.Max.ShouldBe(4);
    }
}

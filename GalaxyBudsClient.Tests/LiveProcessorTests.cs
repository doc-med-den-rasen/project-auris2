using FluentAssertions;
using GalaxyBudsClient.Model.Auris.Live;

namespace GalaxyBudsClient.Tests;

[TestFixture]
public class LiveProcessorTests
{
    private static float[] Run(LiveProcessor p, Func<int, float> signal, double seconds, int block = 480)
    {
        var input = new float[(int)(seconds * LiveProcessor.SampleRate)];
        for (var i = 0; i < input.Length; i++) input[i] = signal(i);
        var output = new float[input.Length];
        for (var i = 0; i < input.Length; i += block)
        {
            var n = Math.Min(block, input.Length - i);
            p.Process(input.AsSpan(i, n), output.AsSpan(i, n));
        }
        return output;
    }

    private static float Sine(int i, float amplitude, float f = 1000) =>
        amplitude * MathF.Sin(2 * MathF.PI * f * i / LiveProcessor.SampleRate);

    private static double RmsDb(float[] x, double from) =>
        20 * Math.Log10(Math.Sqrt(x.Skip((int)(from * LiveProcessor.SampleRate)).Average(v => (double)v * v)));

    [TestCase(-1)]
    [TestCase(-6)]
    [TestCase(-24)]
    public void Output_NeverExceedsCeiling(int ceiling)
    {
        var random = new Random(1);
        var p = new LiveProcessor { GainDb = 30, CeilingDb = ceiling };
        // Quiet noise with full scale clatter, clipping bursts and invalid samples
        var y = Run(p, i => i % 9600 < 40 ? (random.Next(2) * 2 - 1) : i % 50000 == 0 ? float.NaN
            : (float)(random.NextDouble() - 0.5) * 0.02f, 5);

        y.Should().OnlyContain(v => float.IsFinite(v));
        y.Max(Math.Abs).Should().BeLessThanOrEqualTo(MathF.Pow(10, ceiling / 20f) * 1.0001f);
    }

    [Test]
    public void Limiter_WorksWithoutHardClipping()
    {
        // The look-ahead gain alone must catch the peak: neighbouring samples may not sit flat at the ceiling.
        var p = new LiveProcessor { GainDb = 30, CeilingDb = -6 };
        var y = Run(p, i => i < 96000 ? Sine(i, 0.003f) : Sine(i, 0.9f), 3);
        var c = MathF.Pow(10, -6 / 20f);
        var flat = 0;
        for (var i = 1; i < y.Length; i++)
            if (Math.Abs(y[i]) >= c * 0.99999f && Math.Abs(y[i - 1]) >= c * 0.99999f) flat++;
        flat.Should().BeLessThan(5);
    }

    [Test]
    public void QuietSpeechLevel_IsAmplifiedByGain()
    {
        var signal = (int i) => i / 24000 % 2 == 0 ? Sine(i, 0.003f) : 0f; // bursts, so not background
        var low = RmsDb(Run(new LiveProcessor { GainDb = 0 }, signal, 6), 2);
        var high = RmsDb(Run(new LiveProcessor { GainDb = 20 }, signal, 6), 2);
        (high - low).Should().BeApproximately(20, 1);
    }

    [Test]
    public void Muted_IsSilentAndFadesIn()
    {
        var p = new LiveProcessor { GainDb = 20, Muted = true };
        Run(p, i => Sine(i, 0.1f), 1).Should().OnlyContain(v => v == 0);
        p.Muted = false;
        var y = Run(p, i => Sine(i, 0.1f), 2);
        y.Take(2400).Max(Math.Abs).Should().BeLessThan(y.Skip(60000).Max(Math.Abs) * 0.2f);
    }

    [Test]
    public void Settings_AreClamped()
    {
        var p = new LiveProcessor { GainDb = 90, CeilingDb = 12 };
        p.GainDb.Should().Be(LiveProcessor.MaximumGainDb);
        p.CeilingDb.Should().Be(LiveProcessor.MaximumCeilingDb);
        p.GainDb = float.NaN;
        p.GainDb.Should().Be(0);
    }
}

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

    // 300 ms syllables with 200 ms pauses over faint noise
    private static Func<int, float> Speech(float rmsDb)
    {
        var random = new Random(3);
        var amplitude = MathF.Pow(10, rmsDb / 20) * MathF.Sqrt(2);
        return i => (i % 24000 < 14400 ? Sine(i, amplitude) : 0) + (float)(random.NextDouble() - 0.5) * amplitude * 0.02f;
    }

    private static double SpeechOutputDb(float[] x)
    {
        // Last three seconds, middle of each syllable
        var part = x.Select((v, i) => (v, i)).Where(t => t.i > x.Length - 144000 && t.i % 24000 is > 4800 and < 12000);
        return 20 * Math.Log10(Math.Sqrt(part.Average(t => (double)t.v * t.v)));
    }

    [Test]
    public void Output_NeverReachesFullScale()
    {
        var random = new Random(1);
        var p = new LiveProcessor { Loudness = 1 };
        // Quiet noise with full scale clatter and invalid samples
        var y = Run(p, i => i % 9600 < 40 ? random.Next(2) * 2 - 1 : i % 50000 == 0 ? float.NaN
            : (float)(random.NextDouble() - 0.5) * 0.02f, 5);

        y.Should().OnlyContain(v => float.IsFinite(v));
        y.Max(Math.Abs).Should().BeLessThan(1);
    }

    [TestCase(-55f)]
    [TestCase(-45f)]
    [TestCase(-28f)]
    public void EveryPartOfTheSlider_IsClearlyAudible(float speech)
    {
        // The whole slider must work for a distant, a normal and a close speaker.
        var levels = new[] { 0.25f, 0.5f, 0.75f, 1f }
            .Select(l => SpeechOutputDb(Run(new LiveProcessor { Loudness = l }, Speech(speech), 12))).ToArray();
        TestContext.Out.WriteLine(string.Join(" ", levels.Select(l => l.ToString("F1"))));
        for (var i = 1; i < levels.Length; i++)
            (levels[i] - levels[i - 1]).Should().BeGreaterThan(4.5);
    }

    [Test]
    public void DistantAndCloseSpeech_ReachSimilarLoudness()
    {
        var far = SpeechOutputDb(Run(new LiveProcessor { Loudness = 0.8f }, Speech(-55), 12));
        var near = SpeechOutputDb(Run(new LiveProcessor { Loudness = 0.8f }, Speech(-28), 12));
        far.Should().BeApproximately(near, 4);
    }

    [Test]
    public void Silence_StaysSilent()
        => Run(new LiveProcessor { Loudness = 1 }, _ => 0, 5).Max(Math.Abs).Should().BeLessThan(0.001f);

    [Test]
    public void Muted_IsSilentAndFadesIn()
    {
        var p = new LiveProcessor { Loudness = 0.5f, Muted = true };
        Run(p, i => Sine(i, 0.1f), 1).Should().OnlyContain(v => v == 0);
        p.Muted = false;
        var y = Run(p, i => Sine(i, 0.1f), 2);
        y.Take(2400).Max(Math.Abs).Should().BeLessThan(y.Skip(60000).Max(Math.Abs) * 0.2f);
    }

    [Test]
    public void Loudness_IsClamped()
    {
        new LiveProcessor { Loudness = 9 }.Loudness.Should().Be(1);
        new LiveProcessor { Loudness = float.NaN }.Loudness.Should().Be(0);
    }
}

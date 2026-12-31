using System;
using System.Threading;

namespace GalaxyBudsClient.Model.Auris.Live;

/// <summary>
/// Speech amplifier for mono 48 kHz float audio. High pass, speech emphasis, gentle reduction of
/// steady background in pauses, amplification with compression, and a look-ahead peak limiter.
/// The output never exceeds <see cref="CeilingDb"/>. Does not allocate while processing.
/// </summary>
public sealed class LiveProcessor
{
    public const int SampleRate = 48000;
    public const int LookAhead = 96; // 2 ms
    public const int MaximumGainDb = 30;
    public const int MaximumCeilingDb = -1;
    public const int MinimumCeilingDb = -24;

    private const float MaximumPauseReductionDb = 8;
    private const float CompressorHeadroomDb = 12;
    private const float CompressorSlope = 1 - 1 / 3f;
    private const int ControlInterval = 48; // 1 ms

    private volatile float _gainDb;
    private volatile float _ceilingDb = -6;
    private volatile bool _reduceBackground = true;
    private volatile bool _muted;
    private volatile float _inputDb = -90, _outputDb = -90;

    private Biquad _highPass = Biquad.HighPass(120, 0.707);
    private Biquad _presence = Biquad.Peak(3000, 0.8, 4);

    private float _envelope, _floorDb = -50, _target, _gain, _master;
    private double _energy;
    private int _controlCount;

    // Limiter: delayed audio, sliding minimum of the needed gain, then a moving average.
    private readonly float[] _delay = new float[LookAhead];
    private readonly float[] _smooth = new float[LookAhead];
    private readonly float[] _dequeValue = new float[LookAhead + 1];
    private readonly long[] _dequeTime = new long[LookAhead + 1];
    private int _head, _count, _position;
    private double _smoothSum = LookAhead;
    private float _held = 1;
    private long _time;

    public LiveProcessor() => Array.Fill(_smooth, 1f);

    /// <summary>Amplification of quiet sound in dB.</summary>
    public float GainDb
    {
        get => _gainDb;
        set => _gainDb = Math.Clamp(float.IsFinite(value) ? value : 0, 0, MaximumGainDb);
    }

    /// <summary>Upper limit of every output sample in dBFS.</summary>
    public float CeilingDb
    {
        get => _ceilingDb;
        set => _ceilingDb = Math.Clamp(float.IsFinite(value) ? value : MinimumCeilingDb, MinimumCeilingDb, MaximumCeilingDb);
    }

    public bool ReduceBackground { get => _reduceBackground; set => _reduceBackground = value; }

    /// <summary>Muted output fades back in over one second after unmuting.</summary>
    public bool Muted { get => _muted; set => _muted = value; }

    public float InputDb => _inputDb;
    public float OutputDb => _outputDb;

    public void Process(ReadOnlySpan<float> input, Span<float> output)
    {
        if (output.Length < input.Length)
            throw new ArgumentException("Output is shorter than input", nameof(output));

        var ceiling = FromDb(_ceilingDb);
        double inSum = 0, outSum = 0;

        for (var i = 0; i < input.Length; i++)
        {
            var x = float.IsFinite(input[i]) ? Math.Clamp(input[i], -1f, 1f) : 0f;
            inSum += x * x;

            var y = _presence.Next(_highPass.Next(x));
            _energy += y * y;
            if (++_controlCount == ControlInterval)
            {
                UpdateGain((float)(_energy / ControlInterval));
                _energy = 0;
                _controlCount = 0;
            }

            _gain += (_target - _gain) * 0.01f;
            _master = _muted ? 0 : Math.Min(1, _master + 1f / SampleRate);

            var z = Math.Clamp(Limit(y * _gain * _master, ceiling), -ceiling, ceiling);
            if (_muted)
                z = 0;
            output[i] = z;
            outSum += z * z;
        }

        if (input.Length == 0)
            return;
        _inputDb = ToDb(Math.Sqrt(inSum / input.Length));
        _outputDb = ToDb(Math.Sqrt(outSum / input.Length));
    }

    private void UpdateGain(float power)
    {
        _envelope += (power - _envelope) * (power > _envelope ? 0.2f : 0.007f);
        var level = ToDb(Math.Sqrt(_envelope));

        // Follows pauses within a fraction of a second and rises slowly, so speech does not count as background.
        _floorDb = level < _floorDb ? _floorDb + (level - _floorDb) * 0.02f : Math.Min(_floorDb + 0.002f, -25);

        var gain = _gainDb;
        var over = level + gain - (_ceilingDb - CompressorHeadroomDb);
        if (over > 0)
            gain -= over * CompressorSlope;
        if (_reduceBackground)
            gain -= MaximumPauseReductionDb * (1 - Math.Clamp((level - _floorDb - 3) / 9, 0, 1));
        _target = FromDb(gain);
    }

    private float Limit(float x, float ceiling)
    {
        var magnitude = Math.Abs(x);
        var need = magnitude > ceiling ? ceiling / magnitude : 1f;

        while (_count > 0 && _dequeValue[(_head + _count - 1) % _dequeValue.Length] >= need)
            _count--;
        if (_count > 0 && _dequeTime[_head] <= _time - LookAhead - 1)
        {
            _head = (_head + 1) % _dequeValue.Length;
            _count--;
        }
        var tail = (_head + _count) % _dequeValue.Length;
        _dequeValue[tail] = need;
        _dequeTime[tail] = _time++;
        _count++;

        _held = Math.Min(_dequeValue[_head], _held + (1 - _held) * 0.0003f); // about 70 ms release
        _smoothSum += _held - _smooth[_position];
        _smooth[_position] = _held;

        var delayed = _delay[_position];
        _delay[_position] = x;
        _position = (_position + 1) % LookAhead;
        return delayed * (float)(_smoothSum / LookAhead);
    }

    private static float FromDb(float db) => MathF.Pow(10, db / 20);
    private static float ToDb(double value) => value < 3e-5 ? -90 : (float)(20 * Math.Log10(value));

    private struct Biquad
    {
        private double _b0, _b1, _b2, _a1, _a2, _z1, _z2;

        public static Biquad HighPass(double f, double q)
        {
            var (cos, alpha) = Parameters(f, q);
            return Create((1 + cos) / 2, -(1 + cos), (1 + cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
        }

        public static Biquad Peak(double f, double q, double db)
        {
            var (cos, alpha) = Parameters(f, q);
            var a = Math.Pow(10, db / 40);
            return Create(1 + alpha * a, -2 * cos, 1 - alpha * a, 1 + alpha / a, -2 * cos, 1 - alpha / a);
        }

        private static (double Cos, double Alpha) Parameters(double f, double q)
        {
            var w = 2 * Math.PI * f / SampleRate;
            return (Math.Cos(w), Math.Sin(w) / (2 * q));
        }

        private static Biquad Create(double b0, double b1, double b2, double a0, double a1, double a2) => new()
        {
            _b0 = b0 / a0, _b1 = b1 / a0, _b2 = b2 / a0, _a1 = a1 / a0, _a2 = a2 / a0
        };

        public float Next(float x)
        {
            var y = _b0 * x + _z1;
            _z1 = _b1 * x - _a1 * y + _z2 + 1e-20;
            _z2 = _b2 * x - _a2 * y;
            return (float)y;
        }
    }
}

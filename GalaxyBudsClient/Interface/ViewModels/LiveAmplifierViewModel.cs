using System;
using System.ComponentModel;
using Avalonia.Threading;
using GalaxyBudsClient.Model.Auris.Live;

namespace GalaxyBudsClient.Interface.ViewModels;

/// <summary>One loudness slider: 0 is off, everything above amplifies through the phone.</summary>
public partial class LiveAmplifierViewModel : ViewModelBase
{
    private const string IdleText = "Aus. Das Handy ist das Mikrofon, lege es nah an die sprechende Person.";

    [Reactive] private int _loudness;
    [Reactive] private string _loudnessText = "Aus";
    [Reactive] private string _statusText = IdleText;

    private readonly ILiveAmplifierBackend _backend;
    private LiveProcessor _processor = new();
    private readonly DispatcherTimer _meter = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private bool _active;

    private static LiveAmplifierViewModel? _instance;

    /// <summary>Shared, so a recreated page keeps control of running audio.</summary>
    public static LiveAmplifierViewModel? Create() =>
        _instance ??= LiveAmplifier.Backend is { } backend ? new LiveAmplifierViewModel(backend) : null;

    public LiveAmplifierViewModel(ILiveAmplifierBackend backend)
    {
        _backend = backend;
        LiveAmplifier.Stopped += (processor, reason) => Dispatcher.UIThread.Post(() =>
        {
            // A late report of the previous run must not switch off the current one.
            if (_active && ReferenceEquals(processor, _processor))
                OnStopped(reason);
        });
        _meter.Tick += (_, _) => UpdateStatus();
        PropertyChanged += OnPropertyChanged;
    }

    /// <summary>The first half of the slider already reaches full media volume.</summary>
    public static float MediaVolumeFor(int loudness) => Math.Clamp(0.4f + 0.012f * loudness, 0, 1);

    private async void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(Loudness))
            return;

        LoudnessText = Loudness == 0 ? "Aus" : $"{Loudness} %";
        _processor.Loudness = Loudness / 100f;

        if (Loudness == 0)
        {
            if (!_active)
                return;
            _backend.Stop();
            OnStopped(null);
        }
        else if (_active)
        {
            _backend.SetMediaVolume(MediaVolumeFor(Loudness));
        }
        else
        {
            _active = true;
            _processor = new LiveProcessor { Loudness = Loudness / 100f };
            StatusText = "Startet …";
            var error = await _backend.StartAsync(_processor);
            if (error != null)
            {
                OnStopped(error);
            }
            else if (_active)
            {
                _backend.SetMediaVolume(MediaVolumeFor(Loudness));
                _meter.Start();
            }
        }
    }

    private void UpdateStatus()
    {
        var (actual, maximum) = _backend.GetMediaVolume();
        StatusText = $"Läuft. Mikrofon {_processor.InputDb:0} dB, Ausgabe {_processor.OutputDb:0} dB, " +
                     $"Medienlautstärke {actual} von {maximum}";
        if (actual < Math.Round(maximum * MediaVolumeFor(Loudness)) - 1)
            StatusText += "\nDie Medienlautstärke ist noch nicht oben. Drücke die Lauter-Taste und bestätige den Hinweis von Android.";
    }

    private void OnStopped(string? reason)
    {
        _meter.Stop();
        _active = false;
        Loudness = 0;
        StatusText = reason ?? IdleText;
    }
}

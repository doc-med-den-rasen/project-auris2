using System;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using FluentIcons.Common;
using GalaxyBudsClient.Generated.I18N;
using GalaxyBudsClient.Interface.Pages;
using GalaxyBudsClient.Model.Auris.Live;

namespace GalaxyBudsClient.Interface.ViewModels.Pages;

public partial class LiveAmplifierPageViewModel : MainPageViewModelBase
{
    private const int InitialGainDb = 6;

    public override Control CreateView() => new LiveAmplifierPage { DataContext = this };
    public override string TitleKey => Keys.AurisLiveHeader;
    public override Symbol IconKey => Symbol.Mic;
    public override bool ShowsInFooter => false;

    [Reactive] private bool _isRunning;
    [Reactive] private int _gainDb = InitialGainDb;
    [Reactive] private int _ceilingDb = -6;
    [Reactive] private bool _reduceBackground = true;
    [Reactive] private string _gainText = "";
    [Reactive] private string _ceilingText = "";
    [Reactive] private string _statusText = "Aus";

    private readonly LiveProcessor _processor = new();
    private readonly DispatcherTimer _meter = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool _active;

    public LiveAmplifierPageViewModel()
    {
        LiveAmplifier.Stopped += reason => Dispatcher.UIThread.Post(() => OnStopped(reason));
        _meter.Tick += (_, _) => StatusText =
            $"Läuft. Mikrofon {_processor.InputDb:0} dB, Ausgabe {_processor.OutputDb:0} dB (digital)";
        PropertyChanged += OnPropertyChanged;
        ApplySettings();
    }

    private async void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(GainDb) or nameof(CeilingDb) or nameof(ReduceBackground):
                ApplySettings();
                break;
            case nameof(IsRunning) when IsRunning && !_active:
                _active = true;
                // Every start begins quietly.
                GainDb = InitialGainDb;
                StatusText = "Startet …";
                var error = LiveAmplifier.Backend is { } backend
                    ? await backend.StartAsync(_processor)
                    : "Auf diesem Gerät nicht verfügbar";
                if (error != null)
                    OnStopped(error);
                else if (_active)
                    _meter.Start();
                break;
            case nameof(IsRunning) when !IsRunning && _active:
                LiveAmplifier.Backend?.Stop();
                OnStopped(null);
                break;
        }
    }

    private void ApplySettings()
    {
        _processor.GainDb = GainDb;
        _processor.CeilingDb = CeilingDb;
        _processor.ReduceBackground = ReduceBackground;
        GainText = $"+{GainDb} dB";
        CeilingText = $"{CeilingDb} dB. Lauter wird kein Ton ausgegeben, auch kein Geschirrklappern.";
    }

    private void OnStopped(string? reason)
    {
        _meter.Stop();
        _active = false;
        IsRunning = false;
        StatusText = reason ?? "Aus";
    }
}

using System;
using System.Threading.Tasks;
using GalaxyBudsClient.Message;
using GalaxyBudsClient.Model.Auris;
using GalaxyBudsClient.Model.Constants;
using GalaxyBudsClient.Platform;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace GalaxyBudsClient.Interface.ViewModels.Pages;

/// <summary>AURIS Foundation: ambient customization for the Buds4 Pro with read-back.</summary>
public partial class AmbientCustomizePageViewModel
{
    [Reactive] private bool _isAurisVoiceBoostEnabled;

    private bool _applyingAurisState;

    public bool IsAurisBuds4Pro
    {
        get
        {
#if AurisFoundation
            return BluetoothImpl.Instance.CurrentModel == Models.Buds4Pro;
#else
            return false;
#endif
        }
    }

    public string AurisStateText => AmbientState.Instance.Current is { } p
        ? Describe(p) + (AmbientState.Instance.Mode == NoiseControlModes.AmbientSound
            ? "" : "\nHinweis: Umgebungsmodus ist aus.")
        : "Noch keine Werte empfangen";

    public string AurisOriginalText => AmbientState.Instance.Original is { } p
        ? Describe(p) : "Noch keine Werte gesichert";

    private static string Describe(AmbientProfile p) =>
        $"Individualisierung {OnOff(p.Enabled)}, links {p.Left - 2:+0;-0;0}, rechts {p.Right - 2:+0;-0;0}, " +
        $"Klang {p.Tone - 2:+0;-0;0}, Stimmen von vorne {OnOff(p.VoiceBoost)}, " +
        $"Hintergrundreduktion {p.NoiseReduction}, extra laut {OnOff(p.ExtraHigh)}";

    private static string OnOff(bool value) => value ? "an" : "aus";

    private void ApplyAurisState()
    {
        this.RaisePropertyChanged(nameof(IsAurisBuds4Pro));
        if (IsAurisBuds4Pro && AmbientState.Instance.Current is { } p)
        {
            _applyingAurisState = true;
            // Raise the slider limit first, otherwise the slider would clamp the reported value.
            MaximumLeftRightAmbientSoundVolume = AmbientProfile.ExtraHighMaximum;
            AmbientSoundVolumeLeft = p.Left;
            AmbientSoundVolumeRight = p.Right;
            AmbientSoundTone = p.Tone;
            IsAurisVoiceBoostEnabled = p.VoiceBoost;
            IsAmbientCustomizationEnabled = p.Enabled;
            _applyingAurisState = false;
        }

        this.RaisePropertyChanged(nameof(AurisStateText));
        this.RaisePropertyChanged(nameof(AurisOriginalText));
    }

    /// <returns>true if the change was handled here and must not reach the generic code</returns>
    private async Task<bool> HandleAurisChangeAsync(string? property)
    {
        if (_applyingAurisState)
            return true;

        switch (property)
        {
            case nameof(IsAmbientCustomizationEnabled) or nameof(AmbientSoundTone) or nameof(IsAurisVoiceBoostEnabled)
                or nameof(AmbientSoundVolumeLeft) or nameof(AmbientSoundVolumeRight):
                if (AmbientState.Instance.Current is { } current)
                {
                    // Captured first: the earbuds' reply resets the sliders to the old values.
                    var wanted = current with
                    {
                        Enabled = IsAmbientCustomizationEnabled,
                        Left = (byte)AmbientSoundVolumeLeft,
                        Right = (byte)AmbientSoundVolumeRight,
                        Tone = (byte)AmbientSoundTone,
                        VoiceBoost = IsAurisVoiceBoostEnabled
                    };
                    if (Math.Max(wanted.Left, wanted.Right) > current.VolumeMaximum)
                    {
                        if (!await EnableExtraStepsAsync())
                        {
                            ApplyAurisState();
                            return true;
                        }
                        wanted = wanted with { ExtraHigh = true };
                    }
                    await SendProfileAsync(wanted);
                }
                return true;
            default:
                return false;
        }
    }

    /// <summary>The two highest steps need a flag that the earbuds must confirm first.</summary>
    private static async Task<bool> EnableExtraStepsAsync()
    {
        await BluetoothImpl.Instance.SendRequestAsync(MsgIds.EXTRA_HIGH_AMBIENT, true);
        for (var i = 0; i < 20; i++)
        {
            await Task.Delay(50);
            if (AmbientState.Instance.Current is { ExtraHigh: true })
                return true;
        }
        return false;
    }

    private static Task SendProfileAsync(AmbientProfile profile) =>
        BluetoothImpl.Instance.SendRequestAsync(MsgIds.CUSTOMIZE_AMBIENT_SOUND, profile.ToPayload());

    public async Task RestoreAurisProfileAsync()
    {
        if (AmbientState.Instance is not { Original: { } original, Current: not null })
            return;

        await SendProfileAsync(original);
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        await BluetoothImpl.Instance.SendRequestAsync(MsgIds.EXTRA_HIGH_AMBIENT, original.ExtraHigh);
    }
}

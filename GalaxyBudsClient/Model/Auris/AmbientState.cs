using System;
using System.IO;
using GalaxyBudsClient.Message;
using GalaxyBudsClient.Message.Decoder;
using GalaxyBudsClient.Message.Parameter;
using GalaxyBudsClient.Model.Constants;
using GalaxyBudsClient.Platform;
using Serilog;

namespace GalaxyBudsClient.Model.Auris;

/// <summary>
/// Tracks what the Buds4 Pro last reported or acknowledged, and keeps the first reported
/// profile on disk so that it can be restored.
/// </summary>
public class AmbientState
{
    public static AmbientState Instance { get; } = new();

    private static string OriginalPath => Path.Combine(PlatformUtils.AppDataPath, "auris-ambient-original.txt");

    public AmbientProfile? Current { get; private set; }
    public AmbientProfile? Original { get; private set; }
    public NoiseControlModes Mode { get; private set; }

    public event EventHandler? Changed;

    private AmbientState()
    {
        SppMessageReceiver.Instance.ExtendedStatusUpdate += OnStatus;
        SppMessageReceiver.Instance.NoiseControlUpdateResponse += (_, mode) => SetMode(mode);
        SppMessageReceiver.Instance.AcknowledgementResponse += OnAcknowledgement;
        BluetoothImpl.Instance.Disconnected += (_, _) => Current = null;
    }

    public static void Init() => _ = Instance;

    private void SetMode(NoiseControlModes mode)
    {
        Mode = mode;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnStatus(object? sender, ExtendedStatusUpdateDecoder e)
    {
        if (e.TargetModel != Models.Buds4Pro)
        {
            Current = null;
            return;
        }

        Current = AmbientProfile.FromStatus(e);
        Mode = e.NoiseControlMode;
        KeepOriginal(Current);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnAcknowledgement(object? sender, AcknowledgementDecoder ack)
    {
        switch (ack.Id)
        {
            case MsgIds.CUSTOMIZE_AMBIENT_SOUND when ack is { Parameters: CustomizeSoundAckParameter p, RawParameters.Length: >= 4 }:
                Current = Current?.WithAcknowledgement(p, ack.RawParameters.Length);
                break;
            case MsgIds.EXTRA_HIGH_AMBIENT when ack.Parameters is SimpleAckParameter p:
                Current = Current is { } c ? c with { ExtraHigh = p.Value == 1 } : null;
                break;
            case MsgIds.NOISE_CONTROLS when ack.Parameters is SimpleAckParameter p:
                Mode = (NoiseControlModes)p.Value;
                break;
            default:
                return;
        }

        Log.Information("Auris: ambient state after acknowledgement: {State}", Current);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void KeepOriginal(AmbientProfile profile)
    {
        if (Original != null)
            return;
        try
        {
            if (File.Exists(OriginalPath))
                Original = AmbientProfile.Parse(File.ReadAllText(OriginalPath));
            if (Original != null)
                return;
            File.WriteAllText(OriginalPath, profile.Serialize());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error(ex, "Auris: original ambient profile could not be stored");
        }

        Original = profile;
    }
}

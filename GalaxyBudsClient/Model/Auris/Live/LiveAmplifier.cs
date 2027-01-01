using System;
using System.Threading.Tasks;

namespace GalaxyBudsClient.Model.Auris.Live;

/// <summary>Captures the phone microphone and plays it to connected headphones.</summary>
public interface ILiveAmplifierBackend
{
    /// <returns>null on success, otherwise a message for the user</returns>
    Task<string?> StartAsync(LiveProcessor processor);
    void Stop();

    /// <summary>Raises or lowers the media volume, 0 to 1. The former volume returns when audio stops.</summary>
    /// <returns>Actual and highest step. Android may refuse to go above its own limit.</returns>
    (int Actual, int Maximum) SetMediaVolume(float fraction);
    (int Actual, int Maximum) GetMediaVolume();
}

public static class LiveAmplifier
{
    /// <summary>Injected by the platform project. Null if live amplification is not available.</summary>
    public static ILiveAmplifierBackend? Backend { get; set; }

    /// <summary>Raised from any thread when audio stopped; with the processor of that run and a reason or null.</summary>
    public static event Action<LiveProcessor?, string?>? Stopped;

    public static void ReportStopped(LiveProcessor? processor, string? reason) =>
        Stopped?.Invoke(processor, reason);
}

using System;
using System.Threading.Tasks;

namespace GalaxyBudsClient.Model.Auris.Live;

/// <summary>Captures the phone microphone and plays it to connected headphones.</summary>
public interface ILiveAmplifierBackend
{
    /// <returns>null on success, otherwise a message for the user</returns>
    Task<string?> StartAsync(LiveProcessor processor);
    void Stop();
}

public static class LiveAmplifier
{
    /// <summary>Injected by the platform project. Null if live amplification is not available.</summary>
    public static ILiveAmplifierBackend? Backend { get; set; }

    /// <summary>Raised from any thread when audio stopped; the argument is a reason or null.</summary>
    public static event Action<string?>? Stopped;

    public static void ReportStopped(string? reason) => Stopped?.Invoke(reason);
}

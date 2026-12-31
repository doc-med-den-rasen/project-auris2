using System;
using System.Threading;
using System.Threading.Tasks;
using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Media;
using Android.OS;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using GalaxyBudsClient.Model.Auris.Live;
using Serilog;
using Process = Android.OS.Process;
using Thread = System.Threading.Thread;
using ThreadPriority = Android.OS.ThreadPriority;

namespace GalaxyBudsClient.Android.Impl;

public class LiveAmplifierBackend(Context context) : ILiveAmplifierBackend
{
    public async Task<string?> StartAsync(LiveProcessor processor)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(30))
            return "Benötigt Android 11 oder neuer";
        LiveAmplifierService.StopRequested = false;
        if (ContextCompat.CheckSelfPermission(context, Manifest.Permission.RecordAudio) != Permission.Granted &&
            !await MainActivity.RequestMicrophoneAsync())
            return "Ohne Mikrofon-Berechtigung nicht möglich";
        if (LiveAmplifierService.StopRequested)
            return null;
        if (context.GetSystemService(Context.AudioService) is not AudioManager audio ||
            LiveAmplifierService.FindOutput(audio) == null)
            return "Keine Kopfhörer verbunden. Verbinde zuerst die Buds.";

        LiveAmplifierService.Processor = processor;
        try
        {
            ContextCompat.StartForegroundService(context, new Intent(context, typeof(LiveAmplifierService)));
            return null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "LiveAmplifier: service could not be started");
            return "Start fehlgeschlagen: " + ex.Message;
        }
    }

    public void Stop()
    {
        // Stopping a service before it reached the foreground would crash the app; it checks the flag itself.
        LiveAmplifierService.StopRequested = true;
        if (LiveAmplifierService.InForeground)
            context.StopService(new Intent(context, typeof(LiveAmplifierService)));
    }
}

[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeMicrophone)]
public class LiveAmplifierService : Service
{
    private const string ChannelId = "auris_live";
    private const string StopAction = "org.projectauris.foundation.STOP_LIVE";
    private const int NotificationId = 4305;
    private const int Frame = 480; // 10 ms

    public static LiveProcessor? Processor { get; set; }
    public static volatile bool StopRequested;
    public static volatile bool InForeground;

    private readonly CancellationTokenSource _cancel = new();
    private Thread? _thread;
    private AudioManager? _audio;
    private AudioFocusRequestClass? _focus;
    private NoisyReceiver? _noisy;
    private string? _stopReason;
    private int _reported;

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            StopSelf();
            return StartCommandResult.NotSticky;
        }

        try
        {
            StartForeground(NotificationId, CreateNotification(), ForegroundService.TypeMicrophone);
            InForeground = true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "LiveAmplifier: foreground start refused");
            End("Start fehlgeschlagen: " + ex.Message);
            return StartCommandResult.NotSticky;
        }

        if (intent?.Action == StopAction || StopRequested || Processor == null)
        {
            End(null);
            return StartCommandResult.NotSticky;
        }

        if (_thread != null)
            return StartCommandResult.NotSticky;

        _audio = (AudioManager?)GetSystemService(AudioService);
        _focus = new AudioFocusRequestClass.Builder(AudioFocus.Gain)
            .SetAudioAttributes(CreateAttributes())
            .SetOnAudioFocusChangeListener(new FocusListener(this))
            .Build();
        if (_focus == null || _audio?.RequestAudioFocus(_focus) != AudioFocusRequest.Granted)
        {
            End("Eine andere App oder ein Anruf nutzt gerade den Ton");
            return StartCommandResult.NotSticky;
        }

        _noisy = new NoisyReceiver(this);
        RegisterReceiver(_noisy, new IntentFilter(AudioManager.ActionAudioBecomingNoisy));

        _thread = new Thread(() => Run(Processor)) { IsBackground = true, Name = "AurisLive" };
        _thread.Start();
        return StartCommandResult.NotSticky;
    }

    public override void OnDestroy()
    {
        InForeground = false;
        _cancel.Cancel();
        _thread?.Join(1000);
        if (_noisy != null)
            UnregisterReceiver(_noisy);
        if (_focus != null && OperatingSystem.IsAndroidVersionAtLeast(26))
            _audio?.AbandonAudioFocusRequest(_focus);
        if (Interlocked.Exchange(ref _reported, 1) == 0)
            LiveAmplifier.ReportStopped(_stopReason);
        base.OnDestroy();
    }

    private void End(string? reason)
    {
        _stopReason ??= reason;
        _cancel.Cancel();
        StopSelf();
    }

    public static AudioDeviceInfo? FindOutput(AudioManager audio)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(23))
            return null;
        AudioDeviceInfo? wired = null;
        foreach (var device in audio.GetDevices(GetDevicesTargets.Outputs) ?? [])
        {
            if (device.Type is AudioDeviceType.BluetoothA2dp or AudioDeviceType.BleHeadset)
                return device;
            if (IsHeadphone(device.Type))
                wired ??= device;
        }
        return wired;
    }

    // Never the phone speaker: the microphone would pick it up and howl.
    private static bool IsHeadphone(AudioDeviceType type) => type is AudioDeviceType.BluetoothA2dp
        or AudioDeviceType.BleHeadset or AudioDeviceType.WiredHeadphones or AudioDeviceType.WiredHeadset
        or AudioDeviceType.UsbHeadset;

    private static AudioAttributes CreateAttributes() => new AudioAttributes.Builder()
        .SetUsage(AudioUsageKind.Media)!
        .SetContentType(AudioContentType.Speech)!
        .Build()!;

    private void Run(LiveProcessor processor)
    {
        AudioRecord? record = null;
        AudioTrack? track = null;
        try
        {
            Process.SetThreadPriority(ThreadPriority.UrgentAudio);
            if (!OperatingSystem.IsAndroidVersionAtLeast(30) || _audio == null)
                return;

            const int bytesPerFrame = Frame * sizeof(float);
            var recordMinimum = AudioRecord.GetMinBufferSize(LiveProcessor.SampleRate, ChannelIn.Mono, Encoding.PcmFloat);
            var trackMinimum = AudioTrack.GetMinBufferSize(LiveProcessor.SampleRate, ChannelOut.Mono, Encoding.PcmFloat);

            record = new AudioRecord.Builder()
                .SetAudioSource(AudioSource.VoiceRecognition)!
                .SetAudioFormat(new AudioFormat.Builder().SetEncoding(Encoding.PcmFloat)!
                    .SetSampleRate(LiveProcessor.SampleRate)!.SetChannelMask((ChannelOut)(int)ChannelIn.Mono)!.Build()!)!
                .SetBufferSizeInBytes(Math.Max(recordMinimum, bytesPerFrame * 4))!
                .Build();
            track = new AudioTrack.Builder()
                .SetAudioAttributes(CreateAttributes())!
                .SetAudioFormat(new AudioFormat.Builder().SetEncoding(Encoding.PcmFloat)!
                    .SetSampleRate(LiveProcessor.SampleRate)!.SetChannelMask(ChannelOut.Mono)!.Build()!)!
                .SetTransferMode(AudioTrackMode.Stream)!
                .SetPerformanceMode(AudioTrackPerformanceMode.LowLatency)!
                .SetBufferSizeInBytes(Math.Max(trackMinimum, bytesPerFrame * 2))!
                .Build();

            foreach (var device in _audio.GetDevices(GetDevicesTargets.Inputs) ?? [])
            {
                if (device.Type == AudioDeviceType.BuiltinMic)
                {
                    record.SetPreferredDevice(device);
                    break;
                }
            }

            var output = FindOutput(_audio);
            if (output == null)
            {
                _stopReason ??= "Keine Kopfhörer verbunden";
                return;
            }
            track.SetPreferredDevice(output);

            processor.Muted = true;
            record.StartRecording();
            track.Play();
            Log.Information("LiveAmplifier: started, output {Type}, buffers {Record}/{Track} frames",
                output.Type, record.BufferSizeInFrames, track.BufferSizeInFrames);

            var input = new float[Frame];
            var processed = new float[Frame];
            var silent = 0;
            for (var n = 0; !_cancel.IsCancellationRequested; n++)
            {
                var read = record.Read(input, 0, Frame, (int)AudioRecordReadOptions.Blocking);
                if (read <= 0)
                {
                    _stopReason ??= $"Mikrofon nicht verfügbar ({read})";
                    return;
                }

                if (n % 5 == 0)
                {
                    using var routed = track.RoutedDevice;
                    if (routed != null && !IsHeadphone(routed.Type))
                    {
                        _stopReason ??= "Ausgeschaltet, weil der Ton nicht mehr zu den Kopfhörern geht";
                        return;
                    }
                    processor.Muted = routed == null;
                    silent = routed == null ? silent + 1 : 0;
                    if (silent > 100) // 5 seconds
                    {
                        _stopReason ??= "Keine Verbindung zur Tonausgabe";
                        return;
                    }
                }

                processor.Process(input.AsSpan(0, read), processed);
                var written = track.Write(processed, 0, read, WriteMode.Blocking);
                if (written < 0)
                {
                    _stopReason ??= $"Tonausgabe unterbrochen ({written})";
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "LiveAmplifier: audio loop failed");
            _stopReason ??= "Tonfehler: " + ex.Message;
        }
        finally
        {
            try
            {
                track?.Pause();
                track?.Flush();
                record?.Stop();
            }
            catch (Java.Lang.IllegalStateException) { }
            track?.Release();
            record?.Release();
            StopSelf();
        }
    }

    private Notification CreateNotification()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            var manager = (NotificationManager?)GetSystemService(NotificationService);
            manager?.CreateNotificationChannel(new NotificationChannel(ChannelId, "Live-Verstärkung", NotificationImportance.Low));
        }

        var stop = PendingIntent.GetService(this, 0, new Intent(this, typeof(LiveAmplifierService)).SetAction(StopAction),
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
        var open = PendingIntent.GetActivity(this, 0, new Intent(this, typeof(MainActivity)), PendingIntentFlags.Immutable);
        return new NotificationCompat.Builder(this, ChannelId)
            .SetSmallIcon(global::Android.Resource.Drawable.IcMediaPlay)!
            .SetContentTitle("AURIS Live-Verstärkung läuft")!
            .SetContentText("Das Handy-Mikrofon ist aktiv")!
            .SetOngoing(true)!
            .SetContentIntent(open)!
            .AddAction(0, "Ausschalten", stop)!
            .Build()!;
    }

    private class FocusListener(LiveAmplifierService service) : Java.Lang.Object, AudioManager.IOnAudioFocusChangeListener
    {
        public void OnAudioFocusChange(AudioFocus focusChange)
        {
            if (focusChange is AudioFocus.Loss or AudioFocus.LossTransient)
                service.End("Ausgeschaltet, weil eine andere App oder ein Anruf den Ton übernommen hat");
        }
    }

    private class NoisyReceiver(LiveAmplifierService service) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent) =>
            service.End("Ausgeschaltet, weil die Kopfhörer getrennt wurden");
    }
}

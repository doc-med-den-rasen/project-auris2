using System;
using System.Linq;
using GalaxyBudsClient.Message.Decoder;
using GalaxyBudsClient.Message.Parameter;

namespace GalaxyBudsClient.Model.Auris;

/// <summary>
/// Hearing related ambient settings of the Buds4 Pro as reported by the earbuds.
/// All six customization values are always written together. The acknowledgement of the
/// earbuds echoes six values, so a shorter message could reset the last two.
/// </summary>
public sealed record AmbientProfile(
    bool Enabled, byte Left, byte Right, byte Tone, bool VoiceBoost, byte NoiseReduction, bool ExtraHigh)
{
    public const byte NormalMaximum = 2;
    public const byte ExtraHighMaximum = 4;
    public const byte ToneMaximum = 4;
    public const int CustomizationLength = 6;

    public byte VolumeMaximum => ExtraHigh ? ExtraHighMaximum : Math.Max(NormalMaximum, Math.Max(Left, Right));

    public static AmbientProfile FromStatus(ExtendedStatusUpdateDecoder e) => new(
        e.AmbientCustomVolumeOn, e.AmbientCustomVolumeLeft, e.AmbientCustomVolumeRight, e.AmbientCustomSoundTone,
        e.CustomizeConversationBoost, e.CustomizeNoiseReductionLevel, e.ExtraHighAmbientEnabled);

    public AmbientProfile WithAcknowledgement(CustomizeSoundAckParameter ack, int length) => this with
    {
        Enabled = ack.CustomizeSoundOn,
        Left = ack.LeftLevel,
        Right = ack.RightLevel,
        Tone = ack.Tone,
        VoiceBoost = length >= CustomizationLength ? ack.ConversationBoost : VoiceBoost,
        NoiseReduction = length >= CustomizationLength ? ack.NoiseReductionLevel : NoiseReduction
    };

    public byte[] ToPayload() =>
        [Enabled ? (byte)1 : (byte)0, Left, Right, Tone, VoiceBoost ? (byte)1 : (byte)0, NoiseReduction];

    /// <summary>Only known values, or values the earbuds reported themselves, may be written.</summary>
    public static bool IsCustomizationAllowed(byte[] payload, AmbientProfile? current, AmbientProfile? original)
    {
        if (current == null || payload.Length != CustomizationLength)
            return false;
        if (original != null && payload.SequenceEqual(original.ToPayload()))
            return true;

        return payload[0] <= 1
               && payload[1] <= current.VolumeMaximum
               && payload[2] <= current.VolumeMaximum
               && payload[3] <= ToneMaximum
               && payload[4] <= 1
               && payload[5] == current.NoiseReduction;
    }

    public string Serialize() => string.Join(',', ToPayload().Append(ExtraHigh ? (byte)1 : (byte)0));

    public static AmbientProfile? Parse(string text)
    {
        var parts = text.Trim().Split(',');
        var v = new byte[CustomizationLength + 1];
        if (parts.Length != v.Length)
            return null;
        for (var i = 0; i < v.Length; i++)
        {
            if (!byte.TryParse(parts[i], out v[i]))
                return null;
        }

        return new AmbientProfile(v[0] == 1, v[1], v[2], v[3], v[4] == 1, v[5], v[6] == 1);
    }
}

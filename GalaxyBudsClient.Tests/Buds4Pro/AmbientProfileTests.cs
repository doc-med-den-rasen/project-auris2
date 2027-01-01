using FluentAssertions;
using GalaxyBudsClient.Message;
using GalaxyBudsClient.Message.Decoder;
using GalaxyBudsClient.Message.Parameter;
using GalaxyBudsClient.Model.Auris;
using GalaxyBudsClient.Model.Constants;

namespace GalaxyBudsClient.Tests.Buds4Pro;

[TestFixture]
public class AmbientProfileTests
{
    private static readonly AmbientProfile Current = new(true, 1, 2, 3, true, 5, false);

    [Test]
    public void Payload_KeepsVoiceBoostAndNoiseReduction()
        => Current.ToPayload().Should().Equal(1, 1, 2, 3, 1, 5);

    [TestCase(2, false, true)]
    [TestCase(3, false, false)]
    [TestCase(4, false, false)]
    [TestCase(4, true, true)]
    [TestCase(5, true, false)]
    public void Volume_AboveNormalNeedsConfirmedExtraHigh(byte volume, bool extraHigh, bool allowed)
    {
        var current = Current with { ExtraHigh = extraHigh };
        AmbientProfile.IsCustomizationAllowed((current with { Left = volume }).ToPayload(), current, null)
            .Should().Be(allowed);
    }

    [Test]
    public void Write_IsRefusedWithoutStatusOrWithOldFourByteLayout()
    {
        AmbientProfile.IsCustomizationAllowed(Current.ToPayload(), null, null).Should().BeFalse();
        AmbientProfile.IsCustomizationAllowed(Current.ToPayload()[..4], Current, null).Should().BeFalse();
    }

    [Test]
    public void NoiseReduction_MayOnlyKeepOrRestoreKnownValue()
    {
        var other = Current with { NoiseReduction = 1 };
        AmbientProfile.IsCustomizationAllowed(other.ToPayload(), Current, null).Should().BeFalse();
        AmbientProfile.IsCustomizationAllowed(other.ToPayload(), Current, other).Should().BeTrue();
    }

    [Test]
    public void Serialization_RoundTrips()
    {
        AmbientProfile.Parse(Current.Serialize()).Should().Be(Current);
        AmbientProfile.Parse("kaputt").Should().BeNull();
    }

    [Test]
    public void Acknowledgement_UpdatesAllSixValues()
    {
        var ack = new AcknowledgementDecoder(new SppMessage(MsgIds.UNIVERSAL_MSG_ID_ACKNOWLEDGEMENT, MsgTypes.Response,
            [(byte)MsgIds.CUSTOMIZE_AMBIENT_SOUND, 0, 2, 1, 4, 0, 7], Models.Buds4Pro));

        Current.WithAcknowledgement((CustomizeSoundAckParameter)ack.Parameters!, ack.RawParameters!.Length)
            .Should().Be(new AmbientProfile(false, 2, 1, 4, false, 7, false));
    }
}

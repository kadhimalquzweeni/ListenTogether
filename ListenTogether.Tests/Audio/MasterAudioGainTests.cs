using ListenTogether.Core.Audio;

namespace ListenTogether.Tests.Audio;

public sealed class MasterAudioGainTests
{
    [Theory]
    [InlineData(0, 0f)]
    [InlineData(25, 0.5f)]
    [InlineData(50, 1f)]
    [InlineData(75, 1.5f)]
    [InlineData(100, 2f)]
    public void FromSliderPercent_MapsSliderToZeroThroughTwoTimesGain(double sliderPercent, float expected)
    {
        Assert.Equal(expected, MasterAudioGain.FromSliderPercent(sliderPercent));
    }

    [Theory]
    [InlineData(-10, 0f)]
    [InlineData(150, 2f)]
    public void FromSliderPercent_ClampsOutOfRangeValues(double sliderPercent, float expected)
    {
        Assert.Equal(expected, MasterAudioGain.FromSliderPercent(sliderPercent));
    }

    [Fact]
    public void Apply_AtUnityGain_PreservesNormalSamples()
    {
        float[] input = [-0.5f, -0.2f, 0f, 0.2f, 0.5f];

        var output = MasterAudioGain.Apply(input, 1f);

        Assert.Equal(input, output);
    }

    [Fact]
    public void Apply_AtMaximumGain_DoublesModerateSamples()
    {
        float[] input = [-0.25f, 0.25f];

        var output = MasterAudioGain.Apply(input, 2f);

        Assert.Equal(new[] { -0.5f, 0.5f }, output);
    }

    [Fact]
    public void Apply_SoftLimitsBoostedPeaksToValidPcmRange()
    {
        float[] input = [-1f, -0.75f, 0.75f, 1f];

        var output = MasterAudioGain.Apply(input, 2f);

        Assert.All(output, sample => Assert.InRange(sample, -1f, 1f));
        Assert.True(output[0] < 0f);
        Assert.True(output[3] > 0f);
        Assert.True(MathF.Abs(output[0]) > 0.99f);
    }

    [Fact]
    public void Apply_ReplacesNonFiniteSamplesWithSilence()
    {
        float[] input = [float.NaN, float.PositiveInfinity, 0.25f];

        var output = MasterAudioGain.Apply(input, 2f);

        Assert.Equal(0f, output[0]);
        Assert.Equal(0f, output[1]);
        Assert.Equal(0.5f, output[2]);
    }
}

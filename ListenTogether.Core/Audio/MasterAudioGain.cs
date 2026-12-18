namespace ListenTogether.Core.Audio;

/// <summary>
/// Converts the host's 0–100 master slider into 0–500% linear gain and applies
/// a gentle soft-knee limiter before PCM is passed to the Opus encoder.
/// </summary>
public static class MasterAudioGain
{
    private const float SliderMaximum = 100f;
    private const float MaximumGain = 5f;
    private const float LimiterKneeStart = 0.9f;
    private const float LimiterKneeWidth = 0.1f;

    public static float FromSliderPercent(double sliderPercent)
        => (float)(Math.Clamp(sliderPercent, 0d, SliderMaximum) / 20d);

    public static float[] Apply(ReadOnlySpan<float> samples, float gain)
    {
        var output = samples.ToArray();
        ApplyInPlace(output, gain);
        return output;
    }

    public static void ApplyInPlace(Span<float> samples, float gain)
    {
        gain = Math.Clamp(float.IsFinite(gain) ? gain : 0f, 0f, MaximumGain);

        for (var index = 0; index < samples.Length; index++)
        {
            var sample = samples[index];
            if (!float.IsFinite(sample))
            {
                samples[index] = 0f;
                continue;
            }

            var amplified = sample * gain;
            var magnitude = MathF.Abs(amplified);
            if (magnitude > LimiterKneeStart)
            {
                magnitude = LimiterKneeStart + LimiterKneeWidth *
                    MathF.Tanh((magnitude - LimiterKneeStart) / LimiterKneeWidth);
            }

            samples[index] = MathF.CopySign(Math.Min(magnitude, 1f), amplified);
        }
    }
}

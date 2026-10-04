namespace SoundType.Audio;

public static class AudioSampleTrimmer
{
    public static float[] TrimLeadingSilence(float[] samples, int channels, float threshold = 0.001f)
    {
        return TrimSilence(samples, channels, leadingThreshold: threshold, trailingThreshold: 0f);
    }

    public static float[] TrimSilence(
        float[] samples,
        int channels,
        float leadingThreshold = 0.003f,
        float trailingThreshold = 0.0005f)
    {
        if (samples.Length == 0 || channels <= 0)
        {
            return samples;
        }

        leadingThreshold = Math.Max(0f, leadingThreshold);
        trailingThreshold = Math.Max(0f, trailingThreshold);

        int firstAudibleFrame = 0;
        int frameCount = samples.Length / channels;
        for (; firstAudibleFrame < frameCount; firstAudibleFrame++)
        {
            if (FrameExceedsThreshold(samples, channels, firstAudibleFrame, leadingThreshold))
            {
                break;
            }
        }

        if (firstAudibleFrame >= frameCount)
        {
            return [];
        }

        int lastAudibleFrame = frameCount - 1;
        if (trailingThreshold > 0)
        {
            for (; lastAudibleFrame > firstAudibleFrame; lastAudibleFrame--)
            {
                if (FrameExceedsThreshold(samples, channels, lastAudibleFrame, trailingThreshold))
                {
                    break;
                }
            }
        }

        int trimSamples = firstAudibleFrame * channels;
        int sampleCount = ((lastAudibleFrame - firstAudibleFrame) + 1) * channels;
        if (trimSamples == 0 && sampleCount == samples.Length)
        {
            return samples;
        }

        float[] trimmed = new float[sampleCount];
        Array.Copy(samples, trimSamples, trimmed, 0, sampleCount);
        return trimmed;
    }

    /// <summary>
    /// Drops low-level room noise before the attack so keys sound when pressed, keeping
    /// <paramref name="preRollFrames"/> before the first frame above <paramref name="relativeThreshold"/>
    /// of the peak. Quiet pre-travel and tactile bumps sit well above this level and are kept.
    /// </summary>
    public static float[] TrimQuietLeadIn(float[] samples, int channels, float relativeThreshold = 0.03f, int preRollFrames = 44)
    {
        if (samples.Length == 0 || channels <= 0)
        {
            return samples;
        }

        float peak = 0;
        foreach (float sample in samples)
        {
            peak = Math.Max(peak, Math.Abs(sample));
        }

        int frameCount = samples.Length / channels;
        float threshold = peak * Math.Clamp(relativeThreshold, 0f, 1f);
        int first = 0;
        while (first < frameCount && !FrameExceedsThreshold(samples, channels, first, threshold))
        {
            first++;
        }

        int start = Math.Max(0, first - Math.Max(0, preRollFrames));
        if (start == 0 || first >= frameCount)
        {
            return samples;
        }

        float[] trimmed = new float[samples.Length - start * channels];
        Array.Copy(samples, start * channels, trimmed, 0, trimmed.Length);
        return trimmed;
    }

    /// <summary>Short linear fades so a sample never starts or stops on a step (heard as a click).</summary>
    public static void ApplyEdgeFades(float[] samples, int channels, int fadeInFrames = 44, int fadeOutFrames = 176)
    {
        if (samples.Length == 0 || channels <= 0)
        {
            return;
        }

        int frameCount = samples.Length / channels;
        fadeInFrames = Math.Min(fadeInFrames, frameCount / 4);
        fadeOutFrames = Math.Min(fadeOutFrames, frameCount / 4);
        for (int frame = 0; frame < fadeInFrames; frame++)
        {
            ScaleFrame(samples, channels, frame, (frame + 1f) / (fadeInFrames + 1f));
        }

        for (int i = 0; i < fadeOutFrames; i++)
        {
            ScaleFrame(samples, channels, frameCount - 1 - i, (float)i / fadeOutFrames);
        }
    }

    private static void ScaleFrame(float[] samples, int channels, int frame, float gain)
    {
        for (int channel = 0; channel < channels; channel++)
        {
            samples[frame * channels + channel] *= gain;
        }
    }

    private static bool FrameExceedsThreshold(float[] samples, int channels, int frame, float threshold)
    {
        int frameOffset = frame * channels;
        for (int channel = 0; channel < channels; channel++)
        {
            if (Math.Abs(samples[frameOffset + channel]) >= threshold)
            {
                return true;
            }
        }

        return false;
    }
}

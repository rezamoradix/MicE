using System.Buffers.Binary;

namespace MicE.Lib;

internal sealed class VoiceProcessor
{
    internal const int SampleRate = 48000;
    internal const int FrameSize = 480;
    const float FullScale = 32768f;
    const float LimiterKnee = 0.82f;
    const float LimiterCeiling = 0.98f;
    // Match the two-frame delay of the bundled RNNoise build for a time-aligned bypass.
    const int DryDelaySamples = 2 * FrameSize;
    const float ModeStep = 1f / DryDelaySamples;
    static readonly float HighPassPole = MathF.Exp(-2 * MathF.PI * 75 / SampleRate);
    static readonly float GainStep = SmoothingStep(0.015f);
    static readonly float SpeechAttack = SmoothingStep(0.003f);
    static readonly float SpeechRelease = SmoothingStep(0.120f);

    readonly float[] input = new float[FrameSize];
    readonly float[] output = new float[FrameSize];
    readonly short[] dryDelay = new short[DryDelaySamples];
    float previousSample;
    float previousFiltered;
    float speechGain;
    float smoothedGain;
    float processedMix;
    float enhancedMix;
    int dryOffset;
    int speechHoldFrames;

    internal void Reset(float gain, NoiseReductionMode mode)
    {
        previousSample = previousFiltered = 0;
        speechGain = 1;
        smoothedGain = ValidGain(gain);
        processedMix = mode == NoiseReductionMode.Off ? 0 : 1;
        enhancedMix = mode == NoiseReductionMode.Enhanced ? 1 : 0;
        Array.Clear(dryDelay);
        dryOffset = 0;
        speechHoldFrames = 0;
    }

    internal void Process(IntPtr state, ReadOnlySpan<short> source, Span<byte> destination,
        float gain, NoiseReductionMode mode)
    {
        float targetGain = ValidGain(gain);
        float targetProcessedMix = mode == NoiseReductionMode.Off ? 0 : 1;
        float targetEnhancedMix = mode == NoiseReductionMode.Enhanced ? 1 : 0;
        float frameEnhancedMix = enhancedMix;
        for (int i = 0; i < FrameSize; i++)
        {
            float sample = source[i];
            float filtered = sample - previousSample + HighPassPole * previousFiltered;
            previousSample = sample;
            previousFiltered = filtered;
            frameEnhancedMix = MoveMix(frameEnhancedMix, targetEnhancedMix);
            input[i] = sample + (filtered - sample) * frameEnhancedMix;
        }

        // Keep the denoiser warm in Off mode so re-enabling it has valid audio immediately.
        float probability = RNNoise.rnnoise_process_frame(state, output, input);
        if (probability >= 0.55f)
            speechHoldFrames = 18;
        else if (speechHoldFrames > 0)
            speechHoldFrames--;

        float targetSpeechGain = 1;
        if (speechHoldFrames == 0 && float.IsFinite(probability))
        {
            // Attenuate residual room noise between words without muting quiet speech.
            float confidence = Math.Clamp((probability - 0.15f) / 0.40f, 0, 1);
            targetSpeechGain = 0.32f + 0.68f * confidence;
        }

        float speechStep = targetSpeechGain > speechGain ? SpeechAttack : SpeechRelease;
        for (int i = 0; i < FrameSize; i++)
        {
            speechGain += (targetSpeechGain - speechGain) * speechStep;
            smoothedGain += (targetGain - smoothedGain) * GainStep;
            enhancedMix = MoveMix(enhancedMix, targetEnhancedMix);
            processedMix = MoveMix(processedMix, targetProcessedMix);
            float dry = dryDelay[dryOffset + i];
            dryDelay[dryOffset + i] = source[i];
            float wet = output[i] * (1 + (speechGain - 1) * enhancedMix);
            float sample = dry + (wet - dry) * processedMix;
            short pcm = (short)MathF.Round(Limit(sample / FullScale * smoothedGain) * FullScale);
            BinaryPrimitives.WriteInt16LittleEndian(destination[(i * 2)..], pcm);
        }

        dryOffset = (dryOffset + FrameSize) % DryDelaySamples;
    }

    static float MoveMix(float current, float target) =>
        current + Math.Clamp(target - current, -ModeStep, ModeStep);

    static float SmoothingStep(float seconds) => 1 - MathF.Exp(-1f / (seconds * SampleRate));

    static float ValidGain(float gain) => float.IsFinite(gain) ? Math.Clamp(gain, 0, 100) : 1;

    static float Limit(float sample)
    {
        if (!float.IsFinite(sample)) return 0;
        float excess = MathF.Abs(sample) - LimiterKnee;
        if (excess <= 0) return sample;
        float headroom = LimiterCeiling - LimiterKnee;
        return MathF.CopySign(LimiterKnee + headroom * (excess / (headroom + excess)), sample);
    }
}

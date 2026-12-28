using System.Media;

namespace ConsoleOS.App.Audio;

public sealed class SynthesizedSoundEngine
{
    private readonly byte[] _bootChimeWav;
    private readonly byte[] _navTickWav;
    private readonly byte[] _confirmWav;
    private readonly byte[] _backWav;

    public bool Enabled { get; set; } = true;

    public SynthesizedSoundEngine()
    {
        // Original warm futuristic chord chime (D4 - A4 - E5 - F#5)
        _bootChimeWav = BuildChordWav(new[] { 293.66, 440.00, 659.25, 739.99 }, durationSec: 1.9, gain: 0.22);
        _navTickWav = BuildToneWav(680, 0.032, 0.08);
        _confirmWav = BuildTwoToneWav(523.25, 783.99, 0.09, 0.11);
        _backWav = BuildTwoToneWav(440.00, 329.63, 0.08, 0.10);
    }

    public void PlayBootChime() => PlayAsync(_bootChimeWav);
    public void PlayNavTick() => PlayAsync(_navTickWav);
    public void PlayConfirm() => PlayAsync(_confirmWav);
    public void PlayBack() => PlayAsync(_backWav);

    private void PlayAsync(byte[] wav)
    {
        if (!Enabled) return;
        Task.Run(() =>
        {
            try
            {
                using var ms = new MemoryStream(wav, writable: false);
                using var player = new SoundPlayer(ms);
                player.Play();
            }
            catch
            {
                // Audio device may be absent in headless/muted environments.
            }
        });
    }

    private static byte[] BuildToneWav(double freq, double durationSec, double gain)
        => BuildSamplesToWav((t, total) =>
        {
            double env = Math.Sin(Math.PI * Math.Min(1.0, t / total));
            return Math.Sin(2 * Math.PI * freq * t) * env * gain;
        }, durationSec);

    private static byte[] BuildTwoToneWav(double f1, double f2, double durationSec, double gain)
        => BuildSamplesToWav((t, total) =>
        {
            double freq = t < total * 0.45 ? f1 : f2;
            double env = (1.0 - t / total) * Math.Min(1.0, t / 0.006);
            return Math.Sin(2 * Math.PI * freq * t) * env * gain;
        }, durationSec);

    private static byte[] BuildChordWav(double[] freqs, double durationSec, double gain)
        => BuildSamplesToWav((t, total) =>
        {
            double attack = Math.Min(1.0, t / 0.16);
            double decay = Math.Pow(Math.Max(0.0, 1.0 - t / total), 1.6);
            double sum = 0;
            for (int i = 0; i < freqs.Length; i++)
            {
                double stagger = Math.Max(0, t - i * 0.08);
                if (stagger > 0)
                    sum += Math.Sin(2 * Math.PI * freqs[i] * stagger) * Math.Exp(-stagger * 1.4);
            }
            return (sum / freqs.Length) * attack * decay * gain;
        }, durationSec);

    private static byte[] BuildSamplesToWav(Func<double, double, double> sampler, double durationSec)
    {
        const int sampleRate = 44100;
        int sampleCount = (int)(sampleRate * durationSec);
        int dataBytes = sampleCount * 2;

        using var ms = new MemoryStream(44 + dataBytes);
        using var bw = new BinaryWriter(ms);

        bw.Write("RIFF"u8);
        bw.Write(36 + dataBytes);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataBytes);

        for (int i = 0; i < sampleCount; i++)
        {
            double t = i / (double)sampleRate;
            double v = Math.Clamp(sampler(t, durationSec), -1.0, 1.0);
            bw.Write((short)(v * short.MaxValue));
        }

        bw.Flush();
        return ms.ToArray();
    }
}

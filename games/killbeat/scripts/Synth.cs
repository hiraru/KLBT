using Godot;
using System;
using System.Collections.Generic;

namespace Killbeat;

/// <summary>
/// Every sound in the game is synthesised here at boot: no sample files.
/// 140 BPM, A minor, three music stems mixed live.
/// </summary>
public static class Synth
{
    public const int SR = 44100;
    public const float Tau = 6.2831855f;
    public const double Bpm = 140.0;
    public const double Spb = 60.0 / Bpm;

    static uint _seed = 0x9E3779B9;
    static float N()
    {
        _seed ^= _seed << 13;
        _seed ^= _seed >> 17;
        _seed ^= _seed << 5;
        return (_seed & 0xFFFFFF) / 8388607.5f - 1f;
    }

    static float[] Buf(double sec) => new float[(int)(sec * SR)];
    static int At(double sec) => (int)(sec * SR);

    static float Soft(float x) => (float)Math.Tanh(x * 1.15f);

    static AudioStreamWav Wav(float[] b, bool loop = false, float peak = 0.92f)
    {
        float max = 0.0001f;
        for (int i = 0; i < b.Length; i++) max = Mathf.Max(max, Mathf.Abs(b[i]));
        float norm = peak / max;
        var bytes = new byte[b.Length * 2];
        for (int i = 0; i < b.Length; i++)
        {
            short v = (short)(Mathf.Clamp(Soft(b[i] * norm), -1f, 1f) * 32767f);
            bytes[i * 2] = (byte)(v & 0xFF);
            bytes[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
        }
        var w = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SR,
            Stereo = false,
            Data = bytes,
        };
        if (loop)
        {
            w.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            w.LoopBegin = 0;
            w.LoopEnd = b.Length;
        }
        return w;
    }

    static void Add(float[] b, int at, float v)
    {
        if (at >= 0 && at < b.Length) b[at] += v;
    }

    // ------------------------------------------------------------------ drums
    static void Kick(float[] b, int at, float amp = 1f)
    {
        int len = At(0.32);
        double ph = 0;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)SR;
            double f = 46 + 150 * Math.Exp(-t * 26);
            ph += f / SR;
            float env = Mathf.Exp(-t * 8.5f);
            float click = (i < 120 ? 1f - i / 120f : 0f) * 0.5f;
            float s = Mathf.Sin((float)(ph * Tau)) * env + click * N();
            Add(b, at + i, s * amp);
        }
    }

    static void Snare(float[] b, int at, float amp = 1f)
    {
        int len = At(0.22);
        double ph = 0;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)SR;
            ph += 190 / (double)SR;
            float env = Mathf.Exp(-t * 17);
            float noise = N() * Mathf.Exp(-t * 12) * 0.8f;
            float tone = Mathf.Sin((float)(ph * Tau)) * 0.45f;
            Add(b, at + i, (noise + tone) * env * amp);
        }
    }

    static void Hat(float[] b, int at, float amp = 0.5f, float open = 0f)
    {
        int len = At(0.06 + open);
        float prev = 0;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)SR;
            float n = N();
            float hp = n - prev;
            prev = n;
            float env = Mathf.Exp(-t * (open > 0 ? 9f : 55f));
            Add(b, at + i, hp * env * amp);
        }
    }

    static void Crash(float[] b, int at, float amp = 1f)
    {
        int len = At(1.4);
        float prev = 0;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)SR;
            float n = N();
            float hp = n - prev * 0.85f;
            prev = n;
            Add(b, at + i, hp * Mathf.Exp(-t * 3.2f) * amp * 0.5f);
        }
    }

    // ------------------------------------------------------------------ music
    public static AudioStreamWav MusicStem(int stem)
    {
        int bars = 8;
        double dur = bars * 4 * Spb;
        int n = At(dur);
        var b = new float[n];
        int step = At(Spb / 4.0);              // 16th note
        double[] roots = { 55.0, 43.65, 65.41, 49.0, 55.0, 43.65, 65.41, 49.0 };
        int[] penta = { 0, 3, 5, 7, 10, 12, 10, 7, 5, 3 };

        for (int bar = 0; bar < bars; bar++)
        {
            int barAt = bar * 16 * step;
            double root = roots[bar];

            if (stem == 0)
            {
                for (int s = 0; s < 16; s++)
                {
                    int at = barAt + s * step;
                    if (s % 4 == 0) Kick(b, at, s == 0 ? 1.05f : 0.95f);
                    if (s == 4 || s == 12) Snare(b, at, 0.85f);
                    if (s % 2 == 0) Hat(b, at, s % 4 == 2 ? 0.55f : 0.3f);
                    else if (s % 4 == 3) Hat(b, at, 0.16f);
                    if (s == 14 && bar % 2 == 1) Snare(b, at + step / 2, 0.45f);
                }
                if (bar % 4 == 0) Crash(b, barAt, 0.7f);
            }
            else if (stem == 1)
            {
                // driving octave bass with sidechain
                for (int s = 0; s < 16; s += 2)
                {
                    int at = barAt + s * step;
                    double f = (s % 8 == 6) ? root * 2 : root;
                    int len = At(Spb * 0.42);
                    double ph = 0;
                    float lp = 0;
                    for (int i = 0; i < len && at + i < b.Length; i++)
                    {
                        float t = i / (float)SR;
                        ph += f / SR;
                        float saw = (float)(2.0 * (ph - Math.Floor(ph + 0.5)));
                        lp += (saw - lp) * 0.09f;
                        float env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 5.5f);
                        float choke = 1f;
                        float inBeat = t / (float)Spb;
                        if (inBeat < 0.6f) choke = 0.25f + 0.75f * (inBeat / 0.6f);
                        Add(b, at + i, (lp + Mathf.Sin((float)(ph * Tau)) * 0.25f) * env * choke * 0.85f);
                    }
                }
            }
            else
            {
                // arp lead over A minor pentatonic + slow pad
                if (bar >= 1)
                {
                    for (int s = 0; s < 16; s++)
                    {
                        if (bar == 7 && s > 12) continue;
                        int at = barAt + s * step;
                        int deg = penta[(s * 3 + bar * 2) % penta.Length];
                        double f = 440.0 * Math.Pow(2.0, deg / 12.0) * (bar % 2 == 1 ? 0.5 : 1.0);
                        int len = At(Spb * 0.20);
                        double ph = 0;
                        for (int i = 0; i < len && at + i < b.Length; i++)
                        {
                            float t = i / (float)SR;
                            ph += f / SR;
                            float sq = (float)(ph % 1.0) < 0.5f ? 1f : -1f;
                            float env = Mathf.Exp(-t * 18f) * Mathf.Min(1f, t / 0.003f);
                            Add(b, at + i, sq * env * 0.16f);
                        }
                    }
                }

                // pad chord on bar start
                double[] chord = { root * 4, root * 4 * 1.1892, root * 4 * 1.4983 };
                foreach (var f in chord)
                {
                    double ph = 0;
                    int len = At(Spb * 4);
                    for (int i = 0; i < len; i++)
                    {
                        float t = i / (float)SR;
                        ph += f / SR;
                        float saw = (float)(2.0 * (ph - Math.Floor(ph + 0.5)));
                        float env = Mathf.Min(1f, t / 0.35f) * Mathf.Exp(-t * 0.55f);
                        Add(b, barAt + i, saw * env * 0.045f);
                    }
                }
            }
        }

        // kill the loop-boundary click
        int fade = Mathf.Min(At(0.06), b.Length);
        for (int i = 0; i < fade; i++)
            b[b.Length - 1 - i] *= i / (float)fade;

        // simple 3/16 delay on the lead for space
        if (stem == 2)
        {
            int d = (int)(Spb / 4 * 3 * SR);
            for (int i = d; i < b.Length; i++) b[i] += b[i - d] * 0.32f;
        }

        return Wav(b, loop: true);
    }

    // ------------------------------------------------------------------ sfx
    static readonly Dictionary<string, Func<AudioStreamWav>> Makers = new()
    {
        ["shot"] = () => {
            var b = Buf(0.16); double ph = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                double f = 780 * Math.Exp(-t * 26) + 110;
                ph += f / SR;
                float s = Mathf.Sin((float)(ph * Tau)) * Mathf.Exp(-t * 22);
                s += N() * Mathf.Exp(-t * 90) * 0.7f;
                s += (float)Math.Sin(t * 60 * Tau) * Mathf.Exp(-t * 16) * 0.5f;
                b[i] = s * 0.8f;
            } return Wav(b);
        },
        ["rail"] = () => {
            var b = Buf(0.75); double ph = 0; float lp = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                double f = 240 + 1500 * Mathf.Clamp(t / 0.12f, 0f, 1f) - 400 * t;
                ph += f / SR;
                float saw = (float)(2.0 * (ph - Math.Floor(ph + 0.5)));
                lp += (saw - lp) * 0.25f;
                float env = Mathf.Exp(-t * 4.2f) * Mathf.Min(1f, t / 0.005f);
                b[i] = (lp * 0.8f + N() * 0.35f * Mathf.Exp(-t * 6f)) * env;
            } return Wav(b);
        },
        ["launch"] = () => {
            var b = Buf(0.22); double ph = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += (90 + 120 * Mathf.Exp(-t * 20)) / (double)SR;
                float env = Mathf.Exp(-t * 18);
                b[i] = (Mathf.Sin((float)(ph * Tau)) * 0.9f + N() * 0.3f) * env;
            } return Wav(b);
        },
        ["hit"] = () => {
            var b = Buf(0.09);
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                b[i] = (N() * 0.7f + Mathf.Sin(t * 900 * Tau) * 0.4f) * Mathf.Exp(-t * 70);
            } return Wav(b);
        },
        ["crit"] = () => {
            var b = Buf(0.18);
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                float s = Mathf.Sin(t * 1500 * Tau) * 0.5f + Mathf.Sin(t * 2250 * Tau) * 0.3f;
                s += N() * 0.3f;
                b[i] = s * Mathf.Exp(-t * 22);
            } return Wav(b);
        },
        ["kill"] = () => {
            var b = Buf(0.35); double ph = 0; float lp = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                double f = 420 * Mathf.Exp(-t * 9) + 50;
                ph += f / SR;
                float sq = (float)(ph % 1.0) < 0.5f ? 1f : -1f;
                lp += (sq - lp) * 0.12f;
                b[i] = (lp * 0.6f + N() * 0.55f * Mathf.Exp(-t * 12)) * Mathf.Exp(-t * 5.5f);
            } return Wav(b);
        },
        ["bigkill"] = () => {
            var b = Buf(0.8); double ph = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += (110 * Mathf.Exp(-t * 5) + 32) / (double)SR;
                float s = Mathf.Sin((float)(ph * Tau)) * Mathf.Exp(-t * 3.4f);
                s += N() * Mathf.Exp(-t * 7f) * 0.6f;
                b[i] = Soft(s * 1.4f);
            } return Wav(b);
        },
        ["explode"] = () => {
            var b = Buf(0.9); double ph = 0; float lp = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += (70 * Mathf.Exp(-t * 3) + 28) / (double)SR;
                float n = N();
                lp += (n - lp) * Mathf.Max(0.01f, 0.35f - t * 0.3f);
                float s = lp * 2.4f * Mathf.Exp(-t * 3.2f) + Mathf.Sin((float)(ph * Tau)) * 0.8f * Mathf.Exp(-t * 2.6f);
                b[i] = Soft(s * 1.3f);
            } return Wav(b);
        },
        ["dash"] = () => {
            var b = Buf(0.28); float lp = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                float cut = 0.08f + 0.5f * Mathf.Clamp(t / 0.28f, 0f, 1f);
                lp += (N() - lp) * cut;
                float env = Mathf.Sin(Mathf.Pi * Mathf.Clamp(t / 0.28f, 0f, 1f));
                b[i] = lp * env * 1.6f;
            } return Wav(b);
        },
        ["jump"] = () => {
            var b = Buf(0.14); double ph = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += (280 + 900 * t) / (double)SR;
                b[i] = Mathf.Sin((float)(ph * Tau)) * Mathf.Exp(-t * 20) * 0.7f;
            } return Wav(b);
        },
        ["land"] = () => {
            var b = Buf(0.16); double ph = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += (90 + 40 * Mathf.Exp(-t * 30)) / (double)SR;
                b[i] = (Mathf.Sin((float)(ph * Tau)) * 0.8f + N() * 0.4f) * Mathf.Exp(-t * 24);
            } return Wav(b);
        },
        ["hurt"] = () => {
            var b = Buf(0.3); double ph = 0; float lp = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += 120 / (double)SR;
                float saw = (float)(2.0 * (ph - Math.Floor(ph + 0.5)));
                lp += (saw - lp) * 0.15f;
                b[i] = Soft((lp + N() * 0.6f) * Mathf.Exp(-t * 10) * 1.6f);
            } return Wav(b);
        },
        ["death"] = () => {
            var b = Buf(1.4); double ph = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += (260 * Mathf.Exp(-t * 1.6) + 34) / (double)SR;
                float s = Mathf.Sin((float)(ph * Tau)) * 0.7f + N() * 0.35f;
                b[i] = Soft(s * Mathf.Exp(-t * 2.4f) * 1.6f);
            } return Wav(b);
        },
        ["plasma"] = () => {
            var b = Buf(0.3); double ph = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                double f = 520 - 240 * t + Mathf.Sin(t * 70) * 40;
                ph += f / SR;
                float sq = (float)(ph % 1.0) < 0.5f ? 1f : -1f;
                b[i] = sq * Mathf.Exp(-t * 10) * 0.5f;
            } return Wav(b);
        },
        ["telegraph"] = () => {
            var b = Buf(0.45); double ph = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += (380 + 700 * t) / (double)SR;
                float env = Mathf.Min(1f, t / 0.05f) * Mathf.Clamp((0.45f - t) / 0.1f, 0f, 1f);
                b[i] = Mathf.Sin((float)(ph * Tau)) * env * 0.35f;
            } return Wav(b);
        },
        ["portal"] = () => {
            var b = Buf(0.6); double ph = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += (180 + 300 * Mathf.Sin(t * 9)) / (double)SR;
                float env = Mathf.Sin(Mathf.Pi * Mathf.Clamp(t / 0.6f, 0f, 1f));
                b[i] = (Mathf.Sin((float)(ph * Tau)) * 0.5f + N() * 0.3f) * env;
            } return Wav(b);
        },
        ["spawn"] = () => {
            var b = Buf(0.55); double ph = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += (55 + 140 * Mathf.Exp(-t * 4)) / (double)SR;
                b[i] = (Mathf.Sin((float)(ph * Tau)) * 0.8f + N() * 0.2f) * Mathf.Exp(-t * 5) * 0.7f;
            } return Wav(b);
        },
        ["pad"] = () => {
            var b = Buf(0.45); double ph = 0; float lp = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += (250 + 1400 * Mathf.Clamp(t / 0.4f, 0f, 1f)) / (double)SR;
                float sq = (float)(ph % 1.0) < 0.5f ? 1f : -1f;
                lp += (sq - lp) * 0.2f;
                b[i] = lp * Mathf.Exp(-t * 6) * 0.5f;
            } return Wav(b);
        },
        ["swap"] = () => {
            var b = Buf(0.1);
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                b[i] = (N() * 0.6f + Mathf.Sin(t * 1800 * Tau) * 0.4f) * Mathf.Exp(-t * 60);
            } return Wav(b);
        },
        ["ready"] = () => {
            var b = Buf(0.5);
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                float s = 0;
                if (t < 0.18f) s = Mathf.Sin(t * 880 * Tau) * Mathf.Exp(-t * 12);
                else s = Mathf.Sin((t - 0.18f) * 1320 * Tau) * Mathf.Exp(-(t - 0.18f) * 9) * 0.8f;
                b[i] = s * 0.5f;
            } return Wav(b);
        },
        ["pickup"] = () => {
            var b = Buf(0.4);
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                float s = Mathf.Sin(t * 660 * Tau) * Mathf.Exp(-t * 9) * 0.4f;
                s += Mathf.Sin(t * 990 * Tau) * Mathf.Exp(-t * 8) * 0.3f;
                s += Mathf.Sin(t * 1320 * Tau) * Mathf.Exp(-t * 7) * 0.2f;
                b[i] = s;
            } return Wav(b);
        },
        ["wave"] = () => {
            var b = Buf(1.0); double ph = 0; double ph2 = 0;
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                ph += (110 + Mathf.Sin(t * 24) * 3) / (double)SR;
                ph2 += (165 + Mathf.Sin(t * 24) * 4) / (double)SR;
                float saw = (float)(2.0 * (ph - Math.Floor(ph + 0.5)));
                float saw2 = (float)(2.0 * (ph2 - Math.Floor(ph2 + 0.5)));
                float env = Mathf.Min(1f, t / 0.05f) * Mathf.Exp(-t * 1.8f);
                b[i] = Soft((saw + saw2) * env * 0.8f);
            } return Wav(b);
        },
        ["clear"] = () => {
            var b = Buf(1.1);
            double[] notes = { 440, 554.37, 659.25, 880 };
            for (int n = 0; n < notes.Length; n++) {
                int at = At(n * 0.09);
                for (int i = 0; i < At(0.7) && at + i < b.Length; i++) {
                    float t = i / (float)SR;
                    b[at + i] += Mathf.Sin(t * (float)notes[n] * Mathf.Tau) * Mathf.Exp(-t * 5) * 0.3f;
                }
            } return Wav(b);
        },
        ["ui"] = () => {
            var b = Buf(0.08);
            for (int i = 0; i < b.Length; i++) {
                float t = i / (float)SR;
                b[i] = Mathf.Sin(t * 1200 * Mathf.Tau) * Mathf.Exp(-t * 50) * 0.4f;
            } return Wav(b);
        },
    };

    static readonly Dictionary<string, AudioStreamWav> Cache = new();

    public static AudioStreamWav Get(string name)
    {
        if (Cache.TryGetValue(name, out var s)) return s;
        if (!Makers.TryGetValue(name, out var maker)) return null;
        s = maker();
        Cache[name] = s;
        return s;
    }

    static AudioStreamWav[] _stems;

    public static AudioStreamWav Stem(int i)
    {
        _stems ??= new[] { MusicStem(0), MusicStem(1), MusicStem(2) };
        return _stems[i];
    }
}

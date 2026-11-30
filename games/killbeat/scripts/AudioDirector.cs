using Godot;
using System;

namespace Killbeat;

/// <summary>Music stems, pooled SFX, beat clock.</summary>
public partial class AudioDirector : Node
{
    public float BeatPulse;
    public float BeatPhase;
    public bool MusicOn;

    AudioStreamPlayer _drums, _bass, _lead;
    readonly AudioStreamPlayer[] _pool2 = new AudioStreamPlayer[14];
    readonly AudioStreamPlayer3D[] _pool3 = new AudioStreamPlayer3D[20];
    int _i2, _i3;
    double _clock;
    float _intensity = 0.6f;
    float _musicScale = 0.55f;
    float _targetMusic = 0.55f;
    bool _stopped;

    public override void _Ready()
    {
        G.Audio = this;
        for (int i = 0; i < _pool2.Length; i++)
        {
            _pool2[i] = new AudioStreamPlayer();
            AddChild(_pool2[i]);
        }
        for (int i = 0; i < _pool3.Length; i++)
        {
            _pool3[i] = new AudioStreamPlayer3D
            {
                UnitSize = 7f,
                MaxDistance = 80f,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
            };
            AddChild(_pool3[i]);
        }

        _drums = new AudioStreamPlayer { Stream = Synth.Stem(0), VolumeDb = -60f };
        _bass = new AudioStreamPlayer { Stream = Synth.Stem(1), VolumeDb = -60f };
        _lead = new AudioStreamPlayer { Stream = Synth.Stem(2), VolumeDb = -60f };
        AddChild(_drums);
        AddChild(_bass);
        AddChild(_lead);
        StartMusic();
    }

    void DumpAudio()
    {
        for (int i = 0; i < 3; i++) WriteWav($"res://shots/stem{i}.wav", Synth.Stem(i));
        foreach (var n in new[] { "shot", "rail", "kill", "explode", "dash", "hurt", "wave", "clear", "ready", "pickup", "spawn", "portal" })
        {
            var s = Synth.Get(n);
            if (s != null) WriteWav($"res://shots/sfx_{n}.wav", s);
        }
        GD.Print("[AUDIO] dumps written to res://shots");
    }

    static void WriteWav(string path, AudioStreamWav w)
    {
        var data = w.Data;
        var ms = new System.IO.MemoryStream();
        var bw = new System.IO.BinaryWriter(ms);
        bw.Write("RIFF"u8.ToArray());
        bw.Write(36 + data.Length);
        bw.Write("WAVE"u8.ToArray());
        bw.Write("fmt "u8.ToArray());
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)(w.Stereo ? 2 : 1));
        bw.Write(w.MixRate);
        bw.Write(w.MixRate * (w.Stereo ? 2 : 1) * 2);
        bw.Write((short)((w.Stereo ? 2 : 1) * 2));
        bw.Write((short)16);
        bw.Write("data"u8.ToArray());
        bw.Write(data.Length);
        bw.Write(data);
        bw.Flush();
        using var f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        f?.StoreBuffer(ms.ToArray());
    }

    public void StartMusic()
    {
        _clock = 0;
        MusicOn = true;
        if (!_drums.Playing) _drums.Play();
        if (!_bass.Playing) _bass.Play();
        if (!_lead.Playing) _lead.Play();
    }

    public void OnRunStart()
    {
        _targetMusic = 1f;
        StartMusic();
    }

    public void SetIntensity(float v) => _intensity = Mathf.Clamp(v, 0f, 1f);

    public void SetTimeStop(bool on)
    {
        _stopped = on;
        float p = on ? 0.62f : 1f;
        _drums.PitchScale = p;
        _bass.PitchScale = p;
        _lead.PitchScale = p;
    }

    public void PlaySfx(string name, float vol = 1f, float pitch = 1f)
    {
        var s = Synth.Get(name);
        if (s == null) return;
        var p = _pool2[_i2++ % _pool2.Length];
        p.Stream = s;
        p.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.001f, vol));
        p.PitchScale = pitch;
        p.Play();
    }

    public void PlaySfxAt(string name, Vector3 pos, float vol = 1f, float pitch = 1f)
    {
        var s = Synth.Get(name);
        if (s == null) return;
        var p = _pool3[_i3++ % _pool3.Length];
        p.Stream = s;
        p.GlobalPosition = pos;
        p.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.001f, vol));
        p.PitchScale = pitch;
        p.Play();
    }

    public static void Play(string name, float vol = 1f, float pitch = 1f) =>
        G.Audio?.PlaySfx(name, vol, pitch);

    public static void PlayAt(string name, Vector3 pos, float vol = 1f, float pitch = 1f) =>
        G.Audio?.PlaySfxAt(name, pos, vol, pitch);

    public override void _Process(double delta)
    {
        if (!MusicOn) return;
        _clock += delta;
        BeatPhase = (float)(_clock / Synth.Spb % 1.0);
        BeatPulse = Mathf.Exp(-BeatPhase * 5.2f);

        _musicScale = U.Damp(_musicScale, _targetMusic, 3f, (float)delta);
        _drums.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.001f, 0.55f * _musicScale));
        _bass.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.001f, (0.20f + _intensity * 0.08f) * _musicScale));
        _lead.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.001f, (0.10f + _intensity * 0.14f) * _musicScale));
        if (_stopped) _lead.VolumeDb -= 2f;
    }
}

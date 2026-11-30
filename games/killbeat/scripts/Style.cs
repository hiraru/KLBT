using Godot;
using System;

namespace Killbeat;

/// <summary>Heat, combo multiplier and the DROP meter.</summary>
public partial class Style : Node
{
    public float Heat;
    public float Mult = 1f;
    public float Drop;
    public float KillTimer;
    public int Combo;
    public bool DropReady => Drop >= 100f;
    public float BeatPulse;

    float _idle;
    bool _readySaid;

    public override void _Ready()
    {
        G.Style = this;
        SetProcess(true);
    }

    public void Reset()
    {
        Heat = 0f;
        Mult = 1f;
        Drop = 0f;
        KillTimer = 0f;
        Combo = 0;
        _readySaid = false;
    }

    public string Rank => Heat switch
    {
        >= 92f => "SSS",
        >= 78f => "SS",
        >= 60f => "S",
        >= 42f => "A",
        >= 26f => "B",
        >= 12f => "C",
        _ => "D",
    };

    public Color RankColor => Heat switch
    {
        >= 78f => Pal.Magenta,
        >= 60f => Pal.Orange,
        >= 42f => Pal.Lime,
        >= 26f => Pal.Cyan,
        _ => new Color(0.5f, 0.45f, 0.6f),
    };

    public string RankWord => Heat switch
    {
        >= 92f => "GODLIKE",
        >= 78f => "INSANE",
        >= 60f => "SICK",
        >= 42f => "HOT",
        >= 26f => "LIT",
        >= 12f => "WARM",
        _ => "COLD",
    };

    public void OnShot(bool crit)
    {
        Drop = Mathf.Min(100f, Drop + (crit ? 0.9f : 0.1f));
        Heat = Mathf.Min(100f, Heat + 0.1f);
        _idle = 0f;
    }

    public void OnHit(bool crit, bool rail)
    {
        Heat = Mathf.Min(100f, Heat + (crit ? 1.8f : 0.6f) + (rail ? 1f : 0f));
        Drop = Mathf.Min(100f, Drop + (crit ? 1.6f : 0.45f));
        _idle = 0f;
    }

    public float OnKill(Enemy e)
    {
        Combo++;
        KillTimer = 3.4f;
        _idle = 0f;
        Mult = Mathf.Min(9f, Mult + 0.5f);
        Drop = Mathf.Min(100f, Drop + (G.TimeStopped ? 14f : 9f));
        Heat = Mathf.Min(100f, Heat + (e.Type == Enemy.Kind.Brute ? 16f : 8f));
        return Mult;
    }

    public void OnHurt()
    {
        Heat *= 0.6f;
        Mult = Mathf.Max(1f, Mult - 1f);
        KillTimer = 0f;
        Combo = 0;
        _idle = 0f;
    }

    public void OnDeath()
    {
        KillTimer = 0f;
        Combo = 0;
    }

    public void ConsumeDrop()
    {
        Drop = 0f;
        _readySaid = false;
    }

    public void ShowKill(Enemy e, int gained, float mult)
    {
        G.Hud?.KillPopup(e, gained, mult);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _idle += dt;
        KillTimer = Mathf.Max(0f, KillTimer - dt);

        if (KillTimer <= 0f)
        {
            Combo = 0;
            Mult = Mathf.MoveToward(Mult, 1f, dt * 0.9f);
            if (_idle > 2.2f) Heat = Mathf.Max(0f, Heat - 15f * dt);
        }

        if (!G.TimeStopped && _idle > 4f) Drop = Mathf.Max(0f, Drop - 1.2f * dt);

        if (DropReady && !_readySaid)
        {
            _readySaid = true;
            HUD.Toast("DROP READY // Q", Pal.Lime);
            if (G.Audio != null) AudioDirector.Play("ready", 0.6f, 1f);
        }
        if (Drop < 6f) _readySaid = false;

        if (G.Audio != null) BeatPulse = G.Audio.BeatPulse;
    }
}

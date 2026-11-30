using Godot;
using System;
using System.Collections.Generic;

namespace Killbeat;

/// <summary>Wave director. Spawns through neon portals, drips enemies, never stops.</summary>
public partial class Director : Node
{
    class SpawnItem
    {
        public Enemy.Kind Kind;
        public Vector3 Pos;
        public float At;
        public bool Told;
    }

    public int Wave;
    public readonly List<Enemy> Alive = new();
    readonly List<SpawnItem> _queue = new();
    bool _running;
    bool _intermission;
    float _interT;
    int _basePoints;

    public int Remaining => Alive.Count + _queue.Count;

    public void StartRun()
    {
        Wave = 0;
        Alive.Clear();
        _queue.Clear();
        _running = true;
        _intermission = true;
        _interT = 0.7f;
        _basePoints = 0;
    }

    public void Stop() => _running = false;

    public override void _Process(double delta)
    {
        if (!_running || G.Main.State != Main.GameState.Playing) return;
        float dt = (float)delta;

        for (int i = Alive.Count - 1; i >= 0; i--)
            if (!GodotObject.IsInstanceValid(Alive[i]) || !Alive[i].Alive) Alive.RemoveAt(i);

        if (_intermission)
        {
            _interT -= dt;
            if (_interT <= 0f) NextWave();
            return;
        }

        for (int i = _queue.Count - 1; i >= 0; i--)
        {
            var s = _queue[i];
            if (!s.Told && _timeToSpawn(s) < 0.6f)
            {
                s.Told = true;
                FX.Ring(s.Pos + Vector3.Up * 0.05f, Pal.Magenta, 2.4f, 0.55f);
                AudioDirector.PlayAt("portal", s.Pos, 0.55f, U.Rand(0.9f, 1.1f));
            }
            if (_timeToSpawn(s) <= 0f && Alive.Count < 14)
            {
                Spawn(s.Kind, s.Pos);
                _queue.RemoveAt(i);
            }
        }

        if (_queue.Count == 0 && Alive.Count == 0) EndWave();
    }

    float _timeToSpawn(SpawnItem s) => s.At - (float)Time.GetTicksMsec() / 1000f;

    public override void _Ready()
    {
        SetProcess(true);
    }

    void NextWave()
    {
        Wave++;
        G.Wave = Wave;
        var list = Compose(Wave);
        float now = (float)Time.GetTicksMsec() / 1000f;
        for (int i = 0; i < list.Count; i++)
        {
            var kind = list[i];
            var pos = G.Arena.SpawnPoints[(i * 3 + Wave) % G.Arena.SpawnPoints.Count] + new Vector3(U.Rand(-1.1f, 1.1f), 0, U.Rand(-1.1f, 1.1f));
            _queue.Add(new SpawnItem { Kind = kind, Pos = pos, At = now + 0.8f + i * 0.26f });
        }

        _intermission = false;
        string sub = Wave switch
        {
            1 => "ПЕРВАЯ КРОВЬ",
            2 => "ОНИ УЧАТСЯ",
            3 => "ДЕРЖИ ТЕМП",
            4 => "ТЯЖЕЛО",
            5 => "НЕ ОСТАНАВЛИВАЙСЯ",
            _ => "ДАЛЬШЕ — БОЛЬШЕ",
        };
        G.Hud.Banner($"WAVE {Wave}", sub, Wave % 2 == 0 ? Pal.Magenta : Pal.Cyan);
        AudioDirector.Play("wave", 0.9f, 1f);
        G.Audio?.SetIntensity(Mathf.Clamp(0.35f + Wave * 0.08f, 0f, 1f));
    }

    void EndWave()
    {
        _intermission = true;
        _interT = 2.4f;
        int bonus = Wave * 300;
        G.Score += bonus;
        G.Hud.Banner("WAVE CLEARED", $"+{bonus} // СЛЕДУЮЩАЯ ВОЛНА", Pal.Lime);
        AudioDirector.Play("clear", 0.9f, 1f);
        if (G.Player != null && G.Player.Alive)
            Pickup.SpawnHealth(new Vector3(U.Rand(-4f, 4f), 1.6f, U.Rand(-4f, 4f)));
    }

    static List<Enemy.Kind> Compose(int w)
    {
        var l = new List<Enemy.Kind>();
        int c, s, b;
        if (w <= 1) { c = 5; s = 0; b = 0; }
        else if (w == 2) { c = 5; s = 1; b = 0; }
        else if (w == 3) { c = 6; s = 2; b = 0; }
        else if (w == 4) { c = 7; s = 2; b = 1; }
        else if (w == 5) { c = 8; s = 3; b = 1; }
        else if (w == 6) { c = 9; s = 3; b = 2; }
        else if (w == 7) { c = 10; s = 4; b = 2; }
        else if (w == 8) { c = 10; s = 4; b = 3; }
        else { c = 10 + w / 2; s = 4 + w / 3; b = 3 + w / 4; }

        c = Mathf.Min(c, 20);
        s = Mathf.Min(s, 8);
        b = Mathf.Min(b, 6);

        for (int i = 0; i < c; i++) l.Add(Enemy.Kind.Crawler);
        for (int i = 0; i < s; i++) l.Add(Enemy.Kind.Spitter);
        for (int i = 0; i < b; i++) l.Add(Enemy.Kind.Brute);

        // shuffle
        for (int i = l.Count - 1; i > 0; i--)
        {
            int j = (int)(GD.Randi() % (uint)(i + 1));
            (l[i], l[j]) = (l[j], l[i]);
        }
        return l;
    }

    void Spawn(Enemy.Kind kind, Vector3 pos)
    {
        var e = Enemy.Make(kind, pos, 1f + (Wave - 1) * 0.10f, Mathf.Min(1.35f, 1f + (Wave - 1) * 0.025f));
        G.Main.World.AddChild(e);
        Alive.Add(e);
        AudioDirector.PlayAt("spawn", pos, 0.7f, U.Rand(0.85f, 1.1f));
        FX.Ring(pos + Vector3.Up * 0.1f, kind == Enemy.Kind.Brute ? Pal.Red : Pal.Magenta, 1.8f, 0.4f);
    }

    public void OnEnemyDied(Enemy e)
    {
        Alive.Remove(e);
        if (_running && Alive.Count == 0 && _queue.Count == 0 && !_intermission)
            EndWave();
    }
}

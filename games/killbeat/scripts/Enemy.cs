using Godot;
using System;
using System.Collections.Generic;

namespace Killbeat;

/// <summary>Three flavours of thing that wants you dead.</summary>
public partial class Enemy : CharacterBody3D
{
    public enum Kind { Crawler, Spitter, Brute }

    public Kind Type = Kind.Crawler;
    public float Health = 30f;
    public float MaxHealth = 30f;
    public float Speed = 7.5f;
    public float BodyRadius = 0.55f;
    public float CoreHeight = 0.6f;
    public float CoreRadius = 0.45f;
    public float Damage = 12f;
    public float Mass = 1f;
    public int Points = 100;
    public bool Alive = true;
    public Color Tint = Pal.Magenta;
    public Node3D Visual;

    float _attackCd, _windup, _lunge, _hitStun, _flash, _bobT, _strafeT, _strafe;
    Vector3 _lungeDir;
    StandardMaterial3D _bodyMat, _eyeMat;
    Color _bodyBase, _eyeBase;
    List<MatFx> _flashMats = new();

    class MatFx
    {
        public StandardMaterial3D Mat;
        public Color Emit;
        public float Energy;
        public bool Enabled;
    }
    List<MeshInstance3D> _spinners = new();
    float _baseY;
    bool _hover;
    float _avoidSign;
    float _stuckT;

    public Vector3 CorePos => GlobalPosition + Vector3.Up * CoreHeight;

    public static Enemy Make(Kind kind, Vector3 floorPos, float hpScale, float speedScale)
    {
        var e = new Enemy { Type = kind };
        switch (kind)
        {
            case Kind.Crawler:
                e.Health = e.MaxHealth = 30f * hpScale;
                e.Speed = 7.4f * speedScale;
                e.Points = 100;
                e.Tint = Pal.Orange;
                e.CoreHeight = 0.55f;
                e.CoreRadius = 0.42f;
                e.BodyRadius = 0.62f;
                e.Damage = 12f;
                e.Mass = 1f;
                break;
            case Kind.Spitter:
                e.Health = e.MaxHealth = 40f * hpScale;
                e.Speed = 4.2f * speedScale;
                e.Points = 160;
                e.Tint = Pal.Purple;
                e.CoreHeight = 0f;
                e.CoreRadius = 0.55f;
                e.BodyRadius = 0.6f;
                e.Damage = 11f;
                e.Mass = 0.8f;
                e._hover = true;
                break;
            case Kind.Brute:
                e.Health = e.MaxHealth = 175f * hpScale;
                e.Speed = 3.7f * speedScale;
                e.Points = 450;
                e.Tint = Pal.Red;
                e.CoreHeight = 1.5f;
                e.CoreRadius = 0.6f;
                e.BodyRadius = 1.12f;
                e.Damage = 26f;
                e.Mass = 3.2f;
                break;
        }
        e.Position = floorPos + Vector3.Up * (kind == Kind.Spitter ? 2.7f : 0.06f);
        return e;
    }

    public override void _Ready()
    {
        CollisionLayer = 4;
        CollisionMask = 1;
        AddToGroup("enemies");

        float radius, height, yOff;
        switch (Type)
        {
            case Kind.Crawler: radius = 0.5f; height = 1.35f; yOff = 0.675f; break;
            case Kind.Spitter: radius = 0.58f; height = 1.25f; yOff = 0f; break;
            default: radius = 1.05f; height = 2.9f; yOff = 1.45f; break;
        }
        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = radius, Height = height },
            Position = new Vector3(0, yOff, 0),
        });

        BuildVisual();
        if (Type == Kind.Crawler) Visual.Scale = Vector3.One * 1.18f;
        _baseY = GlobalPosition.Y;
        _avoidSign = GD.Randf() > 0.5f ? 1f : -1f;
    }

    // ------------------------------------------------------------------ look
    void BuildVisual()
    {
        Visual = new Node3D();
        AddChild(Visual);

        string model = Type switch
        {
            Kind.Crawler => "res://assets/models/crawler.glb",
            Kind.Spitter => "res://assets/models/spitter.glb",
            _ => "res://assets/models/brute.glb",
        };
        if (ResourceLoader.Exists(model))
        {
            var scene = GD.Load<PackedScene>(model);
            var inst = scene.Instantiate<Node3D>();
            Visual.AddChild(inst);
            if (Type == Kind.Crawler) Visual.Scale = Vector3.One * 1.22f;
            if (Type == Kind.Brute) Visual.Scale = Vector3.One * 1.1f;
            TrackModel(inst);
            return;
        }

        _bodyBase = new Color(0.08f, 0.05f, 0.11f);
        _eyeBase = Tint;
        _bodyMat = M.Solid(_bodyBase, 0.4f, 0.5f, 0.05f);
        _bodyMat.EmissionEnabled = true;
        _eyeMat = M.Neon(_eyeBase, 3.5f);

        switch (Type)
        {
            case Kind.Crawler: BuildCrawler(); break;
            case Kind.Spitter: BuildSpitter(); break;
            default: BuildBrute(); break;
        }
        if (_bodyMat != null)
        {
            Track(_bodyMat);
            Track(_eyeMat);
        }
    }

    void TrackModel(Node node)
    {
        foreach (var m in ModelStyle.Apply(node, Tint))
            Track(m);
    }

    void Track(StandardMaterial3D m)
    {
        _flashMats.Add(new MatFx
        {
            Mat = m,
            Emit = m.Emission,
            Energy = m.EmissionEnergyMultiplier,
            Enabled = m.EmissionEnabled,
        });
    }

    void BuildCrawler()
    {
        Part(M.Box(0.95f, 0.55f, 1.25f), new Vector3(0, 0.62f, 0), Vector3.Zero, _bodyMat);
        Part(M.Box(0.75f, 0.35f, 0.5f), new Vector3(0, 0.85f, -0.65f), new Vector3(-12, 0, 0), _bodyMat);
        Part(M.Ball(0.16f, 10), new Vector3(0, 0.88f, -0.9f), Vector3.Zero, _eyeMat);
        Part(M.Box(0.08f, 0.08f, 0.4f), new Vector3(0.3f, 1.0f, -0.2f), new Vector3(0, 0, -20), _eyeMat);
        Part(M.Box(0.08f, 0.08f, 0.4f), new Vector3(-0.3f, 1.0f, -0.2f), new Vector3(0, 0, 20), _eyeMat);
        for (int i = 0; i < 4; i++)
        {
            float sx = i % 2 == 0 ? 1 : -1;
            float sz = i < 2 ? 1 : -1;
            Part(M.Box(0.14f, 0.55f, 0.14f), new Vector3(sx * 0.48f, 0.3f, sz * 0.42f), new Vector3(sz * 18, 0, -sx * 16), _bodyMat);
        }
    }

    void BuildSpitter()
    {
        Part(M.Ball(0.52f, 14), Vector3.Zero, Vector3.Zero, _bodyMat);
        Part(M.Ball(0.3f, 12), new Vector3(0, 0, -0.42f), Vector3.Zero, _eyeMat);
        var ring = Part(M.Torus(0.72f, 0.82f, 24, 3), Vector3.Zero, new Vector3(20, 0, 15), _eyeMat);
        _spinners.Add(ring);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.Tau / 3f;
            var shard = Part(M.Box(0.14f, 0.14f, 0.7f),
                new Vector3(Mathf.Cos(a) * 0.9f, 0, Mathf.Sin(a) * 0.9f),
                new Vector3(0, -Mathf.RadToDeg(a), 0), _eyeMat);
            _spinners.Add(shard);
        }
    }

    void BuildBrute()
    {
        Part(M.Box(1.7f, 1.5f, 1.05f), new Vector3(0, 1.55f, 0), Vector3.Zero, _bodyMat);
        Part(M.Box(1.95f, 0.55f, 1.1f), new Vector3(0, 2.25f, 0), Vector3.Zero, _bodyMat);
        Part(M.Box(0.65f, 0.6f, 0.65f), new Vector3(0, 2.85f, -0.1f), Vector3.Zero, _bodyMat);
        Part(M.Ball(0.16f, 10), new Vector3(0, 2.9f, -0.42f), Vector3.Zero, _eyeMat);
        Part(M.Box(0.16f, 1.0f, 0.16f), new Vector3(0, 1.55f, -0.56f), Vector3.Zero, _eyeMat);
        Part(M.Box(1.2f, 0.14f, 0.14f), new Vector3(0, 1.2f, -0.56f), Vector3.Zero, _eyeMat);
        for (int i = 0; i < 2; i++)
        {
            float sx = i == 0 ? 1 : -1;
            Part(M.Box(0.5f, 1.35f, 0.5f), new Vector3(sx * 1.05f, 1.45f, 0), new Vector3(0, 0, sx * 6), _bodyMat);
            Part(M.Box(0.6f, 0.45f, 0.62f), new Vector3(sx * 1.15f, 0.78f, 0), Vector3.Zero, _eyeMat);
            Part(M.Box(0.62f, 1.2f, 0.62f), new Vector3(sx * 0.5f, 0.6f, 0), new Vector3(0, 0, sx * 4), _bodyMat);
        }
    }

    MeshInstance3D Part(Mesh mesh, Vector3 pos, Vector3 rotDeg, Material mat)
    {
        var mi = new MeshInstance3D { Mesh = mesh, Position = pos, RotationDegrees = rotDeg, MaterialOverride = mat };
        Visual.AddChild(mi);
        return mi;
    }

    // ------------------------------------------------------------------ AI
    public override void _PhysicsProcess(double delta)
    {
        if (!Alive) return;
        float dt = (float)delta;
        _bobT += dt;
        _flash = Mathf.Max(0f, _flash - dt * 7f);
        UpdateFlash();

        if (_spinners.Count > 0)
        {
            foreach (var s in _spinners)
                if (GodotObject.IsInstanceValid(s)) s.RotateY(dt * 3.5f);
        }

        if (G.TimeStopped)
        {
            Velocity = Vector3.Zero;
            return;
        }
        if (G.Main.State != Main.GameState.Playing) return;
        if (G.Player == null || !G.Player.Alive) return;

        var player = G.Player;
        Vector3 toP = player.GlobalPosition - GlobalPosition;
        float dist = toP.Flat().Length();
        Vector3 dir = toP.Flat().Normalized();

        if (_hitStun > 0f)
        {
            _hitStun -= dt;
            ApplyGravity(dt);
            MoveAndSlide();
            return;
        }

        float dy = player.GlobalPosition.Y - GlobalPosition.Y;
        _stuckT += dt;
        if (dist < 16f && dy < 1.2f) _stuckT = 0f;
        if (_stuckT > (Type == Kind.Brute ? 11f : 7f))
        {
            PhaseToPlayer(player);
            _stuckT = 0f;
        }

        _attackCd = Mathf.Max(0f, _attackCd - dt);
        switch (Type)
        {
            case Kind.Crawler: AiCrawler(dt, player, toP, dist, dir); break;
            case Kind.Spitter: AiSpitter(dt, player, toP, dist, dir); break;
            default: AiBrute(dt, player, toP, dist, dir); break;
        }

        ApplyGravity(dt);
        MoveAndSlide();
        Face(dir);
    }

    void ApplyGravity(float dt)
    {
        if (_hover)
        {
            float hoverY = _baseY + Mathf.Sin(_bobT * 1.8f) * 0.18f;
            float vy = (hoverY - GlobalPosition.Y) * 4f;
            Velocity = new Vector3(Velocity.X, Mathf.Clamp(vy, -3f, 3f), Velocity.Z);
        }
        else
        {
            Velocity = Velocity.WithY(Velocity.Y - Player.Gravity * dt);
        }
    }

    void Face(Vector3 dir)
    {
        if (Visual == null || dir.LengthSquared() < 0.001f) return;
        float target = Mathf.Atan2(dir.X, dir.Z) + Mathf.Pi;
        float cur = Visual.Rotation.Y;
        Visual.Rotation = new Vector3(0, Mathf.LerpAngle(cur, target, 0.2f), 0);
        if (Type == Kind.Crawler) Visual.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_bobT * 14f)) * 0.06f, 0);
        if (Type == Kind.Brute) Visual.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_bobT * 5f)) * 0.09f, 0);
    }

    void AiCrawler(float dt, Player player, Vector3 toP, float dist, Vector3 dir)
    {
        Vector3 move = Vector3.Zero;
        if (_windup > 0f)
        {
            _windup -= dt;
            if (_windup <= 0f) { _lunge = 0.26f; _lungeDir = dir; _attackCd = 1.35f; }
            move = -dir * 1.2f;
        }
        else if (_lunge > 0f)
        {
            _lunge -= dt;
            move = _lungeDir * 23f;
            if (dist < 1.9f && Mathf.Abs(player.GlobalPosition.Y - GlobalPosition.Y) < 2.0f)
            {
                player.TakeDamage(Damage, GlobalPosition);
                player.Velocity += _lungeDir.Flat() * 7f + Vector3.Up * 2f;
                _lunge = 0f;
                _attackCd = 1.1f;
            }
        }
        else
        {
            move = Steer(dir) * Speed;
            if (dist < 7f && _attackCd <= 0f)
            {
                _windup = 0.34f;
                AudioDirector.PlayAt("telegraph", GlobalPosition, 0.5f, 1.3f);
                FX.Ring(GlobalPosition + Vector3.Up * 0.6f, Pal.Orange, 0.8f, 0.3f);
            }
        }
        move += Separation();
        Velocity = new Vector3(move.X, Velocity.Y, move.Z);
    }

    void AiSpitter(float dt, Player player, Vector3 toP, float dist, Vector3 dir)
    {
        Vector3 move;
        if (dist > 16f) move = Steer(dir) * Speed;
        else if (dist < 9f) move = Steer(-dir) * Speed * 1.1f;
        else
        {
            _strafeT -= dt;
            if (_strafeT <= 0f) { _strafe = U.Rand(-1, 1) > 0 ? 1 : -1; _strafeT = U.Rand(0.8f, 2f); }
            Vector3 side = new Vector3(-dir.Z, 0, dir.X) * _strafe;
            move = side * Speed * 0.8f;
        }
        move += Separation();
        Velocity = new Vector3(move.X, Velocity.Y, move.Z);

        if (_windup > 0f)
        {
            _windup -= dt;
            if (_eyeMat != null) _eyeMat.EmissionEnergyMultiplier = 7f;
            if (_windup <= 0f)
            {
                Vector3 origin = CorePos;
                Vector3 aim = (player.GlobalPosition + Vector3.Up * 1.1f - origin).Normalized();
                for (int i = -1; i <= 1; i++)
                {
                    var p = new Plasma
                    {
                        Position = origin,
                        Velocity = aim.Rotated(Vector3.Up, i * 0.07f) * 17f,
                        Damage = Damage,
                    };
                    G.Main.World.AddChild(p);
                }
                AudioDirector.PlayAt("plasma", GlobalPosition, 0.6f, 1f);
                if (_eyeMat != null) _eyeMat.EmissionEnergyMultiplier = 3.5f;
            }
        }
        else if (_attackCd <= 0f && dist < 26f)
        {
            _windup = 0.55f;
            _attackCd = 2.3f;
            AudioDirector.PlayAt("telegraph", GlobalPosition, 0.5f, 0.9f);
        }
    }

    void AiBrute(float dt, Player player, Vector3 toP, float dist, Vector3 dir)
    {
        Vector3 move = Vector3.Zero;
        if (_windup > 0f)
        {
            _windup -= dt;
            move = Vector3.Zero;
            if (_windup <= 0f)
            {
                // slam
                FX.Ring(GlobalPosition + Vector3.Up * 0.2f, Pal.Red, 4.5f, 0.4f);
                FX.Dust(GlobalPosition, 20);
                G.Main.RequestHitstop(70f);
                G.PlayerTrauma(0.6f);
                AudioDirector.PlayAt("slam", GlobalPosition, 1f, 0.8f);
                if (GlobalPosition.DistanceTo(player.GlobalPosition) < 4.6f)
                    player.TakeDamage(Damage, GlobalPosition);
            }
        }
        else
        {
            move = Steer(dir) * Speed;
            if (dist < 4.2f && _attackCd <= 0f)
            {
                _windup = 0.72f;
                _attackCd = 2.1f;
                AudioDirector.PlayAt("roar", GlobalPosition, 0.9f, 0.8f);
            }
        }
        move += Separation() * 0.7f;
        Velocity = new Vector3(move.X, Velocity.Y, move.Z);
    }

    void PhaseToPlayer(Player player)
    {
        float a = U.Rand(0, Mathf.Tau);
        bool vertical = player.GlobalPosition.Y - GlobalPosition.Y > 1.2f;
        float rad = vertical ? U.Rand(1.4f, 2.4f) : U.Rand(9f, 13f);
        Vector3 target = player.GlobalPosition + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rad;
        Vector3 flat = target.Flat();
        if (flat.Length() > 22.5f) flat = flat.Normalized() * 22.5f;
        float y = vertical ? player.GlobalPosition.Y + 0.08f : (_hover ? 2.7f : 0.08f);
        target = new Vector3(flat.X, y, flat.Z);

        FX.Ring(GlobalPosition + Vector3.Up * 0.5f, Tint, 2.2f, 0.4f);
        GlobalPosition = target;
        Velocity = Vector3.Zero;
        FX.Ring(target + Vector3.Up * 0.5f, Tint, 2.2f, 0.4f);
        AudioDirector.PlayAt("portal", target, 0.7f, 0.9f);
    }

    Vector3 Steer(Vector3 dir)
    {
        Vector3 outward = GlobalPosition.Flat();
        if (outward.Length() > 24f) dir = (dir - outward.Normalized() * 1.2f).Normalized();

        var q = PhysicsRayQueryParameters3D.Create(
            GlobalPosition + Vector3.Up * 0.7f,
            GlobalPosition + Vector3.Up * 0.7f + dir * 1.5f, 1);
        q.Exclude = new Godot.Collections.Array<Rid> { GetRid() };
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (hit.Count > 0)
        {
            var n = (Vector3)hit["normal"];
            Vector3 side = new Vector3(-n.Z, 0, n.X) * _avoidSign;
            return (side + dir * 0.35f).Normalized();
        }
        return dir;
    }

    Vector3 Separation()
    {
        Vector3 push = Vector3.Zero;
        foreach (var n in GetTree().GetNodesInGroup("enemies"))
        {
            if (n is not Enemy other || other == this || !other.Alive) continue;
            Vector3 d = GlobalPosition - other.GlobalPosition;
            d.Y = 0;
            float min = BodyRadius + other.BodyRadius + 0.35f;
            float l = d.Length();
            if (l < min && l > 0.001f) push += d.Normalized() * (min - l) * 1.6f;
        }
        return push;
    }

    void UpdateFlash()
    {
        foreach (var f in _flashMats)
        {
            if (_flash > 0.01f)
            {
                f.Mat.EmissionEnabled = true;
                f.Mat.Emission = Colors.White;
                f.Mat.EmissionEnergyMultiplier = Mathf.Lerp(f.Energy, 4.5f, _flash);
            }
            else
            {
                f.Mat.EmissionEnabled = f.Enabled;
                f.Mat.Emission = f.Emit;
                f.Mat.EmissionEnergyMultiplier = f.Energy;
            }
        }
    }

    // ------------------------------------------------------------------ damage
    public bool IsCore(Vector3 point) => point.DistanceTo(CorePos) <= CoreRadius;

    public void Hurt(float amount, Vector3 point, Vector3 dir, bool crit, bool rail = false)
    {
        if (!Alive) return;
        Health -= amount;
        _flash = 1f;
        int kb = Type == Kind.Brute ? 1 : 4;
        Velocity += dir.Flat().Normalized() * kb;
        G.Style.OnHit(crit, rail);
        FX.Spark(point, crit ? Pal.Lime : Tint, crit ? 9 : 5);
        FX.DamageNumber(point, amount, crit);
        AudioDirector.PlayAt(crit ? "crit" : "hit", point, 0.45f, U.Rand(0.95f, 1.15f));
        if (crit) G.Main.RequestHitstop(35f);
        if (Health <= 0f) Die(point, dir);
    }

    void Die(Vector3 point, Vector3 dir)
    {
        if (!Alive) return;
        Alive = false;
        int points = Points;
        float mult = G.Style.OnKill(this);
        int gained = Mathf.RoundToInt(points * mult * (G.TimeStopped ? 2f : 1f));
        G.Score += gained;
        G.Kills++;
        G.Style.ShowKill(this, gained, mult);

        FX.Gib(GlobalPosition + Vector3.Up * 0.7f, Tint, Type == Kind.Brute ? 44 : 22);
        FX.Ring(GlobalPosition + Vector3.Up * 0.6f, Tint, Type == Kind.Brute ? 4f : 1.6f, 0.35f);
        AudioDirector.PlayAt(Type == Kind.Brute ? "bigkill" : "kill", GlobalPosition, 0.8f, U.Rand(0.9f, 1.1f));
        G.Main.RequestHitstop(Type == Kind.Brute ? 95f : 45f);
        G.PlayerTrauma(Type == Kind.Brute ? 0.75f : 0.25f);
        G.Player.OnKill(GlobalPosition);

        if (Type == Kind.Brute)
        {
            FX.Explosion(GlobalPosition + Vector3.Up * 0.8f, 6f, Pal.Red);
            AudioDirector.PlayAt("explode", GlobalPosition, 1f, 0.85f);
            foreach (var n in GetTree().GetNodesInGroup("enemies"))
            {
                if (n is not Enemy other || other == this || !other.Alive) continue;
                if (other.GlobalPosition.DistanceTo(GlobalPosition) < 6f)
                    other.Hurt(45f, other.GlobalPosition + Vector3.Up, (other.GlobalPosition - GlobalPosition).Normalized(), false);
            }
            if (G.Player.GlobalPosition.DistanceTo(GlobalPosition) < 6f)
                G.Player.TakeDamage(22f);
        }
        else if (GD.Randf() < 0.09f)
        {
            Pickup.SpawnHealth(GlobalPosition + Vector3.Up * 0.4f);
        }

        G.Director?.OnEnemyDied(this);
        QueueFree();
    }
}

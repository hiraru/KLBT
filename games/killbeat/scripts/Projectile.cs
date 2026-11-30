using Godot;
using System;

namespace Killbeat;

/// <summary>Slow enemy plasma ball. Frozen solid while time is stopped.</summary>
public partial class Plasma : Node3D
{
    public Vector3 Velocity;
    public float Damage = 11f;
    float _life = 6f;
    MeshInstance3D _mesh;
    OmniLight3D _light;

    public override void _Ready()
    {
        _mesh = new MeshInstance3D
        {
            Mesh = M.Ball(0.22f, 10),
            MaterialOverride = M.Neon(Pal.Purple, 7f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_mesh);
        _light = new OmniLight3D
        {
            LightColor = Pal.Purple,
            LightEnergy = 2.2f,
            OmniRange = 4.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);

        var trail = new CpuParticles3D
        {
            Amount = 18,
            Lifetime = 0.35f,
            LocalCoords = false,
            Direction = Vector3.Zero,
            Spread = 180f,
            InitialVelocityMin = 0f,
            InitialVelocityMax = 0.1f,
            Gravity = Vector3.Zero,
            ScaleAmountMin = 0.4f,
            ScaleAmountMax = 1.1f,
            Mesh = M.Box(0.12f, 0.12f, 0.12f),
            MaterialOverride = M.Transparent(Pal.Purple, 0.5f),
            Emitting = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(trail);
    }

    public override void _Process(double delta)
    {
        if (G.TimeStopped) return;
        float dt = (float)delta;
        _life -= dt;
        if (_life <= 0f) { QueueFree(); return; }

        Vector3 from = GlobalPosition;
        Vector3 to = from + Velocity * dt;
        var q = PhysicsRayQueryParameters3D.Create(from, to, 1);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (hit.Count > 0)
        {
            FX.Spark((Vector3)hit["position"], Pal.Purple, 7);
            QueueFree();
            return;
        }
        GlobalPosition = to;

        var player = G.Player;
        if (player != null && player.Alive)
        {
            Vector3 center = player.GlobalPosition + Vector3.Up * 1.0f;
            if (to.DistanceTo(center) < 0.85f)
            {
                player.TakeDamage(Damage, from);
                FX.Spark(to, Pal.Purple, 8);
                AudioDirector.Play("hurt", 0.5f, 1.2f);
                QueueFree();
            }
        }
    }
}

/// <summary>Player grenade: arcs, explodes, and rocket-jumps you if you are brave.</summary>
public partial class Grenade : Node3D
{
    public Vector3 Velocity;
    float _life = 2.2f;

    public override void _Ready()
    {
        AddChild(new MeshInstance3D
        {
            Mesh = M.Ball(0.2f, 10),
            MaterialOverride = M.Neon(Pal.Lime, 6f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        AddChild(new OmniLight3D
        {
            LightColor = Pal.Lime,
            LightEnergy = 2.4f,
            OmniRange = 5f,
            ShadowEnabled = false,
        });
        var trail = new CpuParticles3D
        {
            Amount = 22,
            Lifetime = 0.4f,
            LocalCoords = false,
            Direction = Vector3.Zero,
            Spread = 180f,
            InitialVelocityMin = 0f,
            InitialVelocityMax = 0.2f,
            Gravity = Vector3.Zero,
            ScaleAmountMin = 0.5f,
            ScaleAmountMax = 1.4f,
            Mesh = M.Box(0.12f, 0.12f, 0.12f),
            MaterialOverride = M.Transparent(Pal.Lime, 0.45f),
            Emitting = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(trail);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _life -= dt;
        if (_life <= 0f) { Explode(GlobalPosition); return; }

        Velocity = Velocity.WithY(Velocity.Y - 26f * dt);
        Vector3 from = GlobalPosition;
        Vector3 to = from + Velocity * dt;
        var q = PhysicsRayQueryParameters3D.Create(from, to, 5);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (hit.Count > 0)
        {
            Explode((Vector3)hit["position"]);
            return;
        }
        GlobalPosition = to;
        RotateY(dt * 8f);
        if (to.Y < 0.15f) Explode(to);
    }

    void Explode(Vector3 pos)
    {
        const float radius = 5.8f;
        FX.Explosion(pos, radius, Pal.Lime);
        AudioDirector.PlayAt("explode", pos, 0.9f, 1.1f);

        foreach (var n in GetTree().GetNodesInGroup("enemies"))
        {
            if (n is not Enemy e || !e.Alive) continue;
            float d = e.GlobalPosition.DistanceTo(pos);
            if (d > radius) continue;
            float dmg = 58f * (1f - 0.45f * d / radius) * (G.TimeStopped ? 2f : 1f);
            e.Hurt(dmg, e.CorePos, (e.GlobalPosition - pos).Normalized(), false);
            e.Velocity += (e.GlobalPosition - pos).Normalized() * 6f / e.Mass;
        }

        var player = G.Player;
        if (player != null)
        {
            float d = player.GlobalPosition.DistanceTo(pos);
            if (d < radius + 1.2f)
            {
                Vector3 push = (player.GlobalPosition - pos).Normalized();
                player.Velocity += push * 15f + Vector3.Up * 9.5f;
                if (d < 2.6f) player.TakeDamage(9f);
                HUD.Toast("ROCKET JUMP", Pal.Lime);
                G.Main.RequestHitstop(30f);
            }
        }
        QueueFree();
    }
}

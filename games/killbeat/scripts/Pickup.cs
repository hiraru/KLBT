using Godot;
using System;

namespace Killbeat;

/// <summary>Floating health shard.</summary>
public partial class Pickup : Node3D
{
    float _t, _life = 24f;
    Node3D _visual;
    OmniLight3D _light;

    public static void SpawnHealth(Vector3 pos)
    {
        var p = new Pickup { Position = pos };
        G.Main.World.AddChild(p);
    }

    public override void _Ready()
    {
        _visual = new Node3D();
        AddChild(_visual);

        var mat = M.Neon(Pal.Lime, 4f);
        _visual.AddChild(new MeshInstance3D { Mesh = M.Box(0.16f, 0.7f, 0.16f), MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _visual.AddChild(new MeshInstance3D { Mesh = M.Box(0.7f, 0.16f, 0.16f), MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _visual.AddChild(new MeshInstance3D
        {
            Mesh = M.Torus(0.55f, 0.6f, 24, 3),
            RotationDegrees = new Vector3(90, 0, 0),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        _light = new OmniLight3D
        {
            LightColor = Pal.Lime,
            LightEnergy = 1.6f,
            OmniRange = 4.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _Process(double delta)
    {
        if (G.Main.State != Main.GameState.Playing) return;
        float dt = (float)delta;
        _t += dt;
        _life -= dt;
        if (_life <= 0f) { QueueFree(); return; }
        _visual.Position = new Vector3(0, Mathf.Sin(_t * 2.2f) * 0.16f, 0);
        _visual.RotateY(dt * 2.4f);
        if (_light != null) _light.LightEnergy = 1.4f + Mathf.Sin(_t * 4f) * 0.5f;

        var p = G.Player;
        if (p != null && p.Alive && p.GlobalPosition.DistanceTo(GlobalPosition) < 1.5f)
        {
            p.Heal(35f);
            AudioDirector.PlayAt("pickup", GlobalPosition, 0.8f, 1.2f);
            FX.Ring(GlobalPosition, Pal.Lime, 1.6f, 0.35f);
            HUD.Toast("+35 HP", Pal.Lime);
            QueueFree();
        }
    }
}

public partial class JumpPad : Node3D
{
    public float Push = 25f;
    float _cd;
    float _t;
    MeshInstance3D _ring;
    MeshInstance3D _disc;
    StandardMaterial3D _discMat;
    StandardMaterial3D _ringMat;

    public override void _Ready()
    {
        _discMat = M.Neon(Pal.Cyan, 2.2f);
        _ringMat = M.Neon(Pal.Cyan, 2.8f);

        var body = new MeshInstance3D
        {
            Mesh = M.Cyl(1.35f, 1.45f, 0.18f, 24),
            MaterialOverride = M.Solid(new Color(0.04f, 0.035f, 0.08f), 0.4f, 0.7f, 0f),
        };
        AddChild(body);

        _disc = new MeshInstance3D
        {
            Mesh = M.Cyl(1.15f, 1.15f, 0.04f, 24),
            Position = new Vector3(0, 0.11f, 0),
            MaterialOverride = _discMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_disc);

        _ring = new MeshInstance3D
        {
            Mesh = M.Torus(1.25f, 1.4f, 32, 4),
            Position = new Vector3(0, 0.13f, 0),
            MaterialOverride = _ringMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_ring);

        var area = new Area3D { CollisionLayer = 0, CollisionMask = 2 };
        area.AddChild(new CollisionShape3D
        {
            Shape = new CylinderShape3D { Radius = 1.4f, Height = 1.4f },
            Position = new Vector3(0, 0.7f, 0),
        });
        area.BodyEntered += OnBody;
        AddChild(area);
    }

    void OnBody(Node3D body)
    {
        if (_cd > 0f || G.Main.State != Main.GameState.Playing) return;
        if (body is Player p && p.Alive)
        {
            p.Launch(Push);
            _cd = 0.35f;
            AudioDirector.PlayAt("pad", GlobalPosition, 0.8f, 0.9f);
            FX.Ring(GlobalPosition + Vector3.Up * 0.2f, Pal.Cyan, 2.6f, 0.4f);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        _cd = Mathf.Max(0f, _cd - dt);
        float k = 0.5f + 0.5f * Mathf.Sin(_t * 4.5f);
        _disc.Position = new Vector3(0, 0.11f + k * 0.05f, 0);
        _discMat.EmissionEnergyMultiplier = _cd > 0f ? 0.6f : 1.8f + k * 1.8f;
        _ring.Scale = Vector3.One * (1f + k * 0.08f);
        _ringMat.EmissionEnergyMultiplier = _cd > 0f ? 0.5f : 2.4f + k * 1.2f;
    }
}

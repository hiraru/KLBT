using Godot;
using System;
using System.Collections.Generic;

namespace Killbeat;

/// <summary>Expanding neon ring.</summary>
public partial class Shock : Node3D
{
    public Color Tint = Pal.Cyan;
    public float MaxRadius = 3f;
    public float Life = 0.35f;
    float _t;
    StandardMaterial3D _mat;
    MeshInstance3D _ring;

    public override void _Ready()
    {
        _mat = M.Transparent(Tint, 0.9f);
        _ring = new MeshInstance3D
        {
            Mesh = M.Torus(0.94f, 1.0f, 48, 4),
            MaterialOverride = _mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_ring);
        Scale = Vector3.One * 0.15f;
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        float k = _t / Life;
        if (k >= 1f) { QueueFree(); return; }
        float e = 1f - Mathf.Pow(1f - k, 3f);
        Scale = Vector3.One * (0.15f + MaxRadius * e);
        _mat.AlbedoColor = Tint.Alpha((1f - k) * 0.8f);
        _mat.EmissionEnergyMultiplier = 3f * (1f - k);
    }
}

public static class FX
{
    static Node3D Root => G.Main.World;

    // ------------------------------------------------------------- tiny pieces
    public static void Tracer(Vector3 a, Vector3 b, Color c, float width, float life)
    {
        if (a.DistanceTo(b) < 0.05f) return;
        var mi = new MeshInstance3D
        {
            Mesh = M.Box(width, width, 1f),
            MaterialOverride = M.Neon(c, 7f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        Root.AddChild(mi);
        mi.Position = (a + b) * 0.5f;
        var dir = (b - a).Normalized();
        var up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up;
        mi.LookAt(b, up);
        mi.Scale = new Vector3(1f, 1f, a.DistanceTo(b));

        var tw = mi.CreateTween();
        tw.TweenProperty(mi, "scale", new Vector3(1f, 1f, 0.01f), life);
        tw.TweenCallback(Callable.From(mi.QueueFree));
    }

    public static void Beam(Vector3 a, Vector3 b, Color c, float width, float life)
    {
        if (a.DistanceTo(b) < 0.05f) return;
        var dir = (b - a).Normalized();
        var up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up;
        for (int i = 0; i < 2; i++)
        {
            var mi = new MeshInstance3D
            {
                Mesh = M.Box(i == 0 ? width : width * 3f, i == 0 ? width : width * 3f, 1f),
                MaterialOverride = M.Transparent(i == 0 ? Colors.White : c, i == 0 ? 0.95f : 0.45f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            Root.AddChild(mi);
            mi.Position = (a + b) * 0.5f;
            mi.LookAt(b, up);
            mi.Scale = new Vector3(1f, 1f, a.DistanceTo(b));
            var tw = mi.CreateTween();
            tw.TweenProperty(mi, "scale", new Vector3(1f, 1f, 0.01f), life);
            tw.TweenCallback(Callable.From(mi.QueueFree));
        }
    }

    public static void Spark(Vector3 pos, Color c, int n = 6)
    {
        var p = new CpuParticles3D
        {
            Amount = Mathf.Max(2, n),
            Lifetime = 0.4f,
            OneShot = true,
            Explosiveness = 0.95f,
            Direction = Vector3.Up,
            Spread = 180f,
            InitialVelocityMin = 3f,
            InitialVelocityMax = 11f,
            Gravity = new Vector3(0, -22f, 0),
            ScaleAmountMin = 0.25f,
            ScaleAmountMax = 0.7f,
            Mesh = M.Box(0.05f, 0.05f, 0.09f),
            MaterialOverride = M.Neon(c, 6f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        p.Position = pos;
        Root.AddChild(p);
        p.Emitting = true;
        FreeAfter(p, 0.7f);
    }

    public static void Dust(Vector3 pos, int n)
    {
        var p = new CpuParticles3D
        {
            Amount = n,
            Lifetime = 0.5f,
            OneShot = true,
            Explosiveness = 1f,
            Direction = Vector3.Up,
            Spread = 75f,
            InitialVelocityMin = 0.8f,
            InitialVelocityMax = 2.6f,
            Gravity = new Vector3(0, 1.5f, 0),
            ScaleAmountMin = 0.5f,
            ScaleAmountMax = 1.2f,
            Mesh = M.Box(0.22f, 0.05f, 0.22f),
            MaterialOverride = M.Transparent(Pal.Bone, 0.25f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        p.Position = pos + Vector3.Up * 0.1f;
        Root.AddChild(p);
        p.Emitting = true;
        FreeAfter(p, 0.8f);
    }

    public static void Gib(Vector3 pos, Color c, int n = 22)
    {
        var p = new CpuParticles3D
        {
            Amount = n,
            Lifetime = 1.1f,
            OneShot = true,
            Explosiveness = 0.92f,
            Direction = Vector3.Up,
            Spread = 160f,
            InitialVelocityMin = 4f,
            InitialVelocityMax = 16f,
            Gravity = new Vector3(0, -26f, 0),
            ScaleAmountMin = 0.5f,
            ScaleAmountMax = 1.6f,
            Mesh = M.Box(0.16f, 0.16f, 0.28f),
            MaterialOverride = M.Neon(c, 2.2f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        p.Position = pos;
        Root.AddChild(p);
        p.Emitting = true;

        var p2 = (CpuParticles3D)p.Duplicate();
        p2.MaterialOverride = M.Neon(Colors.White, 3f);
        p2.Amount = Mathf.Max(4, n / 3);
        Root.AddChild(p2);
        p2.Emitting = true;

        FreeAfter(p, 1.5f);
        FreeAfter(p2, 1.5f);
    }

    public static void Ring(Vector3 pos, Color c, float radius, float life)
    {
        var s = new Shock { Tint = c, MaxRadius = radius, Life = life, Position = pos };
        Root.AddChild(s);
    }

    public static void Explosion(Vector3 pos, float radius, Color c)
    {
        Ring(pos, c, radius, 0.45f);
        Ring(pos, Colors.White, radius * 0.55f, 0.3f);
        Spark(pos, c, 26);
        Gib(pos, c, 10);
        var light = new OmniLight3D
        {
            Position = pos + Vector3.Up * 0.5f,
            LightColor = c,
            LightEnergy = 8f,
            OmniRange = radius * 3.2f,
            ShadowEnabled = false,
        };
        Root.AddChild(light);
        var tw = light.CreateTween();
        tw.TweenProperty(light, "light_energy", 0f, 0.35f);
        tw.TweenCallback(Callable.From(light.QueueFree));
        G.Main.RequestHitstop(55f);
    }

    static readonly SystemFont _numFont = new() { FontNames = new[] { "Impact", "Arial Black", "DejaVu Sans" } };

    public static void DamageNumber(Vector3 pos, float amount, bool crit)
    {
        var l = new Label3D
        {
            Text = crit ? $"{Mathf.RoundToInt(amount)}!" : Mathf.RoundToInt(amount).ToString(),
            Font = _numFont,
            FontSize = crit ? 110 : 72,
            OutlineSize = 18,
            Modulate = crit ? Pal.Orange : Pal.Bone,
            OutlineModulate = new Color(0.03f, 0.01f, 0.05f, 0.9f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            PixelSize = 0.0045f,
            Position = pos + new Vector3(U.Rand(-0.25f, 0.25f), 0.2f, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        Root.AddChild(l);
        var tw = l.CreateTween();
        tw.TweenProperty(l, "position", l.Position + new Vector3(U.Rand(-0.4f, 0.4f), 1.6f, 0), 0.7f)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tw.Parallel().TweenProperty(l, "modulate:a", 0f, 0.7f);
        tw.TweenCallback(Callable.From(l.QueueFree));
    }

    static void FreeAfter(Node node, float sec)
    {
        var t = node.GetTree().CreateTimer(sec);
        t.Timeout += () => { if (GodotObject.IsInstanceValid(node)) node.QueueFree(); };
    }

    public static void ScreenSpaceText(string text, Color c)
    {
        HUD.Toast(text, c);
    }
}

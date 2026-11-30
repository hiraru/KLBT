using Godot;
using System;
using System.Collections.Generic;

namespace Killbeat;

/// <summary>Palette. Synthwave void + toxic accents.</summary>
public static class Pal
{
    public static readonly Color Void = new("#05010a");
    public static readonly Color Deep = new("#0b0518");
    public static readonly Color Cyan = new("#29f2ff");
    public static readonly Color Magenta = new("#ff2e88");
    public static readonly Color Lime = new("#c6ff3d");
    public static readonly Color Orange = new("#ff7a1a");
    public static readonly Color Red = new("#ff2a40");
    public static readonly Color Purple = new("#8b5cff");
    public static readonly Color Bone = new("#f4f0ff");
    public static readonly Color Steel = new("#20203a");
}

/// <summary>Run-wide mutable state, reset on every start.</summary>
public static class G
{
    public static Main Main;
    public static Player Player;
    public static HUD Hud;
    public static Director Director;
    public static AudioDirector Audio;
    public static Style Style;
    public static Arena Arena;
    public static bool LowSpec;

    public static bool TimeStopped;
    public static float StopLeft;
    public static int Wave;
    public static int Score;
    public static int Kills;
    public static float RunTime;
    public static int BestScore;

    public static void PlayerTrauma(float t) => Player?.AddTrauma(t);

    public static void ResetRun()
    {
        TimeStopped = false;
        StopLeft = 0f;
        Wave = 0;
        Score = 0;
        Kills = 0;
        RunTime = 0f;
        G.Style?.Reset();
    }
}

public static class U
{
    public static Vector3 Flat(this Vector3 v) => new(v.X, 0f, v.Z);
    public static Vector3 WithY(this Vector3 v, float y) => new(v.X, y, v.Z);
    public static float FlatDist(this Vector3 a, Vector3 b) => a.Flat().DistanceTo(b.Flat());
    public static float Damp(float cur, float target, float lambda, float dt) =>
        Mathf.Lerp(cur, target, 1f - Mathf.Exp(-lambda * dt));
    public static Vector3 Damp3(Vector3 cur, Vector3 target, float lambda, float dt) =>
        cur.Lerp(target, 1f - Mathf.Exp(-lambda * dt));
    public static float Rand(float a, float b) => (float)GD.RandRange(a, b);
    public static Color Alpha(this Color c, float a) => new(c.R, c.G, c.B, a);
    public static string Fmt(int n) => n.ToString("N0").Replace(",", " ");
}

/// <summary>Material + mesh factory.</summary>
public static class M
{
    public static StandardMaterial3D Solid(Color albedo, float rough = 0.45f, float metal = 0.35f, float emit = 0f)
    {
        var m = new StandardMaterial3D
        {
            AlbedoColor = albedo,
            Roughness = rough,
            Metallic = metal,
        };
        if (emit > 0f)
        {
            m.EmissionEnabled = true;
            m.Emission = albedo;
            m.EmissionEnergyMultiplier = emit;
        }
        return m;
    }

    public static StandardMaterial3D Neon(Color color, float energy = 3.5f, bool unshaded = true)
    {
        var m = new StandardMaterial3D
        {
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = energy,
            Roughness = 0.3f,
            Metallic = 0f,
        };
        if (unshaded) m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        return m;
    }

    public static StandardMaterial3D Transparent(Color color, float alpha = 0.35f)
    {
        var m = Neon(color, 2.0f);
        m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        m.AlbedoColor = color.Alpha(alpha);
        m.EmissionEnergyMultiplier = 0.8f;
        m.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        m.NoDepthTest = false;
        m.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
        return m;
    }

    public static BoxMesh Box(float x, float y, float z) => new() { Size = new Vector3(x, y, z) };
    public static CylinderMesh Cyl(float top, float bottom, float height, int seg = 24) => new()
    {
        TopRadius = top,
        BottomRadius = bottom,
        Height = height,
        RadialSegments = seg,
        Rings = 1,
    };
    public static SphereMesh Ball(float radius, int seg = 16) => new()
    {
        Radius = radius,
        Height = radius * 2f,
        RadialSegments = seg,
        Rings = seg / 2,
    };
    public static TorusMesh Torus(float inner, float outer, int mainSeg = 48, int tubeSeg = 6) => new()
    {
        InnerRadius = inner,
        OuterRadius = outer,
        Rings = mainSeg,
        RingSegments = tubeSeg,
    };
}

public static class Controls
{
    public const string Forward = "forward";
    public const string Back = "back";
    public const string Left = "left";
    public const string Right = "right";
    public const string Jump = "jump";
    public const string Dash = "dash";
    public const string Shoot = "shoot";
    public const string Drop = "drop";
    public const string Mode1 = "mode1";
    public const string Mode2 = "mode2";
    public const string Mode3 = "mode3";
    public const string ModeNext = "mode_next";
    public const string Pause = "pause";
    public const string Restart = "restart";
    public const string Confirm = "confirm";

    public static void Setup()
    {
        Bind(Forward, Key.W, Key.Up);
        Bind(Back, Key.S, Key.Down);
        Bind(Left, Key.A, Key.Left);
        Bind(Right, Key.D, Key.Right);
        Bind(Jump, Key.Space);
        Bind(Dash, Key.Shift);
        BindMouse(Shoot, MouseButton.Left);
        Bind(Drop, Key.Q);
        Bind(Mode1, Key.Key1);
        Bind(Mode2, Key.Key2);
        Bind(Mode3, Key.Key3);
        BindMouse(ModeNext, MouseButton.WheelDown);
        BindMouse(ModeNext, MouseButton.WheelUp);
        Bind(Pause, Key.Escape);
        Bind(Restart, Key.R);
        Bind(Confirm, Key.Enter, Key.KpEnter);
    }

    static void Bind(string action, params Key[] keys)
    {
        if (!InputMap.HasAction(action)) InputMap.AddAction(action, 0.2f);
        foreach (var k in keys)
            InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = k });
    }

    static void BindMouse(string action, MouseButton button)
    {
        if (!InputMap.HasAction(action)) InputMap.AddAction(action, 0.2f);
        InputMap.ActionAddEvent(action, new InputEventMouseButton { ButtonIndex = button });
    }
}

using Godot;
using System;
using System.Collections.Generic;

namespace Killbeat;

/// <summary>Builds the whole arena out of primitives + shaders.</summary>
public partial class Arena : Node3D
{
    public readonly List<Vector3> SpawnPoints = new();
    public Vector3 PlayerSpawn = new(12.5f, 1.8f, 12.5f);
    public ShaderMaterial FloorMat;
    public ShaderMaterial SkyMat;
    public float Beat;

    readonly List<(Node3D node, Vector3 axis, float speed)> _spinners = new();
    readonly List<(Node3D node, Vector3 basePos, float phase)> _floaters = new();
    readonly List<JumpPad> _pads = new();
    float _t;

    public override void _Ready()
    {
        BuildSky();
        BuildFloor();
        BuildDais();
        BuildPillars();
        BuildPlatforms();
        BuildPads();
        BuildBackdrop();
        BuildPortals();
        BuildCrates();
        BuildLights();
        BuildCenterpiece();
    }

    void BuildLights()
    {
        AddChild(new OmniLight3D
        {
            Position = new Vector3(0, 5.5f, 0),
            LightColor = Pal.Magenta,
            LightEnergy = 4f,
            OmniRange = 34f,
            ShadowEnabled = false,
        });
        if (G.LowSpec) return;
        AddChild(new OmniLight3D
        {
            Position = new Vector3(-15f, 4f, -10f),
            LightColor = Pal.Cyan,
            LightEnergy = 3.2f,
            OmniRange = 28f,
            ShadowEnabled = false,
        });
        AddChild(new OmniLight3D
        {
            Position = new Vector3(15f, 4f, 11f),
            LightColor = Pal.Purple,
            LightEnergy = 3.2f,
            OmniRange = 28f,
            ShadowEnabled = false,
        });
    }

    void BuildCenterpiece()
    {
        for (int i = 0; i < 2; i++)
        {
            var ring = new MeshInstance3D
            {
                Mesh = M.Torus(3.4f + i * 1.6f, 3.55f + i * 1.6f, 64, 5),
                Position = new Vector3(0, 4.2f + i * 2.1f, 0),
                RotationDegrees = new Vector3(78f, i * 24f, 0),
                MaterialOverride = M.Neon(i == 0 ? Pal.Cyan : Pal.Magenta, 2.6f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(ring);
            _spinners.Add((ring, Vector3.Up, i == 0 ? 0.22f : -0.16f));
        }

        // distant sun
        var sun = new MeshInstance3D
        {
            Mesh = M.Ball(13f, 32),
            Position = new Vector3(-18f, 27f, -110f),
            MaterialOverride = M.Neon(new Color(1f, 0.2f, 0.45f), 1.6f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(sun);
        var halo = new MeshInstance3D
        {
            Mesh = M.Torus(16f, 16.8f, 64, 4),
            Position = new Vector3(-18f, 27f, -110f),
            MaterialOverride = M.Neon(new Color(1f, 0.35f, 0.6f), 1.4f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(halo);
    }

    // ---------------------------------------------------------------- helpers
    MeshInstance3D Mesh(Node3D parent, Mesh mesh, Vector3 pos, Vector3 rotDeg, Material mat)
    {
        var mi = new MeshInstance3D { Mesh = mesh, Position = pos, RotationDegrees = rotDeg, MaterialOverride = mat };
        parent.AddChild(mi);
        return mi;
    }

    StaticBody3D Solid(Node3D parent, Shape3D shape, Mesh mesh, Vector3 pos, Vector3 rotDeg, Material mat)
    {
        var body = new StaticBody3D { Position = pos, RotationDegrees = rotDeg, CollisionLayer = 1, CollisionMask = 0 };
        var col = new CollisionShape3D { Shape = shape };
        body.AddChild(col);
        if (mesh != null)
            body.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat });
        parent.AddChild(body);
        return body;
    }

    void BoxSolid(Vector3 size, Vector3 pos, Vector3 rotDeg, Material mat)
    {
        var shape = new BoxShape3D { Size = size };
        Solid(this, shape, M.Box(size.X, size.Y, size.Z), pos, rotDeg, mat);
    }

    // ---------------------------------------------------------------- sky
    void BuildSky()
    {
        var shader = GD.Load<Shader>("res://assets/shaders/sky.gdshader");
        SkyMat = new ShaderMaterial { Shader = shader };
        SkyMat.SetShaderParameter("top_color", new Color(0.006f, 0.002f, 0.018f));
        SkyMat.SetShaderParameter("horizon_color", new Color(0.06f, 0.006f, 0.11f));
        SkyMat.SetShaderParameter("glow_color", new Color(1f, 0.1f, 0.5f));

        var dome = new MeshInstance3D
        {
            Mesh = M.Ball(320f, 48),
            MaterialOverride = SkyMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        dome.Scale = new Vector3(1, 1, 1);
        AddChild(dome);
    }

    // ---------------------------------------------------------------- floor
    void BuildFloor()
    {
        var shader = GD.Load<Shader>("res://assets/shaders/floor.gdshader");
        FloorMat = new ShaderMaterial { Shader = shader };
        FloorMat.SetShaderParameter("base_color", new Color(0.012f, 0.006f, 0.028f));
        FloorMat.SetShaderParameter("line_a", new Color(0.16f, 0.95f, 1f));
        FloorMat.SetShaderParameter("line_b", new Color(1f, 0.18f, 0.55f));
        FloorMat.SetShaderParameter("cell", 2.0f);
        FloorMat.SetShaderParameter("ring_step", 6.5f);

        var disc = new MeshInstance3D
        {
            Mesh = M.Cyl(27f, 27.2f, 1.0f, 64),
            Position = new Vector3(0, -0.5f, 0),
            MaterialOverride = FloorMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(disc);

        var body = new StaticBody3D { Position = new Vector3(0, -0.5f, 0), CollisionLayer = 1, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 27f, Height = 1f } });
        AddChild(body);

        // rim
        var rimMat = M.Neon(Pal.Cyan, 3.2f);
        var rim = new MeshInstance3D
        {
            Mesh = M.Torus(26.9f, 27.25f, 96, 6),
            Position = new Vector3(0, 0.02f, 0),
            MaterialOverride = rimMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(rim);

        // rim pylons
        for (int i = 0; i < 20; i++)
        {
            float a = i / 20f * Mathf.Tau;
            var pos = new Vector3(Mathf.Cos(a) * 26.2f, 0.9f, Mathf.Sin(a) * 26.2f);
            var pylon = new MeshInstance3D
            {
                Mesh = M.Box(0.3f, 1.8f, 0.3f),
                Position = pos,
                MaterialOverride = M.Neon(i % 3 == 0 ? Pal.Magenta : Pal.Cyan, 2.2f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(pylon);
            _spinners.Add((pylon, Vector3.Up, i % 2 == 0 ? 0.2f : -0.2f));
        }
    }

    // ---------------------------------------------------------------- centre
    void BuildDais()
    {
        var metal = M.Solid(new Color(0.05f, 0.045f, 0.09f), 0.35f, 0.6f, 0.02f);
        Solid(this, new CylinderShape3D { Radius = 6.5f, Height = 1.4f },
            M.Cyl(6.5f, 6.7f, 1.4f, 48), new Vector3(0, 0.7f, 0), Vector3.Zero, metal);

        // glowing rim of the dais
        var ring = new MeshInstance3D
        {
            Mesh = M.Torus(6.45f, 6.62f, 64, 6),
            Position = new Vector3(0, 1.42f, 0),
            MaterialOverride = M.Neon(Pal.Magenta, 3.5f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(ring);

        // inner sigil: flat rings on top
        for (int i = 0; i < 3; i++)
        {
            var r = 1.6f + i * 1.6f;
            var sig = new MeshInstance3D
            {
                Mesh = M.Torus(r, r + 0.07f, 64, 4),
                Position = new Vector3(0, 1.415f, 0),
                MaterialOverride = M.Neon(i == 1 ? Pal.Cyan : Pal.Purple, 2.4f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(sig);
            _spinners.Add((sig, Vector3.Up, i % 2 == 0 ? 0.15f : -0.22f));
        }

        // four ramps
        for (int i = 0; i < 4; i++)
        {
            float ang = i * Mathf.Pi * 0.5f + Mathf.Pi * 0.25f;
            var d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            var pivot = new Node3D
            {
                Position = d * 8.2f,
                Rotation = new Vector3(0, Mathf.Atan2(d.X, d.Z), 0),
            };
            AddChild(pivot);
            var rampMat = M.Solid(new Color(0.06f, 0.05f, 0.1f), 0.4f, 0.5f, 0.05f);
            var mi = new MeshInstance3D
            {
                Mesh = M.Box(3.2f, 0.3f, 6.8f),
                Position = new Vector3(0, 0.72f, 0),
                RotationDegrees = new Vector3(13f, 0, 0),
                MaterialOverride = rampMat,
            };
            pivot.AddChild(mi);
            var railMat = M.Neon(Pal.Cyan, 1.6f);
            for (int k = 0; k < 3; k++)
            {
                mi.AddChild(new MeshInstance3D
                {
                    Mesh = M.Box(2.9f, 0.04f, 0.09f),
                    Position = new Vector3(0, 0.17f, -2.3f + k * 2.3f),
                    MaterialOverride = railMat,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
            var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
            body.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(3.2f, 0.3f, 6.8f) },
                Position = new Vector3(0, 0.72f, 0),
                RotationDegrees = new Vector3(13f, 0, 0),
            });
            pivot.AddChild(body);

            // edge light
            var edge = new MeshInstance3D
            {
                Mesh = M.Box(0.12f, 0.06f, 6.8f),
                Position = new Vector3(1.55f, 0.9f, 0),
                RotationDegrees = new Vector3(13f, 0, 0),
                MaterialOverride = M.Neon(Pal.Cyan, 2.2f),
            };
            pivot.AddChild(edge);
        }
    }

    // ---------------------------------------------------------------- pillars
    void BuildPillars()
    {
        var metal = M.Solid(new Color(0.035f, 0.03f, 0.07f), 0.35f, 0.7f, 0.01f);
        var accent = M.Neon(Pal.Cyan, 2.6f);
        var accent2 = M.Neon(Pal.Magenta, 2.6f);

        for (int i = 0; i < 8; i++)
        {
            float ang = i * Mathf.Pi * 0.25f + 0.2f;
            var d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            var basePos = d * 19.5f;
            float h = i % 2 == 0 ? 10f : 7f;
            var pivot = new Node3D { Position = basePos + new Vector3(0, h * 0.5f + 0.4f, 0) };
            AddChild(pivot);

            var pillar = new MeshInstance3D
            {
                Mesh = M.Box(2.6f, h, 2.6f),
                MaterialOverride = metal,
            };
            pivot.AddChild(pillar);
            var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.6f, h, 2.6f) } });
            pivot.AddChild(body);

            // vertical neon strips on every face
            for (int k = 0; k < 4; k++)
            {
                float sx = k == 0 ? 1 : k == 1 ? -1 : 0;
                float sz = k == 2 ? 1 : k == 3 ? -1 : 0;
                var strip = new MeshInstance3D
                {
                    Mesh = M.Box(0.1f, h * 0.9f, 0.1f),
                    Position = new Vector3(sx * 1.36f, 0, sz * 1.36f),
                    MaterialOverride = i % 2 == 0 ? accent : accent2,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                pivot.AddChild(strip);
            }
            // cap
            pivot.AddChild(new MeshInstance3D
            {
                Mesh = M.Box(2.8f, 0.16f, 2.8f),
                Position = new Vector3(0, h * 0.5f + 0.05f, 0),
                MaterialOverride = i % 2 == 0 ? accent2 : accent,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });

            // floating ring around every pillar
            var ring = new MeshInstance3D
            {
                Mesh = M.Torus(2.4f, 2.52f, 32, 4),
                Position = new Vector3(0, h * 0.55f, 0),
                MaterialOverride = i % 2 == 0 ? accent2 : accent,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            pivot.AddChild(ring);
            _spinners.Add((ring, Vector3.Up, i % 2 == 0 ? 0.25f : -0.33f));

            if (G.LowSpec) continue;
            var light = new OmniLight3D
            {
                Position = new Vector3(0, h * 0.2f, 0),
                LightColor = i % 2 == 0 ? Pal.Cyan : Pal.Magenta,
                LightEnergy = 1.6f,
                OmniRange = 14f,
                ShadowEnabled = false,
            };
            pivot.AddChild(light);
        }
    }

    // ---------------------------------------------------------------- floating platforms
    void BuildPlatforms()
    {
        var metal = M.Solid(new Color(0.05f, 0.04f, 0.09f), 0.4f, 0.6f, 0.02f);
        for (int i = 0; i < 4; i++)
        {
            float ang = i * Mathf.Pi * 0.5f;
            var d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            var pos = d * 12.5f + new Vector3(0, 5.4f, 0);
            var pivot = new Node3D { Position = pos, Rotation = new Vector3(0, -ang, 0) };
            AddChild(pivot);

            pivot.AddChild(new MeshInstance3D
            {
                Mesh = M.Box(6.4f, 0.5f, 5.2f),
                MaterialOverride = metal,
            });
            var platformBody = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
            platformBody.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(6.4f, 0.5f, 5.2f) },
            });
            pivot.AddChild(platformBody);

            // underside frame
            var underMat = M.Neon(i % 2 == 0 ? Pal.Purple : Pal.Cyan, 2.2f);
            for (int e = 0; e < 4; e++)
            {
                float ox = e < 2 ? 0 : (e == 2 ? 3.0f : -3.0f);
                float oz = e < 2 ? (e == 0 ? 2.4f : -2.4f) : 0;
                var bar = new MeshInstance3D
                {
                    Mesh = e < 2 ? M.Box(6.0f, 0.09f, 0.12f) : M.Box(0.12f, 0.09f, 4.8f),
                    Position = new Vector3(ox, -0.28f, oz),
                    MaterialOverride = underMat,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                pivot.AddChild(bar);
            }

            // railing posts
            for (int k = 0; k < 4; k++)
            {
                var corner = new Vector3((k % 2 == 0 ? -1 : 1) * 3.0f, 0.9f, (k < 2 ? -1 : 1) * 2.4f);
                pivot.AddChild(new MeshInstance3D
                {
                    Mesh = M.Box(0.18f, 1.8f, 0.18f),
                    Position = corner,
                    MaterialOverride = M.Neon(Pal.Bone, 1.1f),
                });
            }

            // hovering shards above
            for (int k = 0; k < 3; k++)
            {
                var shard = new MeshInstance3D
                {
                    Mesh = M.Box(0.35f, 0.35f, 1.4f),
                    Position = new Vector3(U.Rand(-2.5f, 2.5f), 2.4f + k * 0.7f, U.Rand(-2f, 2f)),
                    RotationDegrees = new Vector3(U.Rand(-40, 40), U.Rand(0, 360), U.Rand(-40, 40)),
                    MaterialOverride = M.Neon(Pal.Magenta, 2.8f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                pivot.AddChild(shard);
                _floaters.Add((shard, shard.Position, U.Rand(0, Mathf.Tau)));
            }
        }
    }

    // ---------------------------------------------------------------- jump pads
    void BuildPads()
    {
        for (int i = 0; i < 4; i++)
        {
            float ang = i * Mathf.Pi * 0.5f + Mathf.Pi * 0.25f;
            var d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            var pad = new JumpPad { Position = d * 15.5f, Push = 25.5f };
            AddChild(pad);
            _pads.Add(pad);
        }
    }

    // ---------------------------------------------------------------- backdrop
    void BuildBackdrop()
    {
        var ringMat = M.Neon(Pal.Purple, 1.8f);
        var huge = new MeshInstance3D
        {
            Mesh = M.Torus(26f, 27.4f, 96, 8),
            Position = new Vector3(0, 26f, -95f),
            RotationDegrees = new Vector3(74f, 0, 0),
            MaterialOverride = ringMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(huge);
        _spinners.Add((huge, new Vector3(0, 0, 1), 0.06f));

        var innerMat = M.Neon(Pal.Cyan, 1.2f);
        var inner = new MeshInstance3D
        {
            Mesh = M.Torus(18f, 18.5f, 96, 8),
            Position = new Vector3(0, 26f, -96f),
            RotationDegrees = new Vector3(74f, 0, 0),
            MaterialOverride = innerMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(inner);

        // distant monoliths for silhouette
        for (int i = 0; i < 9; i++)
        {
            float ang = i / 9f * Mathf.Tau;
            float dist = 70f + i * 9f;
            var pos = new Vector3(Mathf.Cos(ang) * dist, U.Rand(4, 30), Mathf.Sin(ang) * dist);
            var monolith = new MeshInstance3D
            {
                Mesh = M.Box(U.Rand(6, 14), U.Rand(20, 60), U.Rand(6, 14)),
                Position = pos,
                RotationDegrees = new Vector3(0, U.Rand(0, 360), U.Rand(-6, 6)),
                MaterialOverride = M.Solid(new Color(0.02f, 0.015f, 0.04f), 0.6f, 0.4f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(monolith);
        }

        for (int i = 0; i < 26; i++)
        {
            float ang = U.Rand(0, Mathf.Tau);
            float dist = U.Rand(30, 55);
            var shard = new MeshInstance3D
            {
                Mesh = M.Box(U.Rand(0.15f, 0.45f), U.Rand(0.15f, 0.45f), U.Rand(1, 5)),
                Position = new Vector3(Mathf.Cos(ang) * dist, U.Rand(2, 24), Mathf.Sin(ang) * dist),
                RotationDegrees = new Vector3(U.Rand(0, 360), U.Rand(0, 360), U.Rand(0, 360)),
                MaterialOverride = M.Neon(i % 3 == 0 ? Pal.Cyan : Pal.Magenta, 1.8f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(shard);
            _spinners.Add((shard, new Vector3(U.Rand(-1, 1), U.Rand(-1, 1), U.Rand(-1, 1)).Normalized(), U.Rand(0.05f, 0.25f)));
        }
    }

    // ---------------------------------------------------------------- spawn portals
    void BuildPortals()
    {
        for (int i = 0; i < 8; i++)
        {
            float ang = i * Mathf.Pi * 0.25f + 0.16f;
            var d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            var p = d * 21.5f + new Vector3(0, 0.03f, 0);
            SpawnPoints.Add(p);

            var ring = new MeshInstance3D
            {
                Mesh = M.Torus(1.5f, 1.65f, 40, 4),
                Position = p,
                MaterialOverride = M.Neon(Pal.Magenta, 1.4f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(ring);
            _spinners.Add((ring, Vector3.Up, i % 2 == 0 ? 0.4f : -0.4f));
        }
    }

    // ---------------------------------------------------------------- crates
    void BuildCrates()
    {
        var metal = M.Solid(new Color(0.04f, 0.035f, 0.08f), 0.5f, 0.4f, 0.02f);
        var edgeMat = M.Neon(Pal.Orange, 1.6f);
        int[] angles = { 30, 145, 215, 300 };
        foreach (var a in angles)
        {
            float rad = Mathf.DegToRad(a);
            var pos = new Vector3(Mathf.Cos(rad) * 15.5f, 0.9f, Mathf.Sin(rad) * 15.5f);
            BoxSolid(new Vector3(1.8f, 1.8f, 1.8f), pos, new Vector3(0, U.Rand(0, 90), 0), metal);
            var edge = new MeshInstance3D
            {
                Mesh = M.Box(1.86f, 0.06f, 1.86f),
                Position = pos + new Vector3(0, 0.82f, 0),
                RotationDegrees = new Vector3(0, U.Rand(0, 90), 0),
                MaterialOverride = edgeMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(edge);
        }
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        foreach (var (node, axis, speed) in _spinners)
        {
            if (!GodotObject.IsInstanceValid(node)) continue;
            node.RotateObjectLocal(axis, speed * (float)delta);
        }
        foreach (var (node, basePos, phase) in _floaters)
        {
            if (!GodotObject.IsInstanceValid(node)) continue;
            node.Position = basePos + new Vector3(0, Mathf.Sin(_t * 1.3f + phase) * 0.35f, 0);
        }
        if (FloorMat != null)
        {
            FloorMat.SetShaderParameter("beat", Beat);
            FloorMat.SetShaderParameter("drop", G.TimeStopped ? 1f : 0f);
        }
        if (SkyMat != null)
        {
            SkyMat.SetShaderParameter("beat", Beat);
            SkyMat.SetShaderParameter("time_s", _t);
        }
    }
}

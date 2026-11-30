using Godot;
using System;

namespace Killbeat;

/// <summary>First-person movement: fast, dashy, wall-jumpy. Owns the gun and the camera.</summary>
public partial class Player : CharacterBody3D
{
    public const float RunSpeed = 11.5f;
    public const float Gravity = 32f;
    public const float DashSpeed = 27f;

    public float Health = 100f;
    public const float MaxHealth = 100f;
    public bool Alive = true;
    public bool GodMode;
    public int Mode;                       // 0 pulse, 1 rail, 2 breaker
    public int DashCharges = 2;
    public const int MaxDash = 2;
    public float Spread;                   // 0..1, drives crosshair
    public Camera3D Cam;
    public Node3D Head;
    public Node3D GunRoot;
    public Node3D Muzzle;
    public float Kick;

    // internals
    float _pitch, _recoil;
    float _coyote, _jumpBuffer, _wallCd, _iFrames, _dashLeft, _dashRegen;
    float _shootCd, _swapCd, _bob, _landDip, _trauma, _shakeT, _hurtFlash;
    float _mouseX, _mouseY;
    Vector3 _dashDir;
    bool _doubleJumped, _wallSlide, _airSwapUsed;
    int _jumpCount;
    float _speedMul = 1f;

    StandardMaterial3D _gunGlow;
    StandardMaterial3D _gunBody;
    OmniLight3D _flashLight;
    MeshInstance3D _flashMesh;
    float _flashT;
    float _fovKick;
    float _deathT;
    Godot.Collections.Array<Node3D> _ghosts = new();
    float _ghostCd;

    public override void _Ready()
    {
        Rotation = new Vector3(0, Mathf.DegToRad(45f), 0);
        CollisionLayer = 2;
        CollisionMask = 1;
        FloorMaxAngle = Mathf.DegToRad(52f);
        FloorSnapLength = 0.35f;
        UpDirection = Vector3.Up;

        var col = new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = 0.42f, Height = 1.8f },
            Position = new Vector3(0, 0.9f, 0),
        };
        AddChild(col);

        Head = new Node3D { Position = new Vector3(0, 1.62f, 0) };
        AddChild(Head);
        Cam = new Camera3D
        {
            Fov = 92f,
            Near = 0.04f,
            Far = 500f,
            Current = true,
        };
        Head.AddChild(Cam);

        BuildGun();

        _trauma = 0f;
        AudioDirector.PlayAt("spawn", GlobalPosition, 0.6f);
    }

    // ------------------------------------------------------------------ gun
    void BuildGun()
    {
        GunRoot = new Node3D
        {
            Position = new Vector3(0.25f, -0.24f, -0.42f),
            Rotation = new Vector3(Mathf.DegToRad(1.5f), Mathf.DegToRad(15f), Mathf.DegToRad(-2f)),
            Scale = Vector3.One * 0.52f,
        };
        Cam.AddChild(GunRoot);
        Cam.AddChild(new OmniLight3D
        {
            Position = new Vector3(0.2f, 0.05f, 0.05f),
            LightColor = new Color(1f, 0.92f, 0.85f),
            LightEnergy = 1.3f,
            OmniRange = 1.1f,
            ShadowEnabled = false,
        });

        string model = "res://assets/models/gun.glb";
        if (ResourceLoader.Exists(model))
        {
            var scene = GD.Load<PackedScene>(model);
            var inst = scene.Instantiate<Node3D>();
            inst.RotationDegrees = new Vector3(0, 0f, 0);
            GunRoot.AddChild(inst);
            CollectTint(inst);
        }
        else
        {
            BuildFallbackGun();
        }

        Muzzle = new Node3D { Position = new Vector3(0, 0.092f, -0.72f) };
        GunRoot.AddChild(Muzzle);

        _flashLight = new OmniLight3D
        {
            LightColor = Pal.Cyan,
            LightEnergy = 0f,
            OmniRange = 5f,
            ShadowEnabled = false,
        };
        Muzzle.AddChild(_flashLight);

        _flashMesh = new MeshInstance3D
        {
            Mesh = M.Ball(0.06f, 8),
            MaterialOverride = M.Neon(Pal.Cyan, 3.2f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _flashMesh.Scale = Vector3.Zero;
        Muzzle.AddChild(_flashMesh);

        SetModeColor();
    }

    readonly System.Collections.Generic.List<StandardMaterial3D> _tintMats = new();

    void CollectTint(Node node)
    {
        if (node is MeshInstance3D mi && mi.Mesh != null)
        {
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                var mat = mi.GetActiveMaterial(i);
                if (mat is not StandardMaterial3D sm) continue;
                string n = sm.ResourceName ?? "";
                var dup = (StandardMaterial3D)sm.Duplicate();
                if (dup.EmissionEnabled)
                    dup.EmissionEnergyMultiplier = Mathf.Min(dup.EmissionEnergyMultiplier, n.Contains("Core", System.StringComparison.OrdinalIgnoreCase) ? 1.0f : 1.5f);
                if (n.Contains("Metal", System.StringComparison.OrdinalIgnoreCase) ||
                    n.Contains("Edge", System.StringComparison.OrdinalIgnoreCase))
                {
                    dup.AlbedoColor = new Color(0.145f, 0.15f, 0.18f);
                    dup.Metallic = 0.8f;
                    dup.Roughness = 0.35f;
                }
                mi.SetSurfaceOverrideMaterial(i, dup);
                if (n.Contains("Cyan", System.StringComparison.OrdinalIgnoreCase) ||
                    n.Contains("Core", System.StringComparison.OrdinalIgnoreCase))
                    _tintMats.Add(dup);
            }
        }
        foreach (var c in node.GetChildren()) CollectTint(c);
    }

    void BuildFallbackGun()
    {
        _gunBody = M.Solid(new Color(0.09f, 0.1f, 0.13f), 0.35f, 0.8f);
        _gunGlow = M.Neon(Pal.Cyan, 1.9f);
        AddPart(M.Box(0.14f, 0.15f, 0.44f), new Vector3(0, 0, 0), Vector3.Zero, _gunBody);
        AddPart(M.Cyl(0.04f, 0.045f, 0.34f, 12), new Vector3(0, 0.04f, -0.52f), new Vector3(90, 0, 0), _gunBody);
        AddPart(M.Box(0.02f, 0.05f, 0.5f), new Vector3(0.075f, 0.01f, -0.16f), Vector3.Zero, _gunGlow);
        AddPart(M.Box(0.02f, 0.05f, 0.5f), new Vector3(-0.075f, 0.01f, -0.16f), Vector3.Zero, _gunGlow);
        AddPart(M.Box(0.1f, 0.04f, 0.14f), new Vector3(0, 0.1f, -0.12f), Vector3.Zero, _gunGlow);
    }

    void AddPart(Mesh mesh, Vector3 pos, Vector3 rot, Material mat)
    {
        GunRoot.AddChild(new MeshInstance3D
        {
            Mesh = mesh,
            Position = pos,
            RotationDegrees = rot,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    public Color ModeColor => Mode switch
    {
        1 => Pal.Magenta,
        2 => Pal.Lime,
        _ => Pal.Cyan,
    };

    public string ModeName => Mode switch { 1 => "RAIL", 2 => "BREAKER", _ => "PULSE" };

    void SetModeColor()
    {
        var c = ModeColor;
        if (_gunGlow != null)
        {
            _gunGlow.Emission = c;
            _gunGlow.AlbedoColor = c;
        }
        foreach (var tm in _tintMats)
        {
            tm.Emission = c;
            tm.AlbedoColor = c;
        }
        if (_flashLight != null) _flashLight.LightColor = c;
        if (_flashMesh.MaterialOverride is StandardMaterial3D fm)
        {
            fm.Emission = c;
            fm.AlbedoColor = c;
        }
    }

    // ------------------------------------------------------------------ input
    public override void _UnhandledInput(InputEvent e)
    {
        if (!Alive) return;
        var main = G.Main;
        if (main == null || main.State != Main.GameState.Playing) return;

        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            const float sens = 0.0022f;
            RotateY(-mm.Relative.X * sens);
            _pitch = Mathf.Clamp(_pitch - mm.Relative.Y * sens, -1.52f, 1.52f);
            _mouseX += mm.Relative.X;
            _mouseY += mm.Relative.Y;
        }

        if (Input.IsActionJustPressed(Controls.Mode1)) SetMode(0);
        if (Input.IsActionJustPressed(Controls.Mode2)) SetMode(1);
        if (Input.IsActionJustPressed(Controls.Mode3)) SetMode(2);
        if (Input.IsActionJustPressed(Controls.ModeNext)) SetMode((Mode + 1) % 3);
    }

    public void SetMode(int mode)
    {
        if (mode == Mode || _swapCd > 0f) return;
        Mode = mode;
        _swapCd = 0.16f;
        SetModeColor();
        Kick += 0.05f;

        // tech: mode-swapping in the air gives back one dash if you are empty
        if (!IsOnFloor() && !_airSwapUsed && DashCharges == 0)
        {
            DashCharges = 1;
            _airSwapUsed = true;
            HUD.Toast("AIR SWAP +DASH", Pal.Lime);
            FX.Ring(GlobalPosition + Vector3.Up, Pal.Lime, 0.6f, 0.25f);
        }
        AudioDirector.Play("swap", 0.5f, 1.25f);
    }

    // ------------------------------------------------------------------ movement
    public override void _PhysicsProcess(double delta)
    {
        if (!Alive) return;
        float dt = (float)delta;
        if (G.Main.State != Main.GameState.Playing) return;

        _speedMul = 1f;
        _swapCd = Mathf.Max(0, _swapCd - dt);
        _iFrames = Mathf.Max(0, _iFrames - dt);
        _wallCd = Mathf.Max(0, _wallCd - dt);
        _jumpBuffer = Mathf.Max(0, _jumpBuffer - dt);
        _dashRegen += dt;
        _ghostCd -= dt;

        if (_dashRegen > 0.62f && DashCharges < MaxDash)
        {
            DashCharges++;
            _dashRegen = 0f;
        }

        bool onFloor = IsOnFloor();
        if (onFloor)
        {
            _coyote = 0.1f;
            _doubleJumped = false;
            _airSwapUsed = false;
            _jumpCount = 0;
        }
        else _coyote = Mathf.Max(0, _coyote - dt);

        if (Input.IsActionJustPressed(Controls.Jump)) _jumpBuffer = 0.12f;

        Vector2 input = Input.GetVector(Controls.Left, Controls.Right, Controls.Forward, Controls.Back);
        Vector3 wish = (Transform.Basis * new Vector3(input.X, 0, input.Y)).Normalized();
        if (input.Length() < 0.1f) wish = Vector3.Zero;

        // walls
        Vector3 wallNormal = Vector3.Zero;
        if (!onFloor && _dashLeft <= 0)
        {
            var space = GetWorld3D().DirectSpaceState;
            Vector3[] dirs = { Transform.Basis.X, -Transform.Basis.X, Transform.Basis.Z, -Transform.Basis.Z };
            foreach (var d in dirs)
            {
                var q = PhysicsRayQueryParameters3D.Create(GlobalPosition + Vector3.Up * 1.0f, GlobalPosition + Vector3.Up * 1.0f + d * 0.85f, 1);
                q.Exclude = new Godot.Collections.Array<Rid> { GetRid() };
                var hit = space.IntersectRay(q);
                if (hit.Count > 0)
                {
                    var n = (Vector3)hit["normal"];
                    if (n.Y < 0.4f) { wallNormal = n; break; }
                }
            }
        }
        _wallSlide = wallNormal != Vector3.Zero && wish.Dot(-wallNormal) > 0.25f && Velocity.Y < 0f;

        // jumping
        if (_jumpBuffer > 0f)
        {
            if (onFloor || _coyote > 0f)
            {
                Velocity = Velocity.WithY(9.6f);
                _jumpBuffer = 0f;
                _coyote = 0f;
                _landDip = Mathf.Min(_landDip, 0.02f);
                AudioDirector.Play("jump", 0.35f, 1.0f);
                FX.Ring(GlobalPosition, Pal.Cyan, 0.7f, 0.22f);
            }
            else if (wallNormal != Vector3.Zero && _wallCd <= 0f)
            {
                Velocity = wallNormal * 10.5f + Vector3.Up * 9.0f;
                _jumpBuffer = 0f;
                _wallCd = 0.18f;
                _doubleJumped = false;
                DashCharges = MaxDash;
                AudioDirector.Play("jump", 0.5f, 1.35f);
                FX.Ring(GlobalPosition + wallNormal * 0.4f, Pal.Magenta, 0.8f, 0.25f);
                HUD.Toast("WALL JUMP", Pal.Magenta);
            }
            else if (!_doubleJumped)
            {
                Velocity = Velocity.WithY(8.6f);
                _doubleJumped = true;
                _jumpBuffer = 0f;
                AudioDirector.Play("jump", 0.4f, 1.5f);
                FX.Ring(GlobalPosition, Pal.Purple, 1.1f, 0.3f);
                _fovKick += 4f;
            }
        }

        // dash
        if (Input.IsActionJustPressed(Controls.Dash) && DashCharges > 0 && _dashLeft <= 0f)
            StartDash(wish);

        if (_dashLeft > 0f)
        {
            _dashLeft -= dt;
            Velocity = _dashDir * DashSpeed;
            if (_dashLeft <= 0f)
            {
                Velocity = _dashDir * (RunSpeed * 0.85f);
                _fovKick -= 6f;
            }
            if (_ghostCd <= 0f) { SpawnGhost(); _ghostCd = 0.025f; }
        }
        else
        {
            // horizontal
            float speedTarget = RunSpeed;
            if (input.Length() < 0.1f) speedTarget = 0f;
            float accel = onFloor ? 95f : 34f;
            var hv = Velocity.Flat().MoveToward(wish * speedTarget, accel * dt);
            Velocity = new Vector3(hv.X, Velocity.Y, hv.Z);

            // gravity
            if (!onFloor)
            {
                float g = _wallSlide ? 10f : Gravity;
                Velocity = Velocity.WithY(Velocity.Y - g * dt);
                if (_wallSlide) Velocity = Velocity.WithY(Mathf.Max(Velocity.Y, -4.5f));
            }
        }

        MoveAndSlide();

        // floor safety net
        if (GlobalPosition.Y < -14f)
        {
            GlobalPosition = G.Arena.PlayerSpawn;
            Velocity = Vector3.Zero;
            TakeDamage(18f);
            HUD.Toast("VOID BURN", Pal.Red);
        }

        if (IsOnFloor() && Velocity.Y < -1f)
        {
            _landDip = Mathf.Clamp(-Velocity.Y * 0.012f, 0.02f, 0.16f);
            AudioDirector.Play("land", 0.3f, 1f);
            FX.Dust(GlobalPosition, 5);
        }

        _trauma = Mathf.Max(0f, _trauma - dt * 1.6f);
        _hurtFlash = Mathf.Max(0f, _hurtFlash - dt * 3.2f);
    }

    void StartDash(Vector3 wish)
    {
        DashCharges--;
        _dashRegen = 0f;
        _dashDir = wish == Vector3.Zero ? -Transform.Basis.Z : wish;
        _dashLeft = 0.14f;
        _iFrames = 0.24f;
        _trauma = Mathf.Min(1f, _trauma + 0.32f);
        _fovKick += 9f;
        Kick += 0.1f;
        AudioDirector.Play("dash", 0.7f, U.Rand(0.95f, 1.1f));
        FX.Ring(GlobalPosition, Pal.Cyan, 1.2f, 0.28f);
        SpawnGhost();
    }

    void SpawnGhost()
    {
        var ghost = new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = 0.42f, Height = 1.8f },
            Position = GlobalPosition + Vector3.Up * 0.9f,
            Scale = new Vector3(1f, 1f, 1f),
            MaterialOverride = M.Transparent(ModeColor, 0.35f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        G.Main.World.AddChild(ghost);
        var tw = ghost.CreateTween();
        tw.TweenProperty(ghost, "scale", new Vector3(0.2f, 0.2f, 0.2f), 0.22f);
        tw.TweenCallback(Callable.From(ghost.QueueFree));
    }

    public void Launch(float up, Vector3 drift = default)
    {
        Velocity = new Vector3(Velocity.X + drift.X, up, Velocity.Z + drift.Z);
        _doubleJumped = false;
        _coyote = 0f;
        AudioDirector.Play("pad", 0.8f, 1f);
        _fovKick += 7f;
        FX.Ring(GlobalPosition, Pal.Cyan, 2.0f, 0.4f);
    }

    // ------------------------------------------------------------------ camera
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (!Alive)
        {
            _deathT += dt;
            float k = Mathf.Clamp(_deathT / 0.9f, 0f, 1f);
            float e = 1f - Mathf.Pow(1f - k, 3f);
            Cam.Position = new Vector3(0.18f * e, -0.75f * e, 0.1f * e);
            Cam.Rotation = new Vector3(0.25f * e, 0f, 0.45f * e);
            return;
        }
        if (G.Main == null) return;

        _shootCd = Mathf.Max(0, _shootCd - dt);
        _flashT = Mathf.Max(0, _flashT - dt);
        _fovKick = U.Damp(_fovKick, 0f, 7f, dt);
        _recoil = U.Damp(_recoil, 0f, 9f, dt);
        Kick = U.Damp(Kick, 0f, 14f, dt);
        _landDip = U.Damp(_landDip, 0f, 10f, dt);

        float speed = Velocity.Flat().Length();
        _bob += speed * dt * 0.85f;

        // camera local offset
        float bobY = Mathf.Sin(_bob * 2f) * 0.032f * Mathf.Clamp(speed / RunSpeed, 0, 1.2f);
        float bobX = Mathf.Cos(_bob) * 0.026f * Mathf.Clamp(speed / RunSpeed, 0, 1.2f);
        Vector3 shake = Vector3.Zero;
        if (_trauma > 0f)
        {
            _shakeT += dt * 38f;
            float s = _trauma * _trauma;
            shake = new Vector3(Mathf.Sin(_shakeT * 1.13f) * s * 0.11f, Mathf.Cos(_shakeT * 0.97f) * s * 0.09f, 0);
        }

        Cam.Position = new Vector3(bobX + shake.X, -_landDip + bobY + shake.Y, 0);
        float roll = -Input.GetAxis(Controls.Left, Controls.Right) * 0.022f;
        if (_dashLeft > 0f) roll += 0.09f;
        Cam.Rotation = new Vector3(0, 0, roll + Mathf.Sin(_shakeT * 1.7f) * _trauma * 0.03f);

        float targetFov = 92f + Mathf.Clamp(speed - RunSpeed, 0, 18) * 0.9f + (G.TimeStopped ? 4f : 0f);
        Cam.Fov = U.Damp(Cam.Fov, targetFov + _fovKick, 9f, dt);

        // head pitch
        float targetPitch = _pitch - _recoil;
        Head.Rotation = new Vector3(targetPitch, 0, 0);

        // gun sway + recoil
        float swayX = Mathf.Clamp(_mouseX * 0.00028f, -0.03f, 0.03f);
        float swayY = Mathf.Clamp(_mouseY * 0.00028f, -0.03f, 0.03f);
        _mouseX = U.Damp(_mouseX, 0f, 8f, dt);
        _mouseY = U.Damp(_mouseY, 0f, 8f, dt);
        var kickOffset = new Vector3(swayX, -swayY - bobY * 0.5f, Kick * 0.55f);
        GunRoot.Position = U.Damp3(GunRoot.Position, new Vector3(0.25f, -0.24f, -0.42f) + kickOffset, 18f, dt);
        GunRoot.Rotation = new Vector3(Kick * 2.2f, Mathf.DegToRad(15f) - swayX * 2f, Mathf.DegToRad(-2f) - swayX * 3f);

        _flashLight.LightEnergy = _flashT > 0 ? 2.6f : 0f;
        float fs = _flashT > 0 ? (float)GD.RandRange(0.8, 1.3) : 0f;
        _flashMesh.Scale = Vector3.One * fs;

        if (G.Main.State == Main.GameState.Playing)
        {
            if (Input.IsActionPressed(Controls.Shoot) && _shootCd <= 0f) Shoot();
        }

        Spread = Mathf.Clamp(0.15f + Velocity.Flat().Length() / RunSpeed * 0.25f + (IsOnFloor() ? 0f : 0.25f), 0f, 1f);
        if (_shootCd > 0f) Spread += 0.25f;
    }

    // ------------------------------------------------------------------ shooting
    void Shoot()
    {
        switch (Mode)
        {
            case 1: ShootRail(); break;
            case 2: ShootBreaker(); break;
            default: ShootPulse(); break;
        }
    }

    Vector3 RayDir(float spreadRad)
    {
        var basis = Cam.GlobalTransform.Basis;
        Vector3 dir = -basis.Z;
        if (spreadRad > 0)
        {
            dir = dir.Rotated(Vector3.Up, U.Rand(-spreadRad, spreadRad));
            dir = dir.Rotated(basis.X, U.Rand(-spreadRad, spreadRad));
        }
        return dir.Normalized();
    }

    GodotObject RayHit(Vector3 from, Vector3 to, out Vector3 point)
    {
        point = to;
        var q = PhysicsRayQueryParameters3D.Create(from, to, 5);
        q.Exclude = new Godot.Collections.Array<Rid> { GetRid() };
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (hit.Count == 0) return null;
        point = (Vector3)hit["position"];
        return (GodotObject)hit["collider"];
    }

    void ShootPulse()
    {
        _shootCd = 0.105f;
        var from = Cam.GlobalPosition;
        var dir = RayDir(Mathf.DegToRad(0.55f));
        var collider = RayHit(from, from + dir * 220f, out var point);
        float dmg = 12f * (G.TimeStopped ? 2f : 1f);
        bool crit = false;
        if (collider is Enemy e)
        {
            crit = e.IsCore(point);
            e.Hurt(dmg * (crit ? 2f : 1f), point, dir, crit);
        }
        FX.Tracer(Muzzle.GlobalPosition, point, Pal.Cyan, 0.035f, 0.1f);
        FX.Spark(point, Pal.Cyan, 4);
        Recoil(0.012f, 0.05f);
        AudioDirector.Play("shot", 0.55f, U.Rand(0.96f, 1.05f));
        G.Hud.Hitmarker(crit ? 1 : 0);
        G.Style.OnShot(crit);
    }

    void ShootRail()
    {
        _shootCd = 0.8f;
        var from = Cam.GlobalPosition;
        var dir = -Cam.GlobalTransform.Basis.Z;
        var collider = RayHit(from, from + dir * 240f, out var wallPoint);
        float maxDist = from.DistanceTo(wallPoint);

        Vector3 end = wallPoint;
        int pierced = 0;
        foreach (var node in GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not Enemy e || !e.Alive) continue;
            Vector3 toE = e.CorePos - from;
            float along = toE.Dot(dir);
            if (along < 0 || along > maxDist) continue;
            float perp = (toE - dir * along).Length();
            if (perp > 1.1f + e.BodyRadius * 0.4f) continue;
            e.Hurt(62f * (G.TimeStopped ? 2f : 1f), e.GlobalPosition + Vector3.Up, dir, false, true);
            pierced++;
            end = from + dir * Mathf.Min(along, maxDist);
            if (pierced > 4) break;
        }

        FX.Beam(Muzzle.GlobalPosition, end, Pal.Magenta, 0.14f, 0.35f);
        FX.Ring(end, Pal.Magenta, 0.9f, 0.3f);
        FX.Spark(end, Pal.Magenta, 10);
        Recoil(0.045f, 0.55f);
        _fovKick += 14f;
        _trauma = Mathf.Min(1f, _trauma + 0.28f);
        AudioDirector.Play("rail", 0.85f, 1f);
        G.Hud.FlashScreen(new Color(1f, 0.2f, 0.5f), 0.18f);
        G.Hud.Hitmarker(pierced > 0 ? 1 : 0);
        if (pierced > 1) HUD.Toast($"PIERCED x{pierced}", Pal.Magenta);
        G.Style.OnShot(false);
    }

    void ShootBreaker()
    {
        _shootCd = 0.7f;
        var from = Muzzle.GlobalPosition;
        var dir = -Cam.GlobalTransform.Basis.Z;
        var g = new Grenade
        {
            Position = from,
            Velocity = dir * 31f + Vector3.Up * 1.4f,
        };
        G.Main.World.AddChild(g);
        Recoil(0.03f, 0.25f);
        _fovKick += 5f;
        AudioDirector.Play("launch", 0.6f, 0.95f);
        G.Hud.Hitmarker(0);
        G.Style.OnShot(false);
    }

    void Recoil(float pitchKick, float trauma)
    {
        _recoil = Mathf.Min(0.14f, _recoil + pitchKick);
        _trauma = Mathf.Min(1f, _trauma + trauma);
        Kick += 0.07f;
        _flashT = 0.05f;
    }

    // ------------------------------------------------------------------ damage
    public void TakeDamage(float amount, Vector3? from = null)
    {
        if (!Alive || GodMode || _iFrames > 0f || G.Main.State != Main.GameState.Playing) return;
        Health -= amount;
        _hurtFlash = 1f;
        _trauma = Mathf.Min(1f, _trauma + 0.45f);
        AudioDirector.Play("hurt", 0.8f, U.Rand(0.9f, 1.1f));
        G.Hud.Hurt(amount);
        G.Style.OnHurt();
        if (Health <= 0f)
        {
            Health = 0f;
            Die();
        }
    }

    public void Heal(float amount)
    {
        if (!Alive) return;
        float before = Health;
        Health = Mathf.Min(MaxHealth, Health + amount);
        if (Health > before && amount >= 5f)
            HUD.Toast($"+{Mathf.RoundToInt(Health - before)} HP", Pal.Lime);
    }

    public void OnKill(Vector3 pos)
    {
        DashCharges = MaxDash;
        _dashRegen = 0f;
        if (GlobalPosition.DistanceTo(pos) < 5.5f)
        {
            Heal(8f);
            HUD.Toast("VAMP +8", Pal.Lime);
        }
    }

    void Die()
    {
        Alive = false;
        Velocity = Vector3.Zero;
        AudioDirector.Play("death", 1f, 1f);
        G.Style.OnDeath();
        G.Main.OnPlayerDied();
    }

    public void AddTrauma(float t) => _trauma = Mathf.Min(1f, _trauma + t);

    public void AimAt(Vector3 world)
    {
        Vector3 d = (world - Cam.GlobalPosition).Normalized();
        float yaw = Mathf.Atan2(-d.X, -d.Z);
        Rotation = new Vector3(0, yaw, 0);
        _pitch = Mathf.Asin(Mathf.Clamp(d.Y, -1f, 1f));
    }

    public float HurtAmount => _hurtFlash;
    public float Trauma => _trauma;
    public float FovKick => _fovKick;
}

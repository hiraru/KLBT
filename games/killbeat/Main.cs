using Godot;
using System;

namespace Killbeat;

public partial class Main : Node3D
{
    public enum GameState { Menu, Playing, Dead, Paused }

    public GameState State = GameState.Menu;
    public Node3D World;
    public Arena Arena;
    public Player Player;
    public Camera3D MenuCam;
    public HUD Hud;
    public Director Director;
    public Style Style;
    public ColorRect Post;
    public ShaderMaterial PostMat;
    public float DeathAnim;

    ulong _hitstopUntil;
    ulong _dropEnd;
    float _menuT;
    float _postDrop;
    float _postBeat;
    float _flashAmount;



    public override void _Ready()
    {
        Controls.Setup();
        ProcessMode = ProcessModeEnum.Always;
        G.Main = this;
        G.ResetRun();
        LoadBest();

        string adapter = RenderingServer.GetVideoAdapterName().ToLower();
        G.LowSpec = OS.GetEnvironment("KB_HQ") != "1" && (adapter.Contains("llvmpipe") || adapter.Contains("software"));
        if (OS.GetEnvironment("KB_LOW") == "1") G.LowSpec = true;
        if (FileAccess.FileExists("res://hq.txt")) G.LowSpec = false;
        if (G.LowSpec)
        {
            GetViewport().Scaling3DScale = 0.45f;
            DisplayServer.WindowSetSize(new Vector2I(1024, 576));
        }
        else
        {
            GetViewport().Scaling3DScale = 1.0f;
        }
        string envScale = OS.GetEnvironment("KB_SCALE");
        if (!string.IsNullOrEmpty(envScale))
            GetViewport().Scaling3DScale = float.Parse(envScale, System.Globalization.CultureInfo.InvariantCulture);
        BuildWorld();
        Arena = new Arena();
        AddChild(Arena);
        G.Arena = Arena;

        World = new Node3D();
        AddChild(World);

        Style = new Style();
        AddChild(Style);

        Audio = new AudioDirector();
        AddChild(Audio);

        Hud = new HUD();
        var hudLayer = new CanvasLayer { Layer = 10 };
        AddChild(hudLayer);
        hudLayer.AddChild(Hud);

        Director = new Director();
        AddChild(Director);
        G.Director = Director;

        if (!G.LowSpec) BuildPost();
        BuildMenuCamera();

        State = GameState.Menu;
        Input.MouseMode = Input.MouseModeEnum.Visible;

        if (FileAccess.FileExists("res://autostart.txt")) StartRun();
    }

    // ------------------------------------------------------------------ world
    void BuildWorld()
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = Pal.Void,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.35f, 0.25f, 0.6f),
            AmbientLightEnergy = 0.7f,
            GlowEnabled = !G.LowSpec,
            GlowIntensity = 0.85f,
            GlowStrength = 1.1f,
            GlowBloom = 0.25f,
            GlowHdrThreshold = 0.55f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = 1.05f,
        };
        if (env.HasMethod("set_fog_enabled"))
        {
            env.FogEnabled = !G.LowSpec;
            env.FogLightColor = new Color(0.04f, 0.01f, 0.08f);
            env.FogDensity = 0.0035f;
        }

        AddChild(new WorldEnvironment { Environment = env });

        var sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-52f, 38f, 0),
            LightColor = new Color(0.65f, 0.6f, 1f),
            LightEnergy = 0.9f,
            ShadowEnabled = !G.LowSpec,
            DirectionalShadowMaxDistance = 55f,
        };
        AddChild(sun);
    }

    public AudioDirector Audio { get; private set; }

    void BuildMenuCamera()
    {
        MenuCam = new Camera3D { Fov = 72f, Far = 500f, Current = true };
        AddChild(MenuCam);
        MenuCam.Position = new Vector3(0, 15f, 32);
        MenuCam.Fov = 62f;
        MenuCam.LookAt(new Vector3(0, 2.5f, 0), Vector3.Up);
    }

    void BuildPost()
    {
        var layer = new CanvasLayer { Layer = 5 };
        AddChild(layer);
        PostMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/post.gdshader") };
        Post = new ColorRect
        {
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = PostMat,
        };
        layer.AddChild(Post);
        Post.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    // ------------------------------------------------------------------ run
    public void StartRun()
    {
        if (World != null)
        {
            RemoveChild(World);
            World.QueueFree();
        }
        World = new Node3D();
        AddChild(World);

        G.ResetRun();
        G.Score = 0;
        G.Kills = 0;
        G.RunTime = 0;
        G.Wave = 0;
        _dropEnd = 0;
        _postDrop = 0;
        DeathAnim = 0;

        Player = new Player { Position = Arena.PlayerSpawn };
        World.AddChild(Player);
        G.Player = Player;
        if (FileAccess.FileExists("res://demo.txt"))
        {
            Player.GodMode = true;
            World.AddChild(new DemoBot());
        }

        Director.StartRun();
        Hud.ResetRunHud();
        Audio.OnRunStart();
        Audio.SetIntensity(0.4f);
        Audio.SetTimeStop(false);
        G.TimeStopped = false;

        MenuCam.Current = false;
        Player.Cam.Current = true;
        State = GameState.Playing;
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        AudioDirector.Play("wave", 0.7f, 1.25f);
    }

    void GoMenu()
    {
        if (World != null)
        {
            RemoveChild(World);
            World.QueueFree();
            World = new Node3D();
            AddChild(World);
        }
        Player = null;
        G.Player = null;
        Director.Stop();
        G.TimeStopped = false;
        Audio.SetTimeStop(false);
        State = GameState.Menu;
        GetTree().Paused = false;
        MenuCam.Current = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        DeathAnim = 0;
        Style.Reset();
        Audio.SetIntensity(0.45f);
    }

    public void OnPlayerDied()
    {
        State = GameState.Dead;
        DeathAnim = 1f;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Director.Stop();
        Audio.SetIntensity(0.12f);
        if (G.Score > G.BestScore)
        {
            G.BestScore = G.Score;
            SaveBest();
        }
        if (G.TimeStopped)
        {
            G.TimeStopped = false;
            Audio.SetTimeStop(false);
        }
    }

    // ------------------------------------------------------------------ drop
    public void ActivateDrop()
    {
        if (G.TimeStopped || State != GameState.Playing) return;
        if (Style == null || !Style.DropReady) return;

        G.TimeStopped = true;
        _dropEnd = Time.GetTicksMsec() + 3200;
        G.StopLeft = 3.2f;
        Style.ConsumeDrop();
        Audio.SetTimeStop(true);
        Hud.Banner("DROP THE BEAT", "ВРЕМЯ СТОИТ. ТЫ — НЕТ.", Pal.Magenta);
        Hud.FlashScreen(Pal.Bone, 0.75f);
        RequestHitstop(90f);
        AudioDirector.Play("ready", 0.9f, 0.8f);
        _flashAmount = 0.5f;

        foreach (var n in GetTree().GetNodesInGroup("enemies"))
            if (n is Enemy e)
            {
                FX.Ring(e.GlobalPosition + Vector3.Up * 0.8f, Pal.Magenta, 1.8f, 0.5f);
                AudioDirector.PlayAt("portal", e.GlobalPosition, 0.4f, 1.4f);
            }
    }

    void EndDrop()
    {
        G.TimeStopped = false;
        G.StopLeft = 0f;
        Audio.SetTimeStop(false);
        HUD.Toast("TIME RESUMES", Pal.Cyan);
        Hud.FlashScreen(Pal.Cyan, 0.35f);
        AudioDirector.Play("ready", 0.6f, 1.3f);
    }

    public void RequestHitstop(float ms)
    {
        ulong until = Time.GetTicksMsec() + (ulong)ms;
        if (until > _hitstopUntil) _hitstopUntil = until;
    }

    // ------------------------------------------------------------------ frame
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _menuT += dt;
        UpdateHitstop();

        if (State == GameState.Menu)
        {
            float r = 34f;
            float a = _menuT * 0.06f + 0.5f;
            MenuCam.Position = new Vector3(Mathf.Sin(a) * r, 13.5f + Mathf.Sin(_menuT * 0.3f) * 1.4f, Mathf.Cos(a) * r);
            MenuCam.LookAt(new Vector3(0, 2.2f, 0), Vector3.Up);
            Arena.Beat = Audio.BeatPulse * 0.7f;
        }
        else
        {
            Arena.Beat = Audio.BeatPulse;
        }

        if (State == GameState.Playing)
        {
            G.RunTime += dt;
            if (G.TimeStopped)
            {
                ulong now = Time.GetTicksMsec();
                if (now >= _dropEnd) EndDrop();
                else G.StopLeft = (_dropEnd - now) / 1000f;
            }
            if (Style != null)
                Audio.SetIntensity(Mathf.Clamp(0.4f + Style.Heat / 100f * 0.6f, 0f, 1f));
        }

        if (State == GameState.Playing && Player != null && Player.Alive &&
            FileAccess.FileExists("res://die.txt") && G.RunTime > 7f)
            Player.TakeDamage(9999f);
        DeathAnim = Mathf.Max(0f, DeathAnim - dt * 2.8f);
        _postDrop = U.Damp(_postDrop, G.TimeStopped ? 1f : 0f, 12f, dt);
        _postBeat = U.Damp(_postBeat, (Audio?.BeatPulse ?? 0f), 18f, dt);
        _flashAmount = Mathf.Max(0f, _flashAmount - dt * 3f);
        UpdatePost();
    }

    void UpdatePost()
    {
        if (PostMat == null) return;
        var p = Player;
        float hurt = p != null && p.Alive ? p.HurtAmount : 0f;
        if (p != null && p.Health < 30f && p.Alive)
            hurt = Mathf.Max(hurt, 0.2f + 0.12f * Mathf.Sin((float)Time.GetTicksMsec() / 120f));
        float speed = 0f;
        if (p != null)
        {
            speed = Mathf.Clamp((p.Velocity.Flat().Length() - 10f) / 28f, 0f, 1f) + p.Trauma * 0.15f;
            speed = Mathf.Clamp(speed, 0f, 1f);
        }

        PostMat.SetShaderParameter("beat", _postBeat);
        PostMat.SetShaderParameter("hurt", hurt);
        PostMat.SetShaderParameter("drop", _postDrop);
        PostMat.SetShaderParameter("flash", _flashAmount * 0.1f);
        PostMat.SetShaderParameter("speed", speed);
        PostMat.SetShaderParameter("aberration", 1f + p?.Trauma ?? 1f);
        PostMat.SetShaderParameter("time_s", (float)(Time.GetTicksMsec() / 1000.0));
    }

    void UpdateHitstop()
    {
        ulong now = Time.GetTicksMsec();
        bool active = now < _hitstopUntil;
        float want = active ? 0.035f : 1f;
        if (!Mathf.IsEqualApprox(Engine.TimeScale, want)) Engine.TimeScale = want;
    }

    // ------------------------------------------------------------------ input
    public override void _UnhandledInput(InputEvent e)
    {
        if (State == GameState.Menu && e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            AudioDirector.Play("ui", 0.6f, 1f);
            StartRun();
            return;
        }
        if (e.IsActionPressed(Controls.Confirm))
        {
            if (State == GameState.Menu || State == GameState.Dead)
            {
                StartRun();
                return;
            }
        }
        if (e.IsActionPressed(Controls.Restart) && (State == GameState.Dead || State == GameState.Paused))
        {
            if (GetTree().Paused) GetTree().Paused = false;
            StartRun();
            return;
        }
        if (e.IsActionPressed(Controls.Pause))
        {
            if (State == GameState.Playing) PauseGame();
            else if (State == GameState.Paused) ResumeGame();
            else if (State == GameState.Dead) GoMenu();
        }
        if (e is InputEventKey { PhysicalKeycode: Key.F11, Pressed: true })
        {
            var mode = DisplayServer.WindowGetMode();
            DisplayServer.WindowSetMode(mode == DisplayServer.WindowMode.Fullscreen
                ? DisplayServer.WindowMode.Windowed
                : DisplayServer.WindowMode.Fullscreen);
        }
    }

    void PauseGame()
    {
        State = GameState.Paused;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Audio.SetIntensity(0.15f);
    }

    void ResumeGame()
    {
        State = GameState.Playing;
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    // ------------------------------------------------------------------ save
    void LoadBest()
    {
        var cf = new ConfigFile();
        if (cf.Load("user://killbeat.cfg") == Error.Ok)
            G.BestScore = (int)cf.GetValue("score", "best", 0);
    }

    void SaveBest()
    {
        var cf = new ConfigFile();
        cf.SetValue("score", "best", G.BestScore);
        cf.Save("user://killbeat.cfg");
    }
}

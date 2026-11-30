using Godot;
using System;

namespace Killbeat;

/// <summary>Dev viewer: spins the imported models so orientation and scale can be checked.</summary>
public partial class Viewer : Node3D
{
    Camera3D _cam;
    float _t;
    Node3D _pivot;

    public override void _Ready()
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.01f, 0.005f, 0.02f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.5f, 0.3f, 0.8f),
            AmbientLightEnergy = 1.0f,
            GlowEnabled = true,
            GlowIntensity = 1f,
            GlowBloom = 0.3f,
            GlowHdrThreshold = 0.6f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
        };
        AddChild(new WorldEnvironment { Environment = env });

        var ground = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(30, 30) },
            MaterialOverride = M.Solid(new Color(0.03f, 0.02f, 0.05f), 0.4f, 0.5f),
        };
        AddChild(ground);

        _pivot = new Node3D();
        AddChild(_pivot);

        string[] names = { "crawler", "spitter", "brute" };
        for (int i = 0; i < names.Length; i++)
        {
            string path = $"res://assets/models/{names[i]}.glb";
            if (!ResourceLoader.Exists(path)) continue;
            var inst = GD.Load<PackedScene>(path).Instantiate<Node3D>();
            inst.Position = new Vector3((i - 1) * 3.2f, 0, 0);
            Color tint = i == 0 ? Pal.Orange : i == 1 ? Pal.Purple : Pal.Red;
            ModelStyle.Apply(inst, tint);
            _pivot.AddChild(inst);
            var label = new Label3D
            {
                Text = names[i].ToUpper(),
                Position = new Vector3((i - 1) * 3.2f, 3.6f, 0),
                FontSize = 64,
                PixelSize = 0.006f,
                Modulate = Pal.Cyan,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
            };
            AddChild(label);
        }

        var l1 = new OmniLight3D
        {
            Position = new Vector3(-4, 3, 4), LightColor = Pal.Cyan, LightEnergy = 9f, OmniRange = 22f, ShadowEnabled = false,
        };
        var l2 = new OmniLight3D
        {
            Position = new Vector3(4, 3, 3), LightColor = Pal.Magenta, LightEnergy = 9f, OmniRange = 22f, ShadowEnabled = false,
        };
        AddChild(l1);
        AddChild(l2);

        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-45, 25, 0),
            LightColor = new Color(0.7f, 0.75f, 1f),
            LightEnergy = 0.7f,
        });
        _cam = new Camera3D { Fov = 55f, Current = true, Far = 200f };
        AddChild(_cam);
        _cam.Position = new Vector3(0, 1.9f, 6.2f);
        _cam.LookAt(new Vector3(0, 1.0f, 0), Vector3.Up);
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        _pivot.Rotation = new Vector3(0, _t * 0.35f, 0);
    }
}

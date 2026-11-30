using Godot;
using System;

namespace Killbeat;

/// <summary>Attract-mode / capture bot. Only exists when res://demo.txt is present.</summary>
public partial class DemoBot : Node
{
    float _t, _dashCd, _jumpCd;
    bool _dropDone;
    int _lastModeSwap;
    bool _forceDrop;

    public override void _Ready()
    {
        _forceDrop = FileAccess.FileExists("res://dropdemo.txt");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (G.Main == null || G.Main.State != Main.GameState.Playing) return;
        var p = G.Player;
        if (p == null || !p.Alive) return;
        float dt = (float)delta;
        _t += dt;
        _dashCd -= dt;
        _jumpCd -= dt;

        Enemy best = null;
        float bd = 1e9f;
        Enemy nearest = null;
        float nd = 1e9f;
        foreach (var n in GetTree().GetNodesInGroup("enemies"))
        {
            if (n is not Enemy e || !e.Alive) continue;
            float d = e.GlobalPosition.DistanceTo(p.GlobalPosition);
            if (d < nd) { nd = d; nearest = e; }
            if (d < bd && HasLos(p, e)) { bd = d; best = e; }
        }
        if (best == null) { best = nearest; bd = nd; }

        if (best != null)
        {
            p.AimAt(best.GlobalPosition + Vector3.Up * 0.9f);
            Input.ActionPress(Controls.Shoot);

            if (bd > 17f) { Input.ActionPress(Controls.Forward); Input.ActionRelease(Controls.Back); }
            else if (bd < 10f) { Input.ActionPress(Controls.Back); Input.ActionRelease(Controls.Forward); }
            else { Input.ActionRelease(Controls.Forward); Input.ActionRelease(Controls.Back); }

            bool left = Mathf.Sin(_t * 0.9f) > 0;
            if (left) { Input.ActionPress(Controls.Left); Input.ActionRelease(Controls.Right); }
            else { Input.ActionPress(Controls.Right); Input.ActionRelease(Controls.Left); }

            if (_dashCd <= 0f) { Input.ActionPress(Controls.Dash); _dashCd = 0.9f; }
            else Input.ActionRelease(Controls.Dash);
        }
        else
        {
            Input.ActionRelease(Controls.Shoot);
            Input.ActionRelease(Controls.Forward);
            Input.ActionRelease(Controls.Back);
            Input.ActionRelease(Controls.Left);
            Input.ActionRelease(Controls.Right);
            p.AimAt(new Vector3(0, 2.5f, 0));
            Input.ActionPress(Controls.Forward);
        }

        if (_jumpCd <= 0f) { Input.ActionPress(Controls.Jump); _jumpCd = 1.4f; }
        else Input.ActionRelease(Controls.Jump);

        if ((int)(_t / 4f) != _lastModeSwap)
        {
            _lastModeSwap = (int)(_t / 4f);
            p.SetMode((p.Mode + 1) % 3);
        }
        if (_forceDrop && _t > 5f && !_dropDone && G.Style != null)
        {
            _dropDone = true;
            G.Style.Drop = 100f;
            G.Main.ActivateDrop();
        }
        if ((int)(_t * 10) % 50 == 0) { }

    }

    static bool HasLos(Player p, Enemy e)
    {
        var from = p.Cam.GlobalPosition;
        var q = PhysicsRayQueryParameters3D.Create(from, e.CorePos, 1);
        var hit = p.GetWorld3D().DirectSpaceState.IntersectRay(q);
        return hit.Count == 0;
    }

    public override void _ExitTree()
    {
        Input.ActionRelease(Controls.Shoot);
        Input.ActionRelease(Controls.Forward);
        Input.ActionRelease(Controls.Back);
        Input.ActionRelease(Controls.Left);
        Input.ActionRelease(Controls.Right);
        Input.ActionRelease(Controls.Dash);
        Input.ActionRelease(Controls.Jump);
    }
}

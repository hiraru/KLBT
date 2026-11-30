using Godot;
using System;
using System.Collections.Generic;

namespace Killbeat;

/// <summary>All 2D: HUD, menu, death screen, kill feed, popups.</summary>
public partial class HUD : Control
{
    class FeedItem
    {
        public string Text = "";
        public Color Color;
        public float T;
    }

    Font _display, _mono;
    readonly List<FeedItem> _feed = new();
    float _t;
    float _hitT;
    int _hitKind;
    float _hurtT;
    float _hurtAmt;
    float _flashT;
    float _flashStrength;
    Color _flashColor = Colors.White;
    string _toastText = "";
    Color _toastColor = Pal.Bone;
    float _toastT;
    string _bannerText = "";
    string _bannerSub = "";
    Color _bannerColor = Pal.Cyan;
    float _bannerT;
    string _killPopup = "";
    Color _killPopupColor = Pal.Bone;
    float _killPopupT;
    float _shownScore;
    float _menuT;
    string _lastRank = "D";
    float _rankPop;
    float _runHintT = 9f;

    public override void _Ready()
    {
        G.Hud = this;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        _display = new SystemFont
        {
            FontNames = new[] { "Impact", "Arial Black", "DejaVu Sans Condensed", "DejaVu Sans" },
            FontWeight = 700,
        };
        _mono = new SystemFont
        {
            FontNames = new[] { "JetBrains Mono ExtraBold", "JetBrains Mono", "DejaVu Sans Mono" },
            FontWeight = 700,
        };
    }

    // ------------------------------------------------------------------ api
    public static void Toast(string text, Color color)
    {
        if (G.Hud == null) return;
        G.Hud._toastText = text;
        G.Hud._toastColor = color;
        G.Hud._toastT = 1.25f;
    }

    public void Banner(string text, string sub, Color color)
    {
        _bannerText = text;
        _bannerSub = sub;
        _bannerColor = color;
        _bannerT = 2.1f;
    }

    public void Hitmarker(int kind)
    {
        _hitT = 1f;
        _hitKind = kind;
    }

    public void Hurt(float amount)
    {
        _hurtT = 1f;
        _hurtAmt = Mathf.Clamp(amount / 25f, 0.3f, 1.4f);
    }

    public void FlashScreen(Color color, float strength)
    {
        _flashT = 1f;
        _flashColor = color;
        _flashStrength = Mathf.Clamp(strength, 0f, 1f);
    }

    public void KillPopup(Enemy e, int gained, float mult)
    {
        _killPopup = $"+{gained}";
        _killPopupColor = e.Tint;
        _killPopupT = 1.1f;
        AddFeed($"{e.Type.ToString().ToUpper()}  ×{mult:0.0}", e.Tint);
    }

    void AddFeed(string text, Color color)
    {
        _feed.Insert(0, new FeedItem { Text = text, Color = color, T = 3.2f });
        if (_feed.Count > 6) _feed.RemoveAt(_feed.Count - 1);
    }

    public void ResetRunHud()
    {
        _runHintT = 9f;
        _lastRank = "D";
        _shownScore = 0;
        _feed.Clear();
        _bannerT = 0f;
        _toastT = 0f;
        _hitT = 0f;
        _hurtT = 0f;
        _flashT = 0f;
        _killPopupT = 0f;
        _rankPop = 0f;
    }

    // ------------------------------------------------------------------ update
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        _hitT = Mathf.Max(0f, _hitT - dt * 3.4f);
        _hurtT = Mathf.Max(0f, _hurtT - dt * 2.2f);
        _flashT = Mathf.Max(0f, _flashT - dt * 5f);
        _toastT = Mathf.Max(0f, _toastT - dt);
        _bannerT = Mathf.Max(0f, _bannerT - dt);
        _killPopupT = Mathf.Max(0f, _killPopupT - dt);
        _rankPop = Mathf.Max(0f, _rankPop - dt * 3f);
        if (G.Main != null && G.Main.State == Main.GameState.Playing) _runHintT -= dt;
        for (int i = _feed.Count - 1; i >= 0; i--)
        {
            _feed[i].T -= dt;
            if (_feed[i].T <= 0f) _feed.RemoveAt(i);
        }
        _shownScore = _shownScore <= 0 ? G.Score : U.Damp(_shownScore, G.Score, 8f, dt);

        if (G.Style != null)
        {
            string r = G.Style.Rank;
            if (r != _lastRank)
            {
                if (r.Length > _lastRank.Length)
                {
                    _rankPop = 1f;
                    Toast($"STYLE {r} // {G.Style.RankWord}", G.Style.RankColor);
                    AudioDirector.Play("ui", 0.5f, 1.1f);
                }
                _lastRank = r;
            }
        }
        QueueRedraw();
    }

    // ------------------------------------------------------------------ draw
    public override void _Draw()
    {
        if (G.Main == null) return;
        var s = Size;
        if (s.X < 10 || s.Y < 10) return;

        if (G.Main.State == Main.GameState.Menu)
        {
            DrawMenu(s);
            return;
        }

        DrawGame(s);
        if (G.Main.State == Main.GameState.Dead) DrawDeath(s);
        if (G.Main.State == Main.GameState.Paused) DrawPause(s);
    }

    // ------------------------------------------------------------------ helpers
    void Tx(string text, Vector2 pos, int size, Color color, bool display = false,
            HorizontalAlignment align = HorizontalAlignment.Left, float width = -1f, int outline = 0)
    {
        var f = display ? _display : _mono;
        if (outline > 0)
            DrawStringOutline(f, pos, text, align, width, size, outline, new Color(0.01f, 0f, 0.02f, 0.9f));
        DrawString(f, pos, text, align, width, size, color);
    }

    void TxR(string text, float rightX, float baseline, int size, Color color, bool display = false, int outline = 0)
    {
        float w = TextW(text, size, display);
        Tx(text, new Vector2(rightX - w, baseline), size, color, display, HorizontalAlignment.Left, -1, outline);
    }

    float TextW(string text, int size, bool display = false)
    {
        var f = display ? _display : _mono;
        return f.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
    }

    void Center(string text, float y, int size, Color color, bool display = false, int outline = 0)
    {
        float w = TextW(text, size, display);
        Tx(text, new Vector2((Size.X - w) * 0.5f, y), size, color, display, HorizontalAlignment.Left, -1, outline);
    }

    void Panel(Vector2 pos, Vector2 size, Color fill, Color border)
    {
        DrawRect(new Rect2(pos, size), fill);
        DrawRect(new Rect2(pos, size), border, false, 1.5f);
    }

    // ------------------------------------------------------------------ game
    void DrawGame(Vector2 s)
    {
        float W = s.X, H = s.Y;
        float cx = W * 0.5f, cy = H * 0.5f;
        var pl = G.Player;
        var st = G.Style;

        BeatBars(W, H);

        // corner brackets
        Color br = new Color(0.16f, 0.95f, 1f, 0.28f);
        float m = 18f, len = 26f;
        DrawLine(new Vector2(m, m), new Vector2(m + len, m), br, 2);
        DrawLine(new Vector2(m, m), new Vector2(m, m + len), br, 2);
        DrawLine(new Vector2(W - m, m), new Vector2(W - m - len, m), br, 2);
        DrawLine(new Vector2(W - m, m), new Vector2(W - m, m + len), br, 2);
        DrawLine(new Vector2(m, H - m), new Vector2(m + len, H - m), br, 2);
        DrawLine(new Vector2(m, H - m), new Vector2(m, H - m - len), br, 2);
        DrawLine(new Vector2(W - m, H - m), new Vector2(W - m - len, H - m), br, 2);
        DrawLine(new Vector2(W - m, H - m), new Vector2(W - m, H - m - len), br, 2);

        if (pl == null) return;

        // ---------------------------------------------------------- crosshair
        bool ready = st != null && st.DropReady;
        Color ch = G.TimeStopped ? Pal.Magenta : (ready ? Pal.Lime : Pal.Bone);
        float gap = 7f + pl.Spread * 20f;
        float dash = 11f;
        float a = pl.Health < 30f ? 0.6f + 0.4f * Mathf.Sin(_t * 14f) : 1f;
        ch = ch.Alpha(a);
        var outline = new Color(0.02f, 0f, 0.04f, 0.85f);
        DrawLine(new Vector2(cx - gap - dash, cy), new Vector2(cx - gap, cy), outline, 4.5f, true);
        DrawLine(new Vector2(cx + gap, cy), new Vector2(cx + gap + dash, cy), outline, 4.5f, true);
        DrawLine(new Vector2(cx, cy - gap - dash), new Vector2(cx, cy - gap), outline, 4.5f, true);
        DrawLine(new Vector2(cx, cy + gap), new Vector2(cx, cy + gap + dash), outline, 4.5f, true);
        DrawLine(new Vector2(cx - gap - dash, cy), new Vector2(cx - gap, cy), ch, 2.2f, true);
        DrawLine(new Vector2(cx + gap, cy), new Vector2(cx + gap + dash, cy), ch, 2.2f, true);
        DrawLine(new Vector2(cx, cy - gap - dash), new Vector2(cx, cy - gap), ch, 2.2f, true);
        DrawLine(new Vector2(cx, cy + gap), new Vector2(cx, cy + gap + dash), ch, 2.2f, true);
        DrawCircle(new Vector2(cx, cy), 2.2f, outline);
        DrawCircle(new Vector2(cx, cy), 1.4f, ch);

        // beat ring
        float bp = G.Audio?.BeatPulse ?? 0f;
        DrawArc(new Vector2(cx, cy), 30f + bp * 10f, 0, Mathf.Tau, 48, ch.Alpha(0.2f + bp * 0.25f), 1.6f, true);

        if (_hitT > 0f)
        {
            Color hc = _hitKind == 1 ? Pal.Orange : Pal.Bone;
            hc = hc.Alpha(_hitT);
            for (int i = 0; i < 4; i++)
            {
                float sx = i % 2 == 0 ? -1 : 1;
                float sy = i < 2 ? -1 : 1;
                var p0 = new Vector2(cx + sx * 7f, cy + sy * 7f);
                var p1 = new Vector2(cx + sx * 17f, cy + sy * 17f);
                DrawLine(p0, p1, hc, 2.5f, true);
            }
        }

        // ---------------------------------------------------------- health
        float hp = pl.Health;
        Color hpCol = hp > 55f ? Pal.Lime : hp > 25f ? Pal.Orange : Pal.Red;
        Tx("HP", new Vector2(44, H - 126), 13, new Color(0.7f, 0.68f, 0.8f), false, HorizontalAlignment.Left, -1, 0);
        Tx(Mathf.RoundToInt(hp).ToString(), new Vector2(42, H - 76), 54, hpCol, true, HorizontalAlignment.Left, -1, 5);

        var barPos = new Vector2(44, H - 56);
        float bw = 250f, bh = 14f;
        DrawRect(new Rect2(barPos, new Vector2(bw, bh)), new Color(0.05f, 0.02f, 0.08f, 0.9f));
        int segs = 20;
        float sw = (bw - 4f) / segs;
        for (int i = 0; i < segs; i++)
        {
            float f = Mathf.Clamp(hp / Player.MaxHealth * segs - i, 0f, 1f);
            if (f <= 0f) continue;
            var c = hpCol.Alpha(0.85f);
            DrawRect(new Rect2(barPos + new Vector2(2 + i * sw, 2), new Vector2(sw - 2, bh - 4)), c);
        }
        DrawRect(new Rect2(barPos, new Vector2(bw, bh)), new Color(0.6f, 0.55f, 0.8f, 0.35f), false, 1f);

        // dashes
        for (int i = 0; i < Player.MaxDash; i++)
        {
            var p = new Vector2(46 + i * 32f, H - 34f);
            bool avail = pl.DashCharges > i;
            var c = avail ? Pal.Cyan : new Color(0.2f, 0.2f, 0.32f);
            DrawLine(p, p + new Vector2(22, 0), c, 5f);
            DrawLine(p + new Vector2(22, 0), p + new Vector2(26, -5), c, 3f);
        }

        // ---------------------------------------------------------- score / wave
        Tx("SCORE", new Vector2(44, 44), 12, new Color(0.65f, 0.62f, 0.8f));
        Tx(U.Fmt(Mathf.RoundToInt(_shownScore)), new Vector2(42, 80), 34, Pal.Bone, false, HorizontalAlignment.Left, -1, 3);
        Tx($"BEST {U.Fmt(G.BestScore)}", new Vector2(44, 100), 11, new Color(0.55f, 0.52f, 0.7f));

        Tx($"WAVE {Mathf.Max(1, G.Wave):00}", new Vector2(44, 138), 26, Pal.Cyan, true, HorizontalAlignment.Left, -1, 4);
        Tx($"KILLS {G.Kills}", new Vector2(44, 158), 12, new Color(0.65f, 0.62f, 0.8f));

        if (G.Director != null)
            Tx($"ENEMIES {G.Director.Remaining:00}", new Vector2(0, 166), 12, new Color(0.7f, 0.68f, 0.85f), false, HorizontalAlignment.Center, W);

        // ---------------------------------------------------------- brute bar
        if (G.Director != null)
        {
            Enemy brute = null;
            foreach (var e in G.Director.Alive)
                if (GodotObject.IsInstanceValid(e) && e.Alive && e.Type == Enemy.Kind.Brute) { brute = e; break; }
            if (brute != null)
            {
                float bwd = 340f, by = 58f;
                var bpos = new Vector2(W * 0.5f - bwd * 0.5f, by);
                DrawRect(new Rect2(bpos, new Vector2(bwd, 7)), new Color(0.05f, 0.01f, 0.03f, 0.9f));
                float bf = Mathf.Clamp(brute.Health / brute.MaxHealth, 0f, 1f);
                DrawRect(new Rect2(bpos, new Vector2(bwd * bf, 7)), Pal.Red);
                Tx("BRUTE", new Vector2(bpos.X, by - 6), 10, Pal.Red);
                TxR($"{Mathf.CeilToInt(brute.Health)}", bpos.X + bwd, by - 6, 10, Pal.Red);
            }
        }

        // ---------------------------------------------------------- drop meter
        float dw = 400f, dh = 16f;
        var dp = new Vector2(W * 0.5f - dw * 0.5f, 28f);
        float dropK = st?.Drop ?? 0f;
        DrawRect(new Rect2(dp, new Vector2(dw, dh)), new Color(0.04f, 0.015f, 0.07f, 0.85f));
        int ds = 20;
        float dsw = (dw - 4) / ds;
        for (int i = 0; i < ds; i++)
        {
            bool on = dropK / 100f * ds > i;
            if (!on) continue;
            Color c = ready ? Pal.Lime.Lerp(Pal.Bone, 0.3f + 0.3f * Mathf.Sin(_t * 12f)) : Pal.Cyan.Lerp(Pal.Magenta, (float)i / ds);
            DrawRect(new Rect2(dp + new Vector2(2 + i * dsw, 2), new Vector2(dsw - 2, dh - 4)), c);
        }
        DrawRect(new Rect2(dp, new Vector2(dw, dh)), ready ? Pal.Lime : new Color(0.5f, 0.45f, 0.7f, 0.4f), false, 1.5f);
        Tx("DROP", new Vector2(dp.X, dp.Y - 8), 12, new Color(0.7f, 0.68f, 0.85f));
        TxR(ready ? "Q // READY" : $"Q // {Mathf.RoundToInt(dropK)}%", dp.X + dw, dp.Y - 8, 12,
            ready ? Pal.Lime : new Color(0.7f, 0.68f, 0.85f));
        if (ready)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(_t * 9f);
            DrawRect(new Rect2(dp, new Vector2(dw, dh)), Pal.Lime.Alpha(0.2f + k * 0.3f), false, 2f);
        }

        // ---------------------------------------------------------- weapon
        float wx = W - 44f;
        TxR(pl.ModeName, wx, H - 54, 38, pl.ModeColor, true, 5);
        TxR("MODE", wx, H - 78, 11, new Color(0.65f, 0.62f, 0.8f));
        for (int i = 0; i < 3; i++)
        {
            bool on = pl.Mode == i;
            var c = on ? (i switch { 1 => Pal.Magenta, 2 => Pal.Lime, _ => Pal.Cyan }) : new Color(0.2f, 0.2f, 0.3f);
            float bx = wx - 118f + i * 40f;
            DrawRect(new Rect2(new Vector2(bx, H - 34f), new Vector2(34, 6)), c);
            Tx((i + 1).ToString(), new Vector2(bx + 13, H - 40f), 11, c, false, HorizontalAlignment.Center, 20);
        }

        // ---------------------------------------------------------- style rank
        if (st != null)
        {
            float rx = W - 54f;
            float ry = H * 0.40f;
            float pop = _rankPop * 12f;
            TxR(st.Rank, rx + pop, ry - pop, 100, st.RankColor, true, 8);
            TxR($"×{st.Mult:0.0}", rx, ry + 34, 34, Pal.Bone, true, 4);
            TxR(st.RankWord, rx, ry + 54, 12, st.RankColor);

            // vertical heat
            var hb = new Vector2(W - 26f, H * 0.30f);
            DrawRect(new Rect2(hb, new Vector2(6, 190)), new Color(0.06f, 0.02f, 0.1f, 0.8f));
            DrawRect(new Rect2(hb + new Vector2(0, 190 * (1f - st.Heat / 100f)), new Vector2(6, 190 * st.Heat / 100f)), st.RankColor);
        }

        // ---------------------------------------------------------- kill feed
        float fy = 196f;
        foreach (var f in _feed)
        {
            float al = Mathf.Clamp(f.T / 0.8f, 0f, 1f);
            Tx(f.Text, new Vector2(44f, fy), 14, f.Color.Alpha(al));
            fy += 21f;
        }

        // ---------------------------------------------------------- toast
        if (_toastT > 0f)
        {
            float k = Mathf.Clamp(_toastT / 0.2f, 0f, 1f);
            float pop = 1f + (1f - Mathf.Clamp(_toastT / 1.25f, 0f, 1f)) * 0.15f;
            var pos = new Vector2(cx, H * 0.60f);
            var col = _toastColor.Alpha(k);
            float tw = TextW(_toastText, 24, true);
            DrawSetTransform(pos, 0, Vector2.One * pop);
            Tx(_toastText, new Vector2(-tw * 0.5f, 0), 24, col, true, HorizontalAlignment.Left, -1, 4);
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }

        // ---------------------------------------------------------- kill popup
        if (_killPopupT > 0f)
        {
            float al = Mathf.Clamp(_killPopupT / 0.4f, 0f, 1f);
            float rise = (1.1f - _killPopupT) * 45f;
            Tx(_killPopup, new Vector2(cx + 70, cy - 40 - rise), 30, _killPopupColor.Alpha(al), true, HorizontalAlignment.Left, -1, 4);
        }

        // ---------------------------------------------------------- banner
        if (_bannerT > 0f)
        {
            float al = Mathf.Clamp(_bannerT / 0.3f, 0f, 1f);
            float k = Mathf.Clamp((2.1f - _bannerT) / 0.2f, 0f, 1f);
            float scale = 0.92f + k * 0.08f;
            DrawSetTransform(new Vector2(cx, H * 0.265f), 0, Vector2.One * scale);
            float w = TextW(_bannerText, 64, true);
            Tx(_bannerText, new Vector2(-w * 0.5f, 0), 64, _bannerColor.Alpha(al), true, HorizontalAlignment.Left, -1, 8);
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            Center(_bannerSub, H * 0.265f + 56, 14, _bannerColor.Alpha(al * 0.85f));
        }

        // ---------------------------------------------------------- time stop
        if (G.TimeStopped)
        {
            float left = G.StopLeft;
            Center("TIME // STOP", H * 0.145f, 26, Pal.Magenta, true, 5);
            float k = Mathf.Clamp(left / 3.2f, 0f, 1f);
            DrawRect(new Rect2(new Vector2(cx - 120, H * 0.155f), new Vector2(240, 4)), new Color(1f, 0.1f, 0.4f, 0.25f));
            DrawRect(new Rect2(new Vector2(cx - 120, H * 0.155f), new Vector2(240 * k, 4)), Pal.Magenta);
        }

        // ---------------------------------------------------------- run hint
        if (_runHintT > 0f && G.Wave <= 1)
        {
            float al = Mathf.Clamp(_runHintT / 1.5f, 0f, 1f) * 0.8f;
            Center("WASD — БЕГ   SPACE — ПРЫЖОК ×2   SHIFT — РЫВОК   ЛКМ — ОГОНЬ   1-3 — РЕЖИМ   Q — STOP",
                H - 16f, 12, new Color(0.75f, 0.72f, 0.9f, al));
        }

        // ---------------------------------------------------------- screen flash / hurt
        if (_flashT > 0f)
            DrawRect(new Rect2(Vector2.Zero, s), _flashColor.Alpha(_flashT * _flashStrength * 0.16f));

        if (_hurtT > 0f && pl.Alive)
        {
            float al = _hurtT * 0.5f * _hurtAmt;
            var c = new Color(0.8f, 0.02f, 0.08f, al);
            DrawRect(new Rect2(Vector2.Zero, new Vector2(W, 8)), c);
            DrawRect(new Rect2(new Vector2(0, H - 8), new Vector2(W, 8)), c);
            DrawRect(new Rect2(Vector2.Zero, new Vector2(8, H)), c);
            DrawRect(new Rect2(new Vector2(W - 8, 0), new Vector2(8, H)), c);
        }

        if (pl.Alive && pl.Health < 28f)
        {
            float k = 0.25f + 0.25f * Mathf.Sin(_t * 6f);
            var c = new Color(0.6f, 0f, 0.05f, k * 0.4f);
            DrawRect(new Rect2(Vector2.Zero, s), c, false, 28f);
        }
    }

    void BeatBars(float W, float H)
    {
        float bp = G.Audio?.BeatPulse ?? 0f;
        int n = 40;
        for (int i = 0; i < n; i++)
        {
            float x = i / (float)n * W;
            float k = 0.5f + 0.5f * Mathf.Sin(_t * 2f + i * 0.4f);
            float h = 2f + k * 4f + bp * 16f * (i % 5 == 0 ? 1f : 0.35f);
            var c = Pal.Cyan.Lerp(Pal.Magenta, (float)i / n).Alpha(0.10f + bp * 0.12f);
            DrawRect(new Rect2(new Vector2(x, H - h - 2), new Vector2(W / n - 3, h)), c);
        }
    }

    // ------------------------------------------------------------------ menu
    void DrawMenu(Vector2 s)
    {
        float W = s.X, H = s.Y;
        DrawRect(new Rect2(Vector2.Zero, s), new Color(0.01f, 0.002f, 0.03f, 0.34f));

        // vignette stripes
        for (int i = 0; i < 24; i++)
        {
            float y = H * 0.5f + Mathf.Sin(_menuT * 0.3f + i) * 10f;
            DrawLine(new Vector2(0, y), new Vector2(W, y), new Color(0.1f, 0.9f, 1f, 0.02f), 1);
        }

        float titleY = H * 0.30f;
        float pop = 1f;
        DrawSetTransform(new Vector2(W * 0.5f, titleY), 0, Vector2.One * pop);
        {
            float w = TextW("KILLBEAT", 150, true);
            var p = new Vector2(-w * 0.5f, 0);
            Tx("KILLBEAT", p + new Vector2(4, 3), 150, new Color(1f, 0.1f, 0.45f, 0.55f), true, HorizontalAlignment.Left, -1, 0);
            Tx("KILLBEAT", p + new Vector2(-4, -2), 150, new Color(0.1f, 0.9f, 1f, 0.5f), true, HorizontalAlignment.Left, -1, 0);
            Tx("KILLBEAT", p, 150, Pal.Bone, true, HorizontalAlignment.Left, -1, 10);
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);

        Center("УБЕЙ ИХ В ТАКТ", titleY + 36, 26, Pal.Cyan, false, 4);
        Center("140 BPM  //  STOP THE TIME  //  KEEP THE COMBO", titleY + 66, 12, new Color(0.75f, 0.72f, 0.9f), false, 3);

        // enter
        float blink = 0.55f + 0.45f * Mathf.Sin(_menuT * 4f);
        var btn = new Rect2(W * 0.5f - 220, H * 0.525f, 440, 64);
        DrawRect(btn, new Color(0.04f, 0.02f, 0.06f, 0.85f));
        DrawRect(btn, Pal.Lime.Alpha(0.5f + blink * 0.5f), false, 3f);
        DrawRect(new Rect2(btn.Position + new Vector2(6, 6), btn.Size - new Vector2(12, 12)), Pal.Lime.Alpha(0.05f + blink * 0.06f));
        Center("ENTER // НАЧАТЬ МЯСО", H * 0.525f + 42, 28, Pal.Lime.Alpha(0.65f + blink * 0.35f), true, 4);
        DrawRect(new Rect2(W * 0.5f - 90, H * 0.525f + 74, 180, 26), new Color(0f, 0f, 0f, 0.6f));
        Center("ИЛИ КЛИК ЛКМ", H * 0.525f + 92, 11, new Color(0.78f, 0.75f, 0.9f));

        if (G.BestScore > 0)
            Center($"РЕКОРД {U.Fmt(G.BestScore)}", H * 0.70f, 18, Pal.Orange, true, 3);

        // controls
        float panelY = H * 0.735f;
        var panel = new Rect2(W * 0.5f - 430, panelY, 860, H - panelY - 34);
        Panel(panel.Position, panel.Size, new Color(0.015f, 0.008f, 0.03f, 0.86f), new Color(0.35f, 0.3f, 0.55f, 0.4f));
        string[,] rows =
        {
            { "WASD", "ДВИЖЕНИЕ" }, { "SPACE", "ПРЫЖОК ×2 / ОТ СТЕНЫ" },
            { "SHIFT", "РЫВОК ×2 (КД 0.6)" }, { "ЛКМ", "ОГОНЬ" },
            { "1 / 2 / 3", "PULSE / RAIL / BREAKER" }, { "Q", "DROP: СТОП ВРЕМЕНИ" },
            { "КОЛЕСО", "СМЕНА РЕЖИМА" }, { "ESC", "ПАУЗА" },
        };
        for (int i = 0; i < rows.GetLength(0); i++)
        {
            int col = i % 2;
            int row = i / 2;
            float x = panel.Position.X + 26 + col * 420;
            float y = panel.Position.Y + 30 + row * 24;
            Tx(rows[i, 0], new Vector2(x, y), 13, Pal.Lime);
            Tx(rows[i, 1], new Vector2(x + 130, y), 12, new Color(0.78f, 0.76f, 0.9f));
        }

        DrawRect(new Rect2(0, H - 34, W, 34), new Color(0f, 0f, 0f, 0.55f));
        Center("ВРЕМЯ — ЭТО ПУЛЯ. НЕ ДАЙ ЕМУ ТЕБЯ ДОГНАТЬ.", H - 13f, 12, new Color(0.7f, 0.67f, 0.85f), false, 2);
    }

    // ------------------------------------------------------------------ death
    void DrawDeath(Vector2 s)
    {
        float W = s.X, H = s.Y;
        float k = Mathf.Clamp(1f - G.Main.DeathAnim, 0f, 1f);
        DrawRect(new Rect2(Vector2.Zero, s), new Color(0.08f, 0f, 0.02f, 0.62f * k));

        float y = H * 0.34f;
        float jitter = Mathf.Sin(_t * 30f) * 3f;
        DrawSetTransform(new Vector2(W * 0.5f + jitter, y), 0, Vector2.One);
        float w = TextW("YOU DIED", 120, true);
        Tx("YOU DIED", new Vector2(-w * 0.5f + 5, 3), 120, new Color(1f, 0.1f, 0.3f, 0.5f), true, HorizontalAlignment.Left, -1, 0);
        Tx("YOU DIED", new Vector2(-w * 0.5f, 0), 120, Pal.Red, true, HorizontalAlignment.Left, -1, 10);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);

        Center($"НА {G.Wave} ВОЛНЕ", y + 34, 18, new Color(0.9f, 0.7f, 0.75f));

        float sy = H * 0.52f;
        Center($"SCORE  {U.Fmt(G.Score)}", sy, 34, Pal.Bone, true, 4);
        Center($"KILLS  {G.Kills}     TIME  {Mathf.FloorToInt(G.RunTime / 60f):00}:{Mathf.FloorToInt(G.RunTime % 60f):00}", sy + 34, 16, new Color(0.8f, 0.76f, 0.9f));
        Center($"BEST  {U.Fmt(G.BestScore)}", sy + 62, 16, Pal.Orange, false, 0);
        if (G.Score >= G.BestScore && G.Score > 0)
        {
            float bl = 0.6f + 0.4f * Mathf.Sin(_t * 6f);
            Center("NEW RECORD", sy + 92, 22, Pal.Lime.Alpha(bl), true, 4);
        }

        float blink = 0.5f + 0.5f * Mathf.Sin(_t * 4f);
        Center("R — ЕЩЁ РАЗ", H * 0.80f, 26, Pal.Lime.Alpha(blink), true, 4);
    }

    void DrawPause(Vector2 s)
    {
        float W = s.X, H = s.Y;
        DrawRect(new Rect2(Vector2.Zero, s), new Color(0f, 0f, 0f, 0.66f));
        Center("PAUSED", H * 0.36f, 96, Pal.Bone, true, 8);
        Center("ESC — ПРОДОЛЖИТЬ", H * 0.44f, 18, Pal.Cyan);
        Center("R — РЕСТАРТ", H * 0.49f, 14, new Color(0.7f, 0.68f, 0.85f));
        Center("ЗВУК: ПРОЦЕДУРНЫЙ СИНТ / 140 BPM", H * 0.54f, 11, new Color(0.5f, 0.48f, 0.65f));
    }
}

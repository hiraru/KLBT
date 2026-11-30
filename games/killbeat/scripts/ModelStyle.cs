using Godot;
using System.Collections.Generic;

namespace Killbeat;

/// <summary>Makes imported enemy GLBs readable in the dark: faint self-glow + neon outline.</summary>
public static class ModelStyle
{
    public static List<StandardMaterial3D> Apply(Node root, Color tint, float glow = 0.16f, float outlineEnergy = 0.0f)
    {
        var result = new List<StandardMaterial3D>();
        var outline = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Front,
            Grow = true,
            GrowAmount = 0.012f,
            AlbedoColor = tint,
            EmissionEnabled = true,
            Emission = tint,
            EmissionEnergyMultiplier = outlineEnergy,
            DisableReceiveShadows = true,
        };
        Recurse(root, tint, glow, outlineEnergy, outline, result);
        return result;
    }

    static void Recurse(Node node, Color tint, float glow, float outlineEnergy, StandardMaterial3D outline, List<StandardMaterial3D> result)
    {
        if (node is MeshInstance3D mi && mi.Mesh != null)
        {
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                if (mi.GetActiveMaterial(i) is not StandardMaterial3D sm) continue;
                var dup = (StandardMaterial3D)sm.Duplicate();
                bool alreadyGlow = dup.EmissionEnabled && dup.EmissionEnergyMultiplier > 1f;
                if (!alreadyGlow)
                {
                    dup.EmissionEnabled = true;
                    dup.Emission = tint;
                    dup.EmissionEnergyMultiplier = glow;
                    var c = dup.AlbedoColor;
                    dup.AlbedoColor = new Color(c.R * 2.0f + 0.03f, c.G * 2.0f + 0.03f, c.B * 2.0f + 0.04f);
                }
                if (outlineEnergy > 0f) dup.NextPass = outline;
                mi.SetSurfaceOverrideMaterial(i, dup);
                result.Add(dup);
            }
        }
        foreach (var c in node.GetChildren()) Recurse(c, tint, glow, outlineEnergy, outline, result);
    }
}

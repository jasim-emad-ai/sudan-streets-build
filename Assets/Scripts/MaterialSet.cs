using UnityEngine;

// Materials are created in the editor build script (so their shaders are always
// included in the WebGL build) and handed to the runtime through this component.
public class MaterialSet : MonoBehaviour
{
    public Material ground, asphalt, concrete, water, white, dark, kerbBlue, kerbYellow;
    public Material metal, rubber, glass, greenery, skybox, paint, tailLight;
    public Material cream, tealGlass, glassBlue, sage;
    public Material[] walls;
    public Material[] signs;
    public Material[] vehicles;
}

public static class MatLib
{
    static MaterialSet s;
    static Material fallback;

    public static void Set(MaterialSet set) { s = set; }

    public static Material Fallback
    {
        get
        {
            if (fallback == null) fallback = new Material(Shader.Find("Standard"));
            return fallback;
        }
    }

    public static Material G(Material m) { return m != null ? m : Fallback; }

    public static Material Pick(Material[] arr, int i)
    {
        if (arr == null || arr.Length == 0) return Fallback;
        return arr[Mathf.Abs(i) % arr.Length];
    }

    public static Material Ground { get { return s != null ? G(s.ground) : Fallback; } }
    public static Material Asphalt { get { return s != null ? G(s.asphalt) : Fallback; } }
    public static Material Concrete { get { return s != null ? G(s.concrete) : Fallback; } }
    public static Material Water { get { return s != null ? G(s.water) : Fallback; } }
    public static Material White { get { return s != null ? G(s.white) : Fallback; } }
    public static Material Dark { get { return s != null ? G(s.dark) : Fallback; } }
    public static Material Metal { get { return s != null ? G(s.metal) : Fallback; } }
    public static Material Rubber { get { return s != null ? G(s.rubber) : Fallback; } }
    public static Material Glass { get { return s != null ? G(s.glass) : Fallback; } }
    public static Material Greenery { get { return s != null ? G(s.greenery) : Fallback; } }
    public static Material KerbA { get { return s != null ? G(s.kerbBlue) : Fallback; } }
    public static Material KerbB { get { return s != null ? G(s.kerbYellow) : Fallback; } }
    public static Material Wall(int i) { return s != null ? Pick(s.walls, i) : Fallback; }
    public static Material Sign(int i) { return s != null ? Pick(s.signs, i) : Fallback; }
    public static Material Vehicle(int i) { return s != null ? Pick(s.vehicles, i) : Fallback; }
    public static Material Cream { get { return s != null ? G(s.cream) : Fallback; } }
    public static Material TealGlass { get { return s != null ? G(s.tealGlass) : Fallback; } }
    public static Material GlassBlue { get { return s != null ? G(s.glassBlue) : Fallback; } }
    public static Material Sage { get { return s != null ? G(s.sage) : Fallback; } }
    public static Material Paint { get { return s != null ? G(s.paint) : Fallback; } }
    public static Material TailLight { get { return s != null ? G(s.tailLight) : Fallback; } }
    public static Material Skybox { get { return s != null ? s.skybox : null; } }
}

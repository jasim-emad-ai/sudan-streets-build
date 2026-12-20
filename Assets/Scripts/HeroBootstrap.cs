using UnityEngine;

// Entry point for the single-street look test.
public class HeroBootstrap : MonoBehaviour
{
    public MaterialSet materials;

    void Awake()
    {
        Application.targetFrameRate = 60;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowDistance = 60f;
        QualitySettings.antiAliasing = 2;
        MatLib.Set(materials);
        HeroScene.Build(transform);
    }
}

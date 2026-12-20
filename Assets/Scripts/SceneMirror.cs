using UnityEngine;
using UnityEngine.UI;

// Keeps the scene image showing the low resolution buffer the main camera renders into.
public class SceneMirror : MonoBehaviour
{
    public RawImage image;

    void Update()
    {
        if (image != null && LowResRenderer.Scene != null && image.texture != LowResRenderer.Scene)
            image.texture = LowResRenderer.Scene;
    }
}

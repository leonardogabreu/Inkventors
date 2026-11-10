using UnityEngine;
using UnityEngine.Rendering;

namespace Inkventors.Gameplay
{
    /// <summary>Flat ambient color without baking lighting (the shared FlatLit shader reads the ambient probe).</summary>
    [ExecuteAlways]
    public class SceneAmbient : MonoBehaviour
    {
        public Color color = new Color(0.62f, 0.66f, 0.72f);

        void OnEnable() => Apply();
        void OnValidate() => Apply();

        public void Apply()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = color;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(color);
            RenderSettings.ambientProbe = sh;
        }
    }
}

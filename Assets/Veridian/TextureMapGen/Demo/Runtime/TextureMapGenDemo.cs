using UnityEngine;

namespace Veridian.TextureMapGen.Demo
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Veridian/Texture Map Gen/Demo Launcher")]
    public class TextureMapGenDemo : MonoBehaviour
    {
        [Header("Demo Texture Generation")]
        [Min(64)]
        public int textureResolution = 1024;

        public int seed = 12345;

        [Header("Demo Output")]
        public string outputPath = "Assets/VeridianData/TextureMapGen/DemoGenerated";

        [Header("Workflow")]
        public bool generateBothDemoTextures = true;
        public bool sendToMainWindowAfterGeneration = true;
        public bool openPreviewAfterSending = true;

        [Header("Generated Metallic Demo Target")]
        public Color metallicTargetColor = new Color(0.95f, 0.62f, 0.16f, 1.0f);
    }
}
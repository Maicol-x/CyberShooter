using UnityEditor;

namespace Veridian.TextureMapGen.Editor
{
    public interface ITextureMapGenPanel
    {
        void OnEnable(EditorWindow hostWindow);
        void OnDisable();
        void OnGUI();
    }
}
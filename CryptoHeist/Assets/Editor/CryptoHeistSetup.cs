using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CryptoHeist.EditorTools
{
    /// <summary>
    /// The game builds itself at runtime, so the only asset it needs is an empty
    /// scene to boot from. This creates one on first open and registers it for builds.
    /// </summary>
    [InitializeOnLoad]
    public static class CryptoHeistSetup
    {
        const string ScenePath = "Assets/Scenes/Game.unity";

        static CryptoHeistSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                FixTextures();
                if (!File.Exists(ScenePath)) CreateScene();
            };
        }

        /// <summary>Normal maps must be imported as normal maps or surfaces shade wrongly.</summary>
        [MenuItem("Crypto Heist/Fix Texture Import Settings")]
        public static void FixTextures()
        {
            if (!Directory.Exists("Assets/Resources/Tex")) return;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Tex" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                bool normal = Path.GetFileNameWithoutExtension(path).EndsWith("_n");
                var want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool cutout = path.EndsWith(".png");
                if (imp.textureType == want && imp.anisoLevel >= 4 && imp.wrapMode == TextureWrapMode.Repeat && imp.alphaIsTransparency == cutout) continue;
                imp.alphaIsTransparency = cutout;        // graffiti is drawn with its alpha
                imp.textureType = want;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.anisoLevel = 8;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
        }

        [MenuItem("Crypto Heist/Create + Open Game Scene")]
        public static void CreateScene()
        {
            // Linear colour space is what physically based lighting expects.
            if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
            Directory.CreateDirectory("Assets/Resources/Custom/Anim");
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.Refresh();
            Debug.Log("Crypto Heist: created " + ScenePath + ". Press Play.");
        }
    }
}

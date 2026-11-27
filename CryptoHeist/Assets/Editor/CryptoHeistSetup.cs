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
                if (!File.Exists(ScenePath)) CreateScene();
            };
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

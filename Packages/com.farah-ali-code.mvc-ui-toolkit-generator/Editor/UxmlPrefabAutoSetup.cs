using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.UIElements;
using UxmlMvcGeneratorNs;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class UxmlPrefabAutoSetup
{
    private const bool debugMode=true;
    private const string UxmlPathKey = "MvcUiToolkit_UxmlPath";
    private const string LauncherNameKey = "MvcUiToolkit_LauncherName";
    private const string OutputDirKey = "MvcUiToolkit_OutputDir";
    private const string PanelSettingPathKey = "MvcPanel_Setting_Path";

    // ÉTAPE 1 : Appelée à la fin de Run() après l'écriture des fichiers .cs.
    public static void QueueSetupAfterCompilation(
        string uxmlPath,
        string launcherFileName,
        string outputDir,
        Dictionary<string, string> fileNameToPath)
    {
        if (uxmlPath == null) return;

        string foundPanelPath = GetPanelSettingPathInRootDir(fileNameToPath) ?? string.Empty;

        EditorPrefs.SetString(PanelSettingPathKey, foundPanelPath);
        EditorPrefs.SetString(UxmlPathKey, uxmlPath);
        EditorPrefs.SetString(LauncherNameKey, launcherFileName);
        EditorPrefs.SetString(OutputDirKey, outputDir);

        AssetDatabase.Refresh();
        EditorUtility.RequestScriptReload(); 
    }

    // ÉTAPE 2 : Exécutée automatiquement par Unity après la compilation.
    [InitializeOnLoadMethod]
    private static void OnEditorLoadedOrCompiled()
    {
        UnityEngine.Debug.Log("OnEditorLoadedOrCompiled called");
        string uxmlPath = EditorPrefs.GetString(UxmlPathKey, string.Empty);
        string launcherName = EditorPrefs.GetString(LauncherNameKey, string.Empty);
        string outputDir = EditorPrefs.GetString(OutputDirKey, "Assets");
        string panelSettingPath = EditorPrefs.GetString(PanelSettingPathKey, string.Empty);

        if (string.IsNullOrEmpty(uxmlPath)){
            UnityEngine.Debug.Log("uxmlPath : IsNullOrEmpty");
             return;
        }
        if (string.IsNullOrEmpty(launcherName))
        {
            UnityEngine.Debug.Log("launcherName : IsNullOrEmpty");
             return;
        }

        EditorPrefs.DeleteKey(UxmlPathKey);
        EditorPrefs.DeleteKey(LauncherNameKey);
        EditorPrefs.DeleteKey(OutputDirKey);
        EditorPrefs.DeleteKey(PanelSettingPathKey);

        var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxmlPath);
        var launcherType = FindType(launcherName);

        if (uxml == null || launcherType == null )
        {
            UnityEngine.Debug.LogWarning($"[MVC UI Toolkit] Impossible de finaliser le setup (UXML ou type '{launcherName}' introuvable).");
            return;
        }

        PanelSettings panelSettings;
        if(debugMode)UnityEngine.Debug.Log("panelSettingPath: "+panelSettingPath);
        string unityPanelAssetPath = PathHelpers.ToUnityAssetPath(panelSettingPath);
        if(debugMode)UnityEngine.Debug.Log("unityPanelAssetPath: "+unityPanelAssetPath);

        if (string.IsNullOrWhiteSpace(unityPanelAssetPath))
        {
            //create pannel setting
            panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            string newPanelPath = Path.Combine(outputDir, "DefaultPanelSettings."+UxmlMvcGeneratorNs.UxmlMvcGenerator.MODIFIABLE_GENERATED+".asset").Replace("\\", "/");
            Directory.CreateDirectory(Path.GetDirectoryName(newPanelPath)!);
            AssetDatabase.CreateAsset(panelSettings, newPanelPath);
            AssetDatabase.SaveAssets();
        }
        else
        {
            //get existing pannel setting 
            panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(unityPanelAssetPath);
            UnityEngine.Debug.Log("gameObject is link with the following pannel setting :"+unityPanelAssetPath);
            if (panelSettings == null)
            {
                UnityEngine.Debug.LogWarning($"[MVC UI Toolkit] PanelSettings introuvable au chemin : {unityPanelAssetPath}");
                return;
            }
        }
        CreatePrefabAndSceneObject(uxml, panelSettings, launcherType, outputDir);
    }

    private static string GetPanelSettingPathInRootDir(Dictionary<string, string> fileNameToPath)
    {
        if (fileNameToPath == null || fileNameToPath.Count == 0)
        {
            UnityEngine.Debug.Log("[MVC UI Toolkit] No path of generated file there is no pannel setting.");
            return null;
        }

        int count = 0;
        string selectedPath = null;

        foreach (var kvp in fileNameToPath)
        {
            string assetPath = PathHelpers.ToUnityAssetPath(kvp.Value);
            if (string.IsNullOrEmpty(assetPath))
                continue;

            if (AssetDatabase.LoadAssetAtPath<PanelSettings>(assetPath) != null)
            {
                selectedPath = assetPath;
                count++;
            }
        }

        if (count > 1)
        {
            UnityEngine.Debug.LogWarning($"[MVC UI Toolkit] More than one PanelSettings found. Selected '{Path.GetFileNameWithoutExtension(selectedPath)}', please verify.");
            return selectedPath;
        }
        if (count == 1)
        {
            return selectedPath;
        }
        UnityEngine.Debug.Log("[MVC UI Toolkit] No PanelSettings detected in the root UXML directory.");
        return null;
    }

    

   private static void CreatePrefabAndSceneObject(
    VisualTreeAsset uxml,
    PanelSettings panel,
    Type launcherType,
    string outputDir)
    {
        string unityOutputDir = PathHelpers.ToUnityAssetPath(outputDir);
        if (string.IsNullOrWhiteSpace(unityOutputDir))
        {
            UnityEngine.Debug.LogWarning($"[MVC UI Toolkit] Chemin invalide : '{outputDir}'");
            return;
        }

        string prefabPath = $"{unityOutputDir.TrimEnd('/')}/{uxml.name}_UI.prefab";
        string folderPath = Path.GetDirectoryName(prefabPath)?.Replace("\\", "/");
        if (!string.IsNullOrEmpty(folderPath) && !AssetDatabase.IsValidFolder(folderPath))
        {
            Directory.CreateDirectory(folderPath);
            AssetDatabase.Refresh();
        }

        // 1. Vérifier si le Prefab existe déjà
        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

        // 2. Sinon le créer
        if (prefabAsset == null)
        {
            var go = new GameObject($"{uxml.name}_UI_GameObject");
            try
            {
                var doc = go.AddComponent<UIDocument>();
                doc.visualTreeAsset = uxml;
                doc.panelSettings = panel;
                go.AddComponent(launcherType);

                prefabAsset = PrefabUtility.SaveAsPrefabAsset(go, prefabPath, out bool success);

                if (!success)
                {
                    UnityEngine.Debug.LogWarning($"[MVC UI Toolkit] Échec écriture Prefab '{prefabPath}'.");
                    return;
                }

                if (prefabAsset == null)
                {
                    // Fichier écrit sur disque mais pas encore importé en mémoire : on force un import
                    AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceSynchronousImport);
                    prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        if (prefabAsset == null)
        {
            UnityEngine.Debug.LogWarning($"[MVC UI Toolkit] Impossible de charger le Prefab '{prefabPath}'.");
            return;
        }

        // 3. Instancier dans la scène uniquement si pas déjà présent
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid() || !activeScene.isLoaded)
            return;

        foreach (var root in activeScene.GetRootGameObjects())
        {
            if (PrefabUtility.GetCorrespondingObjectFromSource(root) == prefabAsset)
            {
                Selection.activeGameObject = root;
                return;
            }
        }

        GameObject sceneInstance = PrefabUtility.InstantiatePrefab(prefabAsset, activeScene) as GameObject;
        if (sceneInstance != null)
        {
            Undo.RegisterCreatedObjectUndo(sceneInstance, "Create UI Prefab Instance");
            EditorSceneManager.MarkSceneDirty(activeScene);
            Selection.activeGameObject = sceneInstance;
        }
    }

    private static Type FindType(string className)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType(className);
            if (t != null) return t;

            foreach (var candidate in asm.GetTypes())
            {
                if (candidate.Name == className)
                    return candidate;
            }
        }
        return null;
    }
}
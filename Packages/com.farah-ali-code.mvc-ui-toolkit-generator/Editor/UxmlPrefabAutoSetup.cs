using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.UIElements;
using UxmlMvcGeneratorNs;

public static class UxmlPrefabAutoSetup
{
    private const bool debugMode=true;
    private const string UxmlPathKey = "MvcUiToolkit_UxmlPath";
    private const string LauncherNameKey = "MvcUiToolkit_LauncherName";
    private const string OutputDirKey = "MvcUiToolkit_OutputDir";
    private const string PanelSettingPathKey = "MvcPanel_Setting_Path";

    // ÉTAPE 1 : Appelée à la fin de Run() après l'écriture des fichiers .cs.
    public static void QueueSetupAfterCompilation(
        VisualTreeAsset uxml,
        string launcherClassName,
        string outputDir,
        Dictionary<string, string> fileNameToPath)
    {
        if (uxml == null) return;

        string foundPanelPath = GetPanelSettingPathInRootDir(fileNameToPath) ?? string.Empty;

        EditorPrefs.SetString(PanelSettingPathKey, foundPanelPath);
        EditorPrefs.SetString(UxmlPathKey, AssetDatabase.GetAssetPath(uxml));
        EditorPrefs.SetString(LauncherNameKey, launcherClassName);
        EditorPrefs.SetString(OutputDirKey, outputDir);

        AssetDatabase.Refresh();
    }

    // ÉTAPE 2 : Exécutée automatiquement par Unity après la compilation.
    [InitializeOnLoadMethod]
    private static void OnEditorLoadedOrCompiled()
    {
        string uxmlPath = EditorPrefs.GetString(UxmlPathKey, string.Empty);
        string launcherName = EditorPrefs.GetString(LauncherNameKey, string.Empty);
        string outputDir = EditorPrefs.GetString(OutputDirKey, "Assets");
        string panelSettingPath = EditorPrefs.GetString(PanelSettingPathKey, string.Empty);

        if (string.IsNullOrEmpty(uxmlPath) || string.IsNullOrEmpty(launcherName))
            return;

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
            UnityEngine.Debug.Log("[MVC UI Toolkit] No PanelSettings detected in the root UXML directory.");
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
        var go = new GameObject($"{uxml.name}_UI_GameObject");
        try
        {
            var doc = go.AddComponent<UIDocument>();
            doc.visualTreeAsset = uxml;
            doc.panelSettings = panel;

            go.AddComponent(launcherType);

            string prefabPath = Path.Combine(outputDir, $"{uxml.name}_UI.prefab").Replace("\\", "/");
            Directory.CreateDirectory(Path.GetDirectoryName(prefabPath)!);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            if (prefab != null)
            {
                PrefabUtility.InstantiatePrefab(prefab);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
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
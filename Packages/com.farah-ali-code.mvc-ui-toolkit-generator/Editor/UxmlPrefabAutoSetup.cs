using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.UIElements;
using UxmlMvcGeneratorNs;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class UxmlPrefabAutoSetup
{
    private const bool debugMode = true;
    private const string AssetsRoot = "Assets";
    private const string PackageStagingRoot = "Assets/_MvcUiToolkitStaging";

    private const string subjectAssetPathKey = "MvcUiToolkit_subjectAssetPath";
    private const string LauncherNameKey = "MvcUiToolkit_LauncherName";
    private const string OutputDirKey = "MvcUiToolkit_OutputDir";
    private const string PanelSettingPathKey = "MvcPanel_Setting_Path";

    // ÉTAPE 1 : Appelée à la fin de Run() après l'écriture des fichiers .cs.
    public static void QueueSetupAfterCompilation(
        string subjectAssetPath,
        // TODO update naming convention or uilauncherClassName or justify its existence
        string uilauncherClassName,
        string outputDir,
        Dictionary<string, string> fileNameToPath)
    {
        if (debugMode) UnityEngine.Debug.Log("subjectAssetPath : " + subjectAssetPath);
        if (string.IsNullOrEmpty(subjectAssetPath)) return;

        string normalizedOutputDir = NormalizeAssetPath(outputDir);
        string foundPanelPath = GetPanelSettingPathInRootDir(fileNameToPath) ?? string.Empty;

        EditorPrefs.SetString(PanelSettingPathKey, foundPanelPath);
        EditorPrefs.SetString(subjectAssetPathKey, subjectAssetPath);
        EditorPrefs.SetString(LauncherNameKey, uilauncherClassName ?? string.Empty);
        EditorPrefs.SetString(OutputDirKey, normalizedOutputDir);

        AssetDatabase.Refresh();
        EditorUtility.RequestScriptReload();
    }

    [InitializeOnLoadMethod]
    private static void OnEditorLoadedOrCompiled()
    {
        if (debugMode) UnityEngine.Debug.Log("[MVC UI Toolkit] OnEditorLoadedOrCompiled called");

        // On attend que l'éditeur soit totalement prêt (import des assets terminé)
        EditorApplication.delayCall += TryFinalizeSetup;
    }

    private static void TryFinalizeSetup()
    {
        string subjectAssetPath = EditorPrefs.GetString(subjectAssetPathKey, string.Empty);
        string uilauncherClassName = EditorPrefs.GetString(LauncherNameKey, string.Empty);
        string outputDir = NormalizeAssetPath(EditorPrefs.GetString(OutputDirKey, AssetsRoot));
        string panelSettingPath = EditorPrefs.GetString(PanelSettingPathKey, string.Empty);

        if (string.IsNullOrEmpty(subjectAssetPath))
        {
            if (debugMode) UnityEngine.Debug.Log("[MVC UI Toolkit] Aucun setup en attente (subjectAssetPath vide).");
            return;
        }
        if (string.IsNullOrEmpty(uilauncherClassName))
        {
            if (debugMode) UnityEngine.Debug.Log("[MVC UI Toolkit] launcherName vide, setup abandonné.");
            return;
        }

        if (debugMode)
        {
            UnityEngine.Debug.Log("[MVC UI Toolkit] subjectAssetPath: " + subjectAssetPath);
            UnityEngine.Debug.Log("[MVC UI Toolkit] uilauncherClassName: " + uilauncherClassName);
            UnityEngine.Debug.Log("[MVC UI Toolkit] outputDir: " + outputDir);
            UnityEngine.Debug.Log("[MVC UI Toolkit] panelSettingPath: " + panelSettingPath);
            UnityEngine.Debug.Log("[MVC UI Toolkit] scriptCompilationFailed: " + EditorUtility.scriptCompilationFailed);
        }

        if (EditorUtility.scriptCompilationFailed)
        {
            UnityEngine.Debug.LogError("[MVC UI Toolkit] La compilation a échoué : corrige les erreurs (types dupliqués ?) puis relance. Setup annulé.");
            ClearPrefs();
            return;
        }

        var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(subjectAssetPath);
        var launcherType = FindType(uilauncherClassName);

        if (uxml == null)
            UnityEngine.Debug.LogWarning($"[MVC UI Toolkit] UXML introuvable : '{subjectAssetPath}'.");
        if (launcherType == null)
            UnityEngine.Debug.LogWarning($"[MVC UI Toolkit] Type '{uilauncherClassName}' introuvable dans les assemblies chargées. " +
                                         "Le .cs généré est-il dans Assets/ (ou sous un .asmdef) ?");
        if (uxml == null || launcherType == null)
            return; // on garde les clés : nouvel essai au prochain reload

        if (debugMode) UnityEngine.Debug.Log($"[MVC UI Toolkit] Type trouvé : {launcherType.FullName} (assembly {launcherType.Assembly.GetName().Name})");

        ClearPrefs();
        EnsureFolderExists(outputDir);

        PanelSettings panelSettings;
        string unityPanelAssetPath = string.IsNullOrWhiteSpace(panelSettingPath) ? string.Empty : NormalizeAssetPath(panelSettingPath);
        if (debugMode) UnityEngine.Debug.Log("[MVC UI Toolkit] unityPanelAssetPath: '" + unityPanelAssetPath + "'");

        string panelFileName = $"DefaultPanelSettings.{UxmlMvcGenerator.MODIFIABLE_GENERATED}.asset";
        string desiredPanelPath = $"{outputDir}/{panelFileName}";

        if (string.IsNullOrEmpty(unityPanelAssetPath) || AssetDatabase.LoadAssetAtPath<PanelSettings>(unityPanelAssetPath) == null)
        {
            panelSettings = CreatePanelSettingsAsset(desiredPanelPath);
            if (panelSettings == null)
            {
                UnityEngine.Debug.LogWarning($"[MVC UI Toolkit] Impossible de créer PanelSettings à '{desiredPanelPath}'.");
                return;
            }
            if (debugMode) UnityEngine.Debug.Log("[MVC UI Toolkit] PanelSettings créé : " + desiredPanelPath);
        }
        else
        {
            panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(unityPanelAssetPath);
            if (debugMode) UnityEngine.Debug.Log("[MVC UI Toolkit] PanelSettings existant réutilisé : " + unityPanelAssetPath);
        }

        CreatePrefabAndSceneObject(uxml, panelSettings, launcherType, outputDir);
        if (debugMode) UnityEngine.Debug.Log("[MVC UI Toolkit] Setup terminé.");
    }

    private static void ClearPrefs()
    {
        EditorPrefs.DeleteKey(subjectAssetPathKey);
        EditorPrefs.DeleteKey(LauncherNameKey);
        EditorPrefs.DeleteKey(OutputDirKey);
        EditorPrefs.DeleteKey(PanelSettingPathKey);
    }



    private static PanelSettings CreatePanelSettingsAsset(string targetAssetPath)
    {
        string normalizedTarget = NormalizeAssetPath(targetAssetPath);
        PanelSettings instance = ScriptableObject.CreateInstance<PanelSettings>();

        // AssetDatabase.CreateAsset fonctionne directement dans Assets/
        // Pour Packages/, on passe par un dossier de staging sous Assets/ puis on copie
        if (normalizedTarget.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
        {
            string relative = normalizedTarget.Substring("Packages/".Length);
            string stagingAssetPath = $"{PackageStagingRoot}/{relative}";
            string stagingFolder = Path.GetDirectoryName(stagingAssetPath)?.Replace("\\", "/");
            EnsureFolderExists(stagingFolder);

            AssetDatabase.CreateAsset(instance, stagingAssetPath);
            AssetDatabase.SaveAssets();

            string sourceDiskPath = ToDiskPath(stagingAssetPath);
            string destDiskPath = ToDiskPath(normalizedTarget);
            string destDiskDir = Path.GetDirectoryName(destDiskPath);
            if (!string.IsNullOrEmpty(destDiskDir))
            {
                Directory.CreateDirectory(destDiskDir);
            }
            File.Copy(sourceDiskPath, destDiskPath, overwrite: true);
            AssetDatabase.ImportAsset(normalizedTarget, ImportAssetOptions.ForceSynchronousImport);

            return AssetDatabase.LoadAssetAtPath<PanelSettings>(normalizedTarget) ?? instance;
        }

        string folder = Path.GetDirectoryName(normalizedTarget)?.Replace("\\", "/");
        EnsureFolderExists(folder);
        AssetDatabase.CreateAsset(instance, normalizedTarget);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(normalizedTarget, ImportAssetOptions.ForceSynchronousImport);

        return AssetDatabase.LoadAssetAtPath<PanelSettings>(normalizedTarget);
    }

    private static string NormalizeAssetPath(string rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
            return AssetsRoot;

        string normalized = rawPath.Replace("\\", "/").Trim().TrimEnd('/');

        string fullDataPath = Application.dataPath.Replace("\\", "/");
        if (normalized.StartsWith(fullDataPath, StringComparison.OrdinalIgnoreCase))
        {
            string relative = normalized.Substring(fullDataPath.Length).Trim('/');
            return string.IsNullOrEmpty(relative) ? AssetsRoot : $"{AssetsRoot}/{relative}";
        }

        string projectRoot = Path.GetDirectoryName(fullDataPath)?.Replace("\\", "/");
        if (!string.IsNullOrEmpty(projectRoot) && normalized.StartsWith(projectRoot + "/", StringComparison.OrdinalIgnoreCase))
        {
            return normalized.Substring(projectRoot.Length + 1);
        }

        return normalized;
    }

    private static string ToDiskPath(string unityAssetPath)
    {
        string normalized = NormalizeAssetPath(unityAssetPath);
        string projectRoot = Directory.GetParent(Application.dataPath)!.FullName.Replace("\\", "/");
        return Path.Combine(projectRoot, normalized).Replace("\\", "/");
    }

    private static void EnsureFolderExists(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
            return;

        string normalized = NormalizeAssetPath(folderPath);

        if (normalized.StartsWith("Assets", StringComparison.OrdinalIgnoreCase))
        {
            if (AssetDatabase.IsValidFolder(normalized))
                return;

            string[] parts = normalized.Split('/');
            string current = parts[0]; // "Assets"
            for (int i = 1; i < parts.Length; i++)
            {
                if (string.IsNullOrEmpty(parts[i])) continue;
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
            return;
        }

        string diskFolder = ToDiskPath(normalized);
        if (!Directory.Exists(diskFolder))
        {
            Directory.CreateDirectory(diskFolder);
            AssetDatabase.Refresh();
        }
    }

    private static string GetPanelSettingPathInRootDir(Dictionary<string, string> fileNameToPath)
    {
        if (fileNameToPath == null || fileNameToPath.Count == 0)
        {
            if (debugMode) UnityEngine.Debug.Log("[MVC UI Toolkit] No path of generated file there is no panel setting.");
            return null;
        }

        int count = 0;
        string selectedPath = null;

        foreach (var kvp in fileNameToPath)
        {
            string assetPath = NormalizeAssetPath(kvp.Value);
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

        return count == 1 ? selectedPath : null;
    }

    private static void CreatePrefabAndSceneObject(
        VisualTreeAsset uxml,
        PanelSettings panel,
        Type launcherType,
        string outputDir)
    {
        string unityOutputDir = NormalizeAssetPath(outputDir);
        EnsureFolderExists(unityOutputDir);

        string prefabPath = $"{unityOutputDir}/{uxml.name}_UI.prefab";
        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

        if (prefabAsset == null)
        {
            var go = new GameObject($"{uxml.name}_UI_GameObject");
            try
            {
                var doc = go.AddComponent<UIDocument>();
                doc.visualTreeAsset = uxml;
                doc.panelSettings = panel;
                go.AddComponent(launcherType);

                if (prefabPath.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
                {
                    string relative = prefabPath.Substring("Packages/".Length);
                    string stagingPrefabPath = $"{PackageStagingRoot}/{relative}";
                    EnsureFolderExists(Path.GetDirectoryName(stagingPrefabPath));

                    GameObject stagedPrefab = PrefabUtility.SaveAsPrefabAsset(go, stagingPrefabPath, out bool stagedSuccess);
                    if (!stagedSuccess || stagedPrefab == null)
                    {
                        UnityEngine.Debug.LogWarning($"[MVC UI Toolkit] Échec écriture Prefab temporaire '{stagingPrefabPath}'.");
                        return;
                    }

                    string destDiskPath = ToDiskPath(prefabPath);
                    Directory.CreateDirectory(Path.GetDirectoryName(destDiskPath)!);
                    File.Copy(ToDiskPath(stagingPrefabPath), destDiskPath, overwrite: true);
                    AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceSynchronousImport);
                    prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                }
                else
                {
                    prefabAsset = PrefabUtility.SaveAsPrefabAsset(go, prefabPath, out bool success);
                    if (!success)
                    {
                        UnityEngine.Debug.LogWarning($"[MVC UI Toolkit] Échec écriture Prefab '{prefabPath}'.");
                        return;
                    }

                    if (prefabAsset == null)
                    {
                        AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceSynchronousImport);
                        prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    }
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
        if (string.IsNullOrWhiteSpace(className))
            return null;

        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (asm.IsDynamic) continue;

            var exact = asm.GetType(className, throwOnError: false);
            if (exact != null)
                return exact;

            Type[] types;
            try { types = asm.GetTypes(); }
            catch (System.Reflection.ReflectionTypeLoadException ex) { types = ex.Types; }
            catch { continue; }

            if (types == null) continue;

            foreach (var candidate in types)
            {
                if (candidate != null && (candidate.Name == className || candidate.FullName == className))
                    return candidate;
            }
        }

        if (debugMode) UnityEngine.Debug.Log($"[MVC UI Toolkit] FindType('{className}') : aucun résultat.");
        return null;
    }
}
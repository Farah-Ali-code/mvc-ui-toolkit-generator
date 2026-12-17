using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UxmlMvcGeneratorNs;

public class SampleSectionSmokeTests
{
    private const string PackageRoot = "Packages/com.farah-ali-code.mvc-ui-toolkit-generator";
    private const string SourceUxmlAssetPath = PackageRoot + "/Editor/Tests/TestResources/SampleSection.uxml";

    private const string TempRunsRoot = "Assets/_MvcUiToolkitTests/_TempRuns";
    private const string SessionRunFolderKey = "SampleSectionSmokeTests.CurrentRunFolder";

    private const int MaxWaitFrames = 600;

    private static void Log(string msg) => UnityEngine.Debug.Log("[SmokeTests] " + msg);

    // ---------- Setup / Teardown ----------

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        // Ne nettoie que si aucun run n'est en cours (sinon on casserait un test après domain reload)
        if (string.IsNullOrEmpty(SessionState.GetString(SessionRunFolderKey, string.Empty))
            && AssetDatabase.IsValidFolder(TempRunsRoot))
        {
            Log("Nettoyage des anciens runs : " + TempRunsRoot);
            AssetDatabase.DeleteAsset(TempRunsRoot);
            AssetDatabase.Refresh();
        }
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        string runFolder = SessionState.GetString(SessionRunFolderKey, string.Empty);
        Log("TearDown, runFolder = '" + runFolder + "'");

        Selection.activeObject = null;

        // Détruit les instances de prefabs issues du dossier de run
        Scene scene = SceneManager.GetActiveScene();
        if (scene.IsValid() && scene.isLoaded && !string.IsNullOrEmpty(runFolder))
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(root);
                if (source == null) continue;
                string p = AssetDatabase.GetAssetPath(source);
                if (p.StartsWith(runFolder, StringComparison.OrdinalIgnoreCase))
                {
                    Log("Destruction de l'instance de scène : " + root.name);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }

        if (!string.IsNullOrEmpty(runFolder) && AssetDatabase.IsValidFolder(runFolder))
        {
            Log("Suppression du dossier : " + runFolder);
            AssetDatabase.DeleteAsset(runFolder);
        }

        SessionState.EraseString(SessionRunFolderKey);
        AssetDatabase.Refresh();
        yield return null;
    }

    // ---------- Helpers ----------

    private static void EnsureAssetsFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private static string CreateRunFolderWithUxml(out VisualTreeAsset uxml, out string targetUxmlPath)
    {
        Assert.IsTrue(File.Exists(SourceUxmlAssetPath), $"Fichier source introuvable : {SourceUxmlAssetPath}");

        EnsureAssetsFolder(TempRunsRoot);
        string runName = $"Run_{Guid.NewGuid():N}";
        string runFolder = $"{TempRunsRoot}/{runName}";
        AssetDatabase.CreateFolder(TempRunsRoot, runName);
        SessionState.SetString(SessionRunFolderKey, runFolder);
        Log("Run folder : " + runFolder);

        targetUxmlPath = $"{runFolder}/SampleSection.uxml";
        Assert.IsTrue(AssetDatabase.CopyAsset(SourceUxmlAssetPath, targetUxmlPath),
            $"CopyAsset a échoué : {SourceUxmlAssetPath} -> {targetUxmlPath}");
        AssetDatabase.ImportAsset(targetUxmlPath, ImportAssetOptions.ForceSynchronousImport);

        uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(targetUxmlPath);
        Assert.IsNotNull(uxml, $"Impossible de charger {targetUxmlPath}.");
        Log("UXML chargé : " + targetUxmlPath);
        return runFolder;
    }

    // ---------- Tests ----------

    [UnityTest]
    public IEnumerator GenerateFromSampleSectionUxml_CompilesCleanly()
    {
        CreateRunFolderWithUxml(out var uxmlAsset, out _);

        Selection.activeObject = uxmlAsset;
        Log("Appel de GenerateFromSelectedUxml()");
        UxmlMvcGenerator.GenerateFromSelectedUxml();

        yield return new RecompileScripts();
        Log("Recompilation terminée. scriptCompilationFailed = " + EditorUtility.scriptCompilationFailed);
        Assert.IsFalse(EditorUtility.scriptCompilationFailed, "La compilation du code généré a échoué.");

        string runFolder = SessionState.GetString(SessionRunFolderKey, string.Empty);
        Log("[1] runFolder = '" + runFolder + "'");
        Assert.IsFalse(string.IsNullOrEmpty(runFolder), "Run folder perdu après recompilation.");
        Assert.IsTrue(AssetDatabase.IsValidFolder(runFolder), $"Le dossier '{runFolder}' n'existe plus.");

        string uxmlPath = $"{runFolder}/SampleSection.uxml";
        string panelPath = $"{runFolder}/DefaultPanelSettings.{UxmlMvcGeneratorNs.UxmlMvcGenerator.MODIFIABLE_GENERATED}.asset";
        string prefabPath = $"{runFolder}/SampleSection_UI.prefab";

        GameObject prefab = null;
        for (int i = 0; i < MaxWaitFrames; i++)
        {
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab != null) break;
            yield return null;
        }
        Log("[2] prefab = " + (prefab != null ? prefab.name : "NULL"));
        Assert.IsNotNull(prefab, $"Prefab non créé : {prefabPath}");

        var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxmlPath);
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
        Log($"[3] uxml = {(uxml != null)}, panel = {(panel != null)}");
        Assert.IsNotNull(uxml, "UXML introuvable après recompilation.");
        Assert.IsNotNull(panel, $"PanelSettings non créé : {panelPath}");

        var doc = prefab.GetComponent<UIDocument>();
        Log("[4] UIDocument = " + (doc != null));
        Assert.IsNotNull(doc, "Le prefab devrait contenir un UIDocument.");
        Assert.AreEqual(uxml, doc.visualTreeAsset, "visualTreeAsset mal assigné.");
        Assert.AreEqual(panel, doc.panelSettings, "panelSettings mal assigné.");

        var components = prefab.GetComponents<Component>();
        Log("[5] Composants : " + string.Join(", ", components.Select(c => c != null ? c.GetType().Name : "MISSING_SCRIPT")));
        Assert.IsTrue(components.Any(c => c != null && c.GetType().Name == "SampleUiLauncher"),
            "SampleUiLauncher absent du prefab.");

        Scene scene = SceneManager.GetActiveScene();
        Log($"[6] Scène : valid={scene.IsValid()}, loaded={scene.isLoaded}, name='{scene.name}'");
        Assert.IsTrue(scene.IsValid() && scene.isLoaded, "Aucune scène active chargée.");

        var roots = scene.GetRootGameObjects();
        Log("[7] Racines de scène : " + roots.Length);
        int count = 0;
        foreach (var go in roots)
        {
            if (go == null) continue;
            var src = PrefabUtility.GetCorrespondingObjectFromSource(go);
            if (src != null && AssetDatabase.GetAssetPath(src) == prefabPath) count++;
        }
        Log("[8] Instances du prefab : " + count);
        Assert.AreEqual(1, count, $"Attendu 1 instance du prefab dans la scène, trouvé : {count}.");
    }

    
}
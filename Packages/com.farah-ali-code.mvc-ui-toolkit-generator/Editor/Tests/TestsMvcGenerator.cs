using System.Collections.Generic;
using NUnit.Framework;
using UxmlMvcGeneratorNs;
using UnityEngine;

public class NonRegressiveTests
{

    private UxmlMvcGenerator _generator;

    private const string PrefsKey = "Test_RootBackground_Prefs";


    [SetUp]
    public void SetUp()
    {
        _generator = new UxmlMvcGenerator();
        PlayerPrefs.DeleteKey(PrefsKey);
    }

    //TODO test that a file is not generated when it already existe
    

   /*
    ============================================================================================================
            save and load test ( TODO for now test are agnostic to the perfs key id which can actually cause issue)
    ============================================================================================================
    */
    //TODO  the recursivity need to be tested 
    [Test]
    public void Load_WhenKeyDoesNotExist_InitializesDefaultData()
    {
        var controller = CreateController("AccessibilityController");
        var dataProp = controller.GetType().GetProperty("_data",
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.NonPublic);
        Assert.IsNotNull(dataProp, "Propriété '_data' introuvable sur 'AccessibilityController'.");

        var loadMethod = controller.GetType().GetMethod("Load", System.Type.EmptyTypes);
        loadMethod.Invoke(controller, null);

        Assert.IsNotNull(dataProp.GetValue(controller));
    }
    
    [Test]
    public void Save_ThenLoad_PersistsSerializableFieldsInPlayerPrefs()
    {
        var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.NonPublic;

        var writer = CreateController("AccessibilityController");
        var dataProp = writer.GetType().GetProperty("_data", flags);
        Assert.IsNotNull(dataProp, "Propriété '_data' introuvable sur 'AccessibilityController'.");

        var saveMethod = writer.GetType().GetMethod("Save", System.Type.EmptyTypes);

        object writerData = dataProp.GetValue(writer);
        Assert.IsNotNull(writerData);

        var field = writerData.GetType().GetField("SubtitlesToggle");
        field.SetValue(writerData, true);

        saveMethod.Invoke(writer, null);

        Assert.IsTrue(UnityEngine.PlayerPrefs.HasKey(PrefsKey));

        var reader = CreateController("AccessibilityController");
        var readerDataProp = reader.GetType().GetProperty("_data", flags);
        var readerLoadMethod = reader.GetType().GetMethod("Load", System.Type.EmptyTypes);

        readerLoadMethod.Invoke(reader, null);

        object readerData = readerDataProp.GetValue(reader);
        bool loadedValue = (bool)readerData.GetType().GetField("SubtitlesToggle").GetValue(readerData);

        Assert.AreEqual(true, loadedValue);
    }


    private System.Reflection.FieldInfo GetMemberField(System.Type type, string fieldName)
    {
        var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.DeclaredOnly;

        System.Type current = type;
        while (current != null)
        {
            var field = current.GetField(fieldName, flags);
            if (field != null)
                return field;

            current = current.BaseType;
        }

        var availableFields = string.Join(", ",
            System.Array.ConvertAll(
                type.GetFields(System.Reflection.BindingFlags.Instance |
                               System.Reflection.BindingFlags.Public |
                               System.Reflection.BindingFlags.NonPublic),
                f => $"{f.Name} ({f.FieldType.Name})"));

        Assert.Fail($"Champ '{fieldName}' introuvable sur '{type.Name}'. Champs disponibles : {availableFields}");
        return null;
    }

    // create the class in memory which does not trigger compilation 
    private object CreateController(string controllerTypeName)
    {
        System.Type controllerType = null;
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            controllerType = asm.GetType(controllerTypeName);
            if (controllerType != null)
                break;
        }

        Assert.IsNotNull(controllerType, $"Type '{controllerTypeName}' introuvable dans les assemblies chargées.");
        var root = new UnityEngine.UIElements.VisualElement();
        return System.Activator.CreateInstance(controllerType, root);
    }

    [TearDown]
    public void TearDown()
    {
        PlayerPrefs.DeleteKey(PrefsKey);
    }
}
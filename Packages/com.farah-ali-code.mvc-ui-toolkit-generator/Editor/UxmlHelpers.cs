using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public static class UxmlHelpers
{


    public static bool IsInputVisualElement(VisualElement element, out string cSharpValueType)
    {
        switch (element)
        {
            case Slider _:
            case SliderInt _:
            case MinMaxSlider _:
            case FloatField _:
            case DoubleField _:
                cSharpValueType = "float";
                return true;

            case IntegerField _:
            case LongField _:
                cSharpValueType = "int";
                return true;

            case Toggle _:
            case RadioButton _:
                cSharpValueType = "bool";
                return true;

            case TextField _:
            case DropdownField _:
                cSharpValueType = "string";
                return true;

            case Button _:
            case RepeatButton _:
                cSharpValueType = "object";
                return true;

            default:
                cSharpValueType = "object";
                return false;
        }
    }

    // Type du contrôle UI Toolkit (pour root.Q<...> et les propriétés de la View)
    public static string GetUnityType(XElement element)
    {
        if (element == null || element.Name == null) return "VisualElement";

        string local = element.Name.LocalName;
        return string.IsNullOrWhiteSpace(local) ? "VisualElement" : local;
    }

    // Type C# de la valeur (pour le Controller et la Data class)
    public static string GetValueCSharpType(XElement element)
    {
        if (element == null || element.Name == null) return "object";

        return element.Name.LocalName switch
        {
            "Slider" or "FloatField" => "float",
            "SliderInt" or "IntegerField" or "RadioButtonGroup" => "int",
            "Toggle" or "RadioButton" => "bool",
            "TextField" or "DropdownField" => "string",
            "LongField" => "long",
            "DoubleField" => "double",
            _ => "object"
        };
    }
    
    // dependant on the currentinstances 
    // public static List<String> ExtractTemplateReferencesPath(XDocument doc)
    
    public static Dictionary<string, string> GetFileNameToPath(string rootDirFullPath, string suffix = "Generated.cs")
    {
        var fileNameToPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(rootDirFullPath) || !Directory.Exists(rootDirFullPath))
            return fileNameToPath;

        foreach (string filePath in Directory.EnumerateFiles(rootDirFullPath, $"*{suffix}", SearchOption.AllDirectories))
        {
            string fileName = Path.GetFileName(filePath);

            // Garde le premier trouvé si deux dossiers ont un fichier au même nom
            if (!fileNameToPath.ContainsKey(fileName))
            {
                fileNameToPath[fileName] = filePath;
            }
        }

        return fileNameToPath;
    }

     public static string GetCodeBetweenTag(string content, string startTag, string endTag)
    {
            if (string.IsNullOrEmpty(content) || string.IsNullOrEmpty(startTag) || string.IsNullOrEmpty(endTag))
                return "";

            int startIndex = content.IndexOf(startTag, StringComparison.Ordinal);
            if (startIndex < 0)
                return "";

            startIndex += startTag.Length;
            int endIndex = content.IndexOf(endTag, startIndex, StringComparison.Ordinal);
            if (endIndex < 0)
                return "";

            return content.Substring(startIndex, endIndex - startIndex);
    }

    //recursivly find and store evry template containers 
    public static void CollectTemplateContainers(VisualElement current, List<TemplateContainer> results)
        {
            if (current == null) return;
            foreach (VisualElement child in current.Children())
            {
                if (child is TemplateContainer templateContainer){
                    results.Add(templateContainer);
                }
                // Descend dans les enfants, même si 'child' est ou n'est pas un TemplateContainer
                CollectTemplateContainers(child, results);
            }
        }


 /*
 ========================================================================================================================
                                    D A T A     C L A S S   H E L P E R S
 ========================================================================================================================
 */   

public static string GetDataBufferFieldName(string csharpValueType) => csharpValueType switch
{
    "float" => "FloatInputs",
    "bool" => "BoolInputs",
    "int" => "IntInputs",
    "string" => "StringInputs",
    "long" => "LongInputs",
    "double" => "DoubleInputs",
    _ => null
};

//TODO should be deprecated plz test

//TODO refactor we are not using primary type anymore because we are serialising all of the data class ( we are using json+ serialisaiton)
public static string BuildPlayerPrefsSaveBlock(string valType, string bufferField) => valType switch
{
    "float" => $@"        foreach (var pair in {bufferField})
        {{
            PlayerPrefs.SetFloat(prefix + pair.Key, pair.Value);
        }}
",
    "int" => $@"        foreach (var pair in {bufferField})
        {{
            PlayerPrefs.SetInt(prefix + pair.Key, pair.Value);
        }}
",
    "bool" => $@"        foreach (var pair in {bufferField})
        {{
            PlayerPrefs.SetInt(prefix + pair.Key, pair.Value ? 1 : 0);
        }}
",
    "string" => $@"        foreach (var pair in {bufferField})
        {{
            PlayerPrefs.SetString(prefix + pair.Key, pair.Value ?? string.Empty);
        }}
",
    "long" => $@"        foreach (var pair in {bufferField})
        {{
            PlayerPrefs.SetString(prefix + pair.Key, pair.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }}
",
    "double" => $@"        foreach (var pair in {bufferField})
        {{
            PlayerPrefs.SetString(prefix + pair.Key, pair.Value.ToString(""R"", System.Globalization.CultureInfo.InvariantCulture));
        }}
         foreach (KeyValuePair<string, IUISectionController> child in _childControllers)
                {{
                    child.Value.SaveToPlayerPrefs();
                }}
        ",
    _ => string.Empty
};

//TODO refactor we are not using primary type anymore because we are serialising all of the data class ( we are using json+ serialisaiton)
public static string BuildPlayerPrefsLoadBlock(string valType, string bufferField) => valType switch
{
    "float" => $@"        foreach (var pair in {bufferField})
        {{
            string k = prefix + pair.Key;
            if (PlayerPrefs.HasKey(k)) {bufferField}[pair.Key] = PlayerPrefs.GetFloat(k);
        }}
",
    "int" => $@"        foreach (var pair in {bufferField})
        {{
            string k = prefix + pair.Key;
            if (PlayerPrefs.HasKey(k)) {bufferField}[pair.Key] = PlayerPrefs.GetInt(k);
        }}
",
    "bool" => $@"        foreach (var pair in {bufferField})
        {{
            string k = prefix + pair.Key;
            if (PlayerPrefs.HasKey(k)) {bufferField}[pair.Key] = PlayerPrefs.GetInt(k) != 0;
        }}
",
    "string" => $@"        foreach (var pair in {bufferField})
        {{
            string k = prefix + pair.Key;
            if (PlayerPrefs.HasKey(k)) {bufferField}[pair.Key] = PlayerPrefs.GetString(k);
        }}
",
    "long" => $@"        foreach (var pair in {bufferField})
        {{
            string k = prefix + pair.Key;
            if (PlayerPrefs.HasKey(k) && long.TryParse(PlayerPrefs.GetString(k), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out long parsed))
                {bufferField}[pair.Key] = parsed;
        }}
",
    "double" => $@"        foreach (var pair in {bufferField})
        {{
            string k = prefix + pair.Key;
            if (PlayerPrefs.HasKey(k) && double.TryParse(PlayerPrefs.GetString(k), System.Globalization.NumberStyles.Float | System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture, out double parsed))
                {bufferField}[pair.Key] = parsed;
        }}
        
        foreach (KeyValuePair<string, IUISectionController> child in _childControllers)
                {{
                    child.Value.LoadFromPlayerPrefs();
                }}
",
    _ => string.Empty
};



  /*
 ========================================================================================================================
                                    C O N TR O L L E R    C L A S S     H E L P E R S
 ========================================================================================================================
 */   

   
 
    // TODO : add comment ( it generate all func regarding uxml file/template visibility by controlling the display prop of the root visual element )  
    public static string BuildVisibilityMethodsBlock()
    {
        return $@"  
        
        public void Show()
    {{
        if (_view.root != null)
            _view.root.style.display = DisplayStyle.Flex;
    }}

    public void Hide()
    {{
        if (_view.root != null)
            _view.root.style.display = DisplayStyle.None;
    }}
    
    // meant to be use is you want only one child active
     public void HideAllChildren()
    {{
        foreach(var child in _childControllers)
        {{
            child.Value.Hide();
        }}
    }}
    
    
    ";
    }

    public static string GetControllerBufferFieldName(string csharpValueType) => csharpValueType switch
    {
        "float" => "FloatInputs",
        "bool" => "BoolInputs",
        "int" => "IntInputs",
        "string" => "StringInputs",
        "long" => "LongInputs",
        "double" => "DoubleInputs",
        _ => null
    };   

  /*
 ========================================================================================================================
                                    V I E W      C L A S S       H E L P E R S
 ========================================================================================================================
 */   

 //none 
}
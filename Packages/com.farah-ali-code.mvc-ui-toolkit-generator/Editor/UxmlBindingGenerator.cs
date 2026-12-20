#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UnityEditor.TestTools;


//TODO dynamicly in a tree search old generated file to not overwrite code 

[assembly: InternalsVisibleTo("farah-ali-code.UxmlBindingGenerator.Editor.Tests")]
namespace UxmlMvcGeneratorNs
{


    enum MvcType
    {
        Controller,
        View,
        Data
    }

    public readonly struct namedElement
        {
            public readonly string ElementName;
            public readonly string unityType;
            public readonly string valueCSharpType;

            public namedElement(string ElementName, string unityType, string valueCSharpType)
            {
                this.ElementName = ElementName;
                this.unityType = unityType;
                this.valueCSharpType = valueCSharpType;
            }
        }

    public class UxmlMvcGenerator
    {
        //yes it is stupid but as a dev just use copy and paste
        public static readonly string  GENERATED= "Generated";
        public static readonly string  MODIFIABLE_GENERATED= "Modifiable.Generated";
        public static readonly string UI_LAUNCHER_NAME_BASE = "UiLauncher";
        //this should always point to the last contract version to generate relevent code
        public static readonly string CONTRACT_VERSION="V0";

        private string subjectAssetPath = "";

        private string subjectFullPath;
        private string subjectDirFullPath;
        private string templateFolderPath;

        private bool isRootUxml=true;

        private bool detailInputInfo = false;

        private VisualElement currentRootVisualElement;

        private VisualElement subjectRootVisualElement;

        private string viewDir;
        
        private string controllerDir ;
        
        private string dataDir ;

        private Dictionary<string, string> fileNameToPath = new Dictionary<string, string>();

        string currentRootUxmlPathFromRootUxml; 

        // Dictionnaire associant le nom UXML de l'input à son Type C# concret (ex: "VoiceVolumeSlider" -> typeof(Slider)).
        // Source doc Unity BaseField<T> : https://docs.unity.com/en-us/engine/6000.5/script-reference/unityengine/uielements/basefield1
        private static Dictionary<string, Type> visualElementTypesByName = new Dictionary<string, Type>(StringComparer.Ordinal);


        // unity require a static methode 
        [MenuItem("Tools/UI Toolkit/Generate Bindings From Selected UXML")]
        public static void GenerateFromSelectedUxml()
        {
            var generator = new UxmlMvcGenerator();
            generator.Run();
        }
        private void Run()
        {
                // (ex. "Assets/MainMenu/ui/MainMenu.uxml")
                //TODO refactor function name
                subjectAssetPath =  AssetDatabase.GetAssetPath(Selection.activeObject);
                subjectFullPath = PathHelpers.GetFullPath(subjectAssetPath);
                subjectDirFullPath = Path.GetDirectoryName(subjectFullPath);

                //retrives all *.generated.cs file 
                fileNameToPath = PathHelpers.GetFileNameToPath(subjectDirFullPath, "Generated.cs");
                foreach (var kv in PathHelpers.GetFileNameToPath(subjectDirFullPath, "Generated.asset"))
                    fileNameToPath[kv.Key] = kv.Value;

                templateFolderPath = Path.Combine(subjectDirFullPath, "pageTemplate");
                if (!Directory.Exists(templateFolderPath))
                {
                    Debug.LogWarning($"no template folder detected at : {templateFolderPath}");
                }

            if (!File.Exists(subjectFullPath))
            {
                Debug.LogWarning("Fichier target introuvable : " + subjectFullPath);
                return;
            }

            // set current rootvisual element of current uxml
            VisualTreeAsset asset = Selection.activeObject as VisualTreeAsset;
            if (asset != null)
            {
                TemplateContainer instanceRoot = asset.Instantiate();
                 currentRootVisualElement = instanceRoot.childCount > 0 ? instanceRoot[0] : instanceRoot;
                 subjectRootVisualElement =currentRootVisualElement ;
            }

            //copy uiLauncher
            string cleanedPageName  = NamingConventionHelpers.ExtractSectionName(currentRootVisualElement.name);
            string uiLauncherClassName = cleanedPageName +UI_LAUNCHER_NAME_BASE;
            string uiLauncherFileName = uiLauncherClassName +"."+MODIFIABLE_GENERATED+".cs";
            
            string uiLauncherCode = BuilduiLauncher(cleanedPageName,uiLauncherClassName );
            string uiLauncherOutputFullPath = Path.Combine(subjectDirFullPath,uiLauncherFileName);
            if(!File.Exists(uiLauncherOutputFullPath))File.WriteAllText(uiLauncherOutputFullPath, uiLauncherCode, Encoding.UTF8);

            //create mvc genretor generated folder structure
            string outputDir = Path.Combine(Path.GetDirectoryName(subjectAssetPath), currentRootVisualElement.name+".generatedFiles");
            Directory.CreateDirectory(outputDir);
             viewDir = Path.Combine(outputDir, MvcType.View.ToString());
             controllerDir = Path.Combine(outputDir, MvcType.Controller.ToString());
             dataDir = Path.Combine(outputDir, MvcType.Data.ToString());
            Directory.CreateDirectory(viewDir);
            Directory.CreateDirectory(controllerDir);
            Directory.CreateDirectory(dataDir);

            ProcessCurrentTarget(currentRootVisualElement);

            // convert absolute path into relative path
            string unityOutputDir = PathHelpers.fullPathToAssetPath(subjectDirFullPath)
                .Replace("\\", "/")
                .TrimEnd('/');

            if (string.IsNullOrWhiteSpace(unityOutputDir))
                unityOutputDir = "Assets";
                
            //it create all necessary component for the ui launcher 
            UxmlPrefabAutoSetup.QueueSetupAfterCompilation(
                subjectAssetPath: subjectAssetPath,
                uilauncherClassName : uiLauncherClassName, 
                outputDir: unityOutputDir,
                fileNameToPath:fileNameToPath
            );
        }

        
        private void ProcessCurrentTarget(VisualElement rootVisualElementOfPage)
        {
            if(isRootUxml){
                currentRootUxmlPathFromRootUxml += rootVisualElementOfPage.name;
            }else{
                currentRootUxmlPathFromRootUxml += "_"+rootVisualElementOfPage.name;
            }

            List<VisualElement> childsUxml = new List<VisualElement>();
            //TODO use extract template insted and delete CollectOwnVisualElements
            //retrives only the visual element of the current uxml file 
            CollectOwnVisualElements(rootVisualElementOfPage, rootVisualElementOfPage, childsUxml);
            
            //named elemets exlude template / child uxml it's currently used only to retrieve input but in later version non input could be used to have "template"
            List<namedElement> namedElements = new List<namedElement>();
            if (detailInputInfo) Debug.Log($"[Debug] Before loop - childsUxml count: {childsUxml.Count}");
            
            foreach (VisualElement child in childsUxml)
            {
                if (child is TemplateContainer)
                    continue;

                if (string.IsNullOrWhiteSpace(child.name))
                    continue;

                if (UxmlHelpers.IsInputVisualElement(child, out string cSharpValueType))
                {
                    if (HasDefaultUnityName(child.name))
                    {
                        if (detailInputInfo) Debug.Log("there is an input with missing name of type" + child.GetType());
                    }
                    else
                    {
                        if (detailInputInfo) Debug.Log($"child.name : {child.name}");
                        string elementName = child.name;
                        string unityType = child.GetType().Name; // ex. "Button", "Slider", "Toggle"
                        namedElements.Add(new namedElement(elementName, unityType, cSharpValueType));
                    }
                }
            }

            // --- Chemins de sortie & génération ---
            string cleanedPageName  = NamingConventionHelpers.ExtractSectionName(rootVisualElementOfPage.name);
            
            string viewOutputPath = Path.Combine(viewDir, $"{cleanedPageName }.{MvcType.View}.{GENERATED}.cs");
            //modifiable tells the dev if they should relaunch the generator or manually add what they want a general rule is if you have to think the generator will probably nnot help u 
            string controllerOutputPath = Path.Combine(controllerDir, $"{cleanedPageName }.{MvcType.Controller}.{MODIFIABLE_GENERATED}.cs");
            string dataOutputPath = Path.Combine(dataDir, $"{cleanedPageName }.{MvcType.Data}.{GENERATED}.cs");

    
            string viewCode = BuildView(subjectAssetPath, cleanedPageName  , namedElements);
            string controllerCode = BuildController(rootVisualElementOfPage, subjectAssetPath, cleanedPageName , namedElements);
            string dataClassCode = BuildDataClass(subjectAssetPath, cleanedPageName , namedElements);

            //TODO i'm pretty sure there is an awfful redondency between controllerOutputPath and WriteGeneratedFile
            // if there is already a file with correct name it fill it instead of creating a new one ,it allows flexibility for ex: the dev don't like how i ordered generated files
            fileNameToPath = PathHelpers.WriteGeneratedFile(fileNameToPath,NamingConventionHelpers.ToPascalCase(cleanedPageName ) + "." +
            MvcType.View + $".{GENERATED}.cs", viewOutputPath, viewCode);

            string controllerKey = $"{NamingConventionHelpers.ToPascalCase(cleanedPageName)}.{MvcType.Controller}.{MODIFIABLE_GENERATED}.cs";
            if (!fileNameToPath.ContainsKey(controllerKey))
            {
                fileNameToPath = PathHelpers.WriteGeneratedFile(fileNameToPath, controllerKey, controllerOutputPath, controllerCode);
            }
            

            fileNameToPath = PathHelpers.WriteGeneratedFile(fileNameToPath,NamingConventionHelpers.ToPascalCase(cleanedPageName ) + "." +
            MvcType.Data + $".{GENERATED}.cs", dataOutputPath, dataClassCode);

            isRootUxml = false;

            // File.WriteAllText(dataOutputPath, dataCode, Encoding.UTF8);
            //pour chaque template a chaque étage de l'arbre appeler process target avec le visual element en question 
            foreach (VisualElement element in rootVisualElementOfPage.Query<TemplateContainer>().ToList())
            {
                if (element == rootVisualElementOfPage) continue;
                ProcessCurrentTarget(element);
            }
            AssetDatabase.Refresh();
            Debug.Log($"[UxmlBindingGenerator] Généré : {viewOutputPath}, {controllerOutputPath} & {dataOutputPath}");
        }

        /*
        unity make some visualement itself on certain input i have to discard them to only keep the important one*/
        public static bool HasDefaultUnityName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return true;

            string trimmed = name.Trim();
            return trimmed.StartsWith("unity_", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("unity-", StringComparison.OrdinalIgnoreCase);
        }
        private static void CollectOwnVisualElements(VisualElement current, VisualElement root, List<VisualElement> results){
            if (current == null) return;

            foreach (VisualElement child in current.Children())
            {
                // Si c'est un sous-template imbriqué, on s'arrête là : on n'entre pas dedans
                if (child is TemplateContainer)
                    continue;

                results.Add(child);
                CollectOwnVisualElements(child, root, results);
            }
        }   
            

       

       
        /*===================================================================================================
                                    build output file function 
        */
        private static string BuildView(
        string originalUxmlPath,
        string cleanedPageName ,
        List<namedElement> elements){
            var inputList = elements.ToList();

            var propertiesSb = new StringBuilder();
            var bindQueriesSb = new StringBuilder();
            var bindInputsSb = new StringBuilder();
            var bindTemplatesSb = new StringBuilder();
            var bindInputEventsSb = new StringBuilder();

            propertiesSb.AppendLine($"    public VisualElement root {{ get; private set; }}");

            foreach (namedElement input in inputList)
            {
                string safeName = NamingConventionHelpers.cleanUpSpecialChar(input.ElementName);
                string propName = NamingConventionHelpers.ToPascalCase(safeName);

                namedElement item = new namedElement(safeName, input.unityType, input.valueCSharpType);

                propertiesSb.AppendLine($"    public {item.unityType} {propName} {{ get; private set; }}");
                bindQueriesSb.AppendLine($"        {propName} = root.Q<{item.unityType}>(\"{input.ElementName}\");");
                bindInputsSb.AppendLine($"        if ({propName} != null) InputFieldsByName[\"{input.ElementName}\"] = {propName};");
                // TODO use verbatime this is shit
                bool isButton = item.unityType == "Button" || item.unityType == "RepeatButton";
                if (isButton)
                {
                    bindInputEventsSb.AppendLine($"        if ({propName} != null)");
                    bindInputEventsSb.AppendLine($"        {{");
                    bindInputEventsSb.AppendLine($"            {propName}.clicked += () =>");
                    bindInputEventsSb.AppendLine($"            {{");
                    bindInputEventsSb.AppendLine($"                _controller.On{propName}Changed(null);");
                    bindInputEventsSb.AppendLine($"            }};");
                    bindInputEventsSb.AppendLine($"        }}");
                }else{
                    bindInputEventsSb.AppendLine($"        {propName}?.RegisterValueChangedCallback(evt =>");
                    bindInputEventsSb.AppendLine($"        {{");
                    bindInputEventsSb.AppendLine($"            _controller.On{propName}Changed(evt.newValue);");
                    bindInputEventsSb.AppendLine($"        }});");
                }
            }
            string controllerTypeName =cleanedPageName +MvcType.Controller;
            string className = cleanedPageName +MvcType.View;

            string template = $@"// <auto-generated>
                // Généré depuis : {originalUxmlPath}
                // </auto-generated>
                using System;
                using System.Collections.Generic;
                using UnityEngine.UIElements;
                

                public class {className}
                {{
                    private {controllerTypeName} _controller;

                __PROPERTIES__
                    public Dictionary<string, VisualElement> InputFieldsByName {{ get; }} = new Dictionary<string, VisualElement>(StringComparer.Ordinal);

                    public void SetController({controllerTypeName} controller)
                    {{
                        _controller = controller;
                    }}

                    public void Bind(VisualElement root)
                    {{
                        if (root == null) return;
                        this.root= root;
                        InputFieldsByName.Clear();

                        __BIND_QUERIES__
                        __BIND_INPUTS__
                        __BIND_TEMPLATES__    

                        BindInputEvents();
                    }}

                    public void BindInputEvents()
                    {{
                        if (_controller == null) return;

                __BIND_INPUT_EVENTS__    }}
                }}
                ";
            return template
                .Replace("__PROPERTIES__", propertiesSb.ToString())
                .Replace("__BIND_QUERIES__", bindQueriesSb.ToString())
                .Replace("__BIND_INPUTS__", bindInputsSb.ToString())
                .Replace("__BIND_TEMPLATES__", bindTemplatesSb.ToString())
                .Replace("__BIND_INPUT_EVENTS__", bindInputEventsSb.ToString());
        }


        private string BuildHandlersCode(List<namedElement> currentInputElements)
{
    if (currentInputElements == null || currentInputElements.Count == 0)
        return string.Empty;

    var sb = new StringBuilder();

    foreach (var item in currentInputElements)
    {
        if (item.Equals(null) || string.IsNullOrWhiteSpace(item.ElementName))
            continue;

        string pascalName = NamingConventionHelpers.ToPascalCase(item.ElementName);
        string methodName = $"On{pascalName}Changed";
        string signature = $"public void {methodName}({item.valueCSharpType} value)";
        bool isButton = item.unityType == "Button";

        if (sb.Length > 0)
            sb.AppendLine().AppendLine();

        sb.AppendLine($"        {signature}");
        sb.AppendLine("        {");

        if (!isButton)
        {
            sb.AppendLine($"            if (_view.{item.ElementName} != null) _view.{item.ElementName}.SetValueWithoutNotify(_data.{item.ElementName});");
        }

        sb.Append("        }");
    }

    return sb.ToString();
}


        //TODO manage section name collilision
        //TODO MAKE id for perf key /name of attribute because currently collision are possible 
        private string BuildController(
        VisualElement rootElementOfCurrentTarget,
        string originalUxmlPath,
        string cleanedPageName,
        List<namedElement> elements)
        {

            var fieldNamesSb = new StringBuilder();
            var distinctValueTypes = new HashSet<string>(StringComparer.Ordinal);
            
            //setValueBranch
            var setInputsValueBranch = new StringBuilder();

            // attribute of the controller class
            foreach (var item in elements)
            {
                string valueType = string.IsNullOrWhiteSpace(item.valueCSharpType) ? "object" : item.valueCSharpType;
                if (valueType != "object")
                {
                    distinctValueTypes.Add(valueType);
                }
                if(item.unityType != "Button") setInputsValueBranch.Append($@"
                            _view.{item.ElementName}?.SetValueWithoutNotify(_data.{item.ElementName});"
                            );
                fieldNamesSb.Append($@"        ""{item.ElementName}"",");
            }
            
           
            string visibilityBlock = UxmlHelpers.BuildVisibilityMethodsBlock();
            Debug.Log("visibilityBlock:"+visibilityBlock );
            
            StringBuilder childDeclaration = new StringBuilder();
            StringBuilder childInstantiation = new StringBuilder();
            StringBuilder childArray = new StringBuilder();
            
            List<TemplateContainer> templateList = new List<TemplateContainer>();
            UxmlHelpers.CollectTemplateContainers(rootElementOfCurrentTarget, templateList);
            foreach (VisualElement element in templateList)
            {
                if (element is TemplateContainer templateContainer)
                {
                    string sectionName = NamingConventionHelpers.ExtractSectionName(templateContainer.name);
                    string controllerName = sectionName + MvcType.Controller.ToString();
                    childDeclaration.AppendLine($"public {controllerName} child{controllerName};");
                    childInstantiation.AppendLine($"child{controllerName}  = {controllerName}.GetOrCreate(nameToRootChildVisualElement[\"{templateContainer.name}\"]);");
                    childArray.AppendLine($"_childControllers.Add(\"{templateContainer.name}\", child{controllerName});");
                }
            }
            string controllerCleanedPageName = cleanedPageName+MvcType.Controller;
            string viewCleanedPageName =cleanedPageName + MvcType.View;
            string dataCleanedPageName =cleanedPageName + MvcType.Data;

            string handlersCode = BuildHandlersCode(elements);
             

            string template = $@"// <auto-generated>
            // Généré depuis : {originalUxmlPath}
            // </auto-generated>
            using System;
            using System.Collections.Generic;
            using UnityEngine.UIElements;
            using UnityEngine;
            using UxmlMvcGeneratorNs.{CONTRACT_VERSION};

            public class {controllerCleanedPageName} :IUISectionController
            {{
                private {viewCleanedPageName} _view;
                /* IsShown doeas not directly means if the element is shown are not because the update of the attribute can be bypasse in certain 
                situation ex: parent hidden the child wil maintain it's internal state but will be hidden regardless*/
                public bool IsShown {{ get; private set; }}

                public {dataCleanedPageName} _data {{ get; private set; }}

                private const string PrefsKey = ""rootUxmlPathFromRootUxml"";
                {childDeclaration}

                public static {controllerCleanedPageName} Instance {{ get; private set; }}

                private {controllerCleanedPageName}() {{}}

                private Dictionary<string, IUISectionController>  _childControllers = new Dictionary<string, IUISectionController>();


                public static {controllerCleanedPageName} GetOrCreate(VisualElement rootVisualElement)
                {{
                    if (Instance != null)
                        return Instance;

                    var controller = new {controllerCleanedPageName}();
                    controller.Initialize(rootVisualElement);
                    Instance = controller;
                    return Instance;
                }}

                private void Initialize(VisualElement rootVisualElement)
                {{
                    _view = new {viewCleanedPageName}();
                    _view.SetController(this);
                    _view.Bind(rootVisualElement);

                    _data = new {dataCleanedPageName}();

                    initAndCreateChildren(rootVisualElement);
                    HideAllChildren();
                    Show();
                    Load(true);
                }}
    

                public void initAndCreateChildren(VisualElement rootElement){{
                Dictionary<string,VisualElement> nameToRootChildVisualElement =new System.Collections.Generic.Dictionary<string, VisualElement>();
                    foreach (VisualElement element in _view.root.Query<TemplateContainer>().ToList())
                    {{ 
                        if (element is TemplateContainer templateContainer)
                        {{
                            if(rootElement != element )nameToRootChildVisualElement[element.name] = element;
                        }}
                    }}
                    {childInstantiation}

                    {childArray}
                }}


                public void Load(bool LoadChildren=true)
                {{
                    if (!PlayerPrefs.HasKey(PrefsKey))
                    {{
                        _data = new {dataCleanedPageName}();
                        return;
                    }}

                    string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
                    _data = string.IsNullOrWhiteSpace(json)
                        ? new {dataCleanedPageName}()
                        : (JsonUtility.FromJson<{dataCleanedPageName}>(json) ?? new {dataCleanedPageName}());
                    UpdateUi(false);
                    foreach(var child in _childControllers)
                    {{
                        if (LoadChildren)
                        {{
                            child.Value.Load();
                            child.Value.UpdateUi();
                        }}
                    }}
                }}

                public void Save(bool SaveChildren=true)
                {{
                    string json = JsonUtility.ToJson(_data);
                    PlayerPrefs.SetString(PrefsKey, json);
                    PlayerPrefs.Save();
                    foreach(var child in _childControllers)
                    {{
                        child.Value.Save(true);
                    }}
                }}

                public void UpdateUi(bool UpdateChildren=true)
                {{
                    if (_data == null || _view == null) return;
                    {setInputsValueBranch}
                }}

            // manage visiblity and instansiation of childs 
            {visibilityBlock}

                // <dev-handlers:start>
            {handlersCode}
                // <dev-handlers:end>
            }}
            ";
            return template;
        }

        private static string BuildDataClass(
        string originalUxmlPath,
        string cleanedPageName,
        List<namedElement> elements)
        {
            var inputElements = elements.ToList();
            var fieldsSb = new StringBuilder();

            foreach (var item in inputElements)
            {
                fieldsSb.Append($@" public {item.valueCSharpType} {item.ElementName};
                ");
            }

            string template = $@"// <auto-generated>
                // Généré depuis : {originalUxmlPath}
                // </auto-generated>
                using System;
                using System.Collections.Generic;
                using UnityEngine;

                //it is a representation of the back end state of the ui actual persisted data are in players pref 
                [Serializable]
                public class {cleanedPageName+MvcType.Data}
                {{
                {fieldsSb}
                }}
                ";
            return template;
        }

        private static string BuilduiLauncher(string cleanedPageName ,string uiLauncherClassName)
        {
            return $@"using UnityEngine;
            using UnityEngine.UIElements;
            using UnityEngine.InputSystem;
            using System.Collections.Generic;
            using System.Collections;
            
            public class {uiLauncherClassName} : MonoBehaviour
            {{
                private {NamingConventionHelpers.GetChildControllerTypeName(cleanedPageName )} rootControllerClass;
                private bool isMenuOpen = false;
            
                private void Awake(){{
                }}

                private void OnEnable()
                {{
                    UIDocument rootUxml = GetComponent<UIDocument>();

                    if (rootUxml == null)
                    {{
                        Debug.Log(""uxml document is null / not selected  mvc generator aborted"");
                            return;
                    }}
                        

                    VisualElement rootVisualElement = rootUxml.rootVisualElement;
                    if (rootVisualElement == null)
                    {{
                        Debug.Log(""rootVisualElement is null  mvc generator aborted"");
                        return;
                    }}

                    // init controller and data and view of root uxml
                    
                    rootControllerClass = {NamingConventionHelpers.GetChildControllerTypeName(cleanedPageName )}.GetOrCreate(rootUxml.rootVisualElement);
                }}

                public void OnToggleMenu(InputAction.CallbackContext context){{
                    // On ne réagit qu'à la phase ""Performed"" pour éviter les doublons (Started/Canceled)
                    if (!context.performed) return;
                    Debug.Log(""toggleMenu called , isMenuOpen :""+isMenuOpen);

                    if(isMenuOpen){{
                        rootControllerClass.Show();
                    }}else{{
                        rootControllerClass.Hide();
                    }}
                    isMenuOpen = !isMenuOpen;
                }}
            }}
            ";
        }
    }
}
#endif
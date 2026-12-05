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

[assembly: InternalsVisibleTo("FarahAliCode.MvcUiToolkit.Editor.Tests")]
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

        private string TargetedUxmlRelativePath = "";

        private string rootUxmlFullPath;
        private string rootDirFullPath;
        private string templateFolderPath;

        private bool isRootUxml=true;

        private bool detailInputInfo = false;

        private VisualElement currentRootVisualElement;

        private VisualElement rootVisualElement;

        private Dictionary<string, string> fileNameToPath = new Dictionary<string, string>();

        string rootUxmlPathFromRootUxml; 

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
            if (string.IsNullOrWhiteSpace(TargetedUxmlRelativePath))
            {
                string selectedFullPath = PathHelpers.GetSelectedUxmlFullPath();
                // Convertit en chemin relatif au projet (ex. "Assets/MainMenu/MainMenu.uxml")
                TargetedUxmlRelativePath = PathHelpers.GetPathFromRootDirProject(selectedFullPath);
                rootUxmlFullPath = PathHelpers.GetFullPath(TargetedUxmlRelativePath);
                rootDirFullPath = Path.GetDirectoryName(rootUxmlFullPath);
                //retrives all *.generated.cs file 
                fileNameToPath = PathHelpers.GetFileNameToPath(rootDirFullPath);

                templateFolderPath = Path.Combine(rootDirFullPath, "pageTemplate");
                if (!Directory.Exists(templateFolderPath))
                {
                    Debug.LogWarning($"no template folder detected at : {templateFolderPath}");
                }
            }
            string targetFullPath = PathHelpers.GetFullPath(TargetedUxmlRelativePath);
            if (!File.Exists(targetFullPath))
            {
                Debug.LogWarning("Fichier target introuvable : " + targetFullPath);
                return;
            }

            // set current rootvisual element of current uxml
            VisualTreeAsset asset = Selection.activeObject as VisualTreeAsset;
            if (asset != null)
            {
                TemplateContainer instanceRoot = asset.Instantiate();
                currentRootVisualElement = instanceRoot.childCount > 0 ? instanceRoot[0] : instanceRoot;
                rootVisualElement = currentRootVisualElement;
            }
            string sectionNameClean = NamingConventionHelpers.ExtractSectionName(currentRootVisualElement.name);
            string uiLauncherCode = BuilduiLauncher(sectionNameClean);
            string uiLauncherOutputPath = Path.Combine(rootDirFullPath, "uiLauncher.cs");

            File.WriteAllText(uiLauncherOutputPath, uiLauncherCode, Encoding.UTF8);
            //copy IUISectionController
            string sourceFilePath = Path.Combine(PathHelpers.GetScriptDirectory(), "src", "IUISectionController.cs");
            string destFilePath = Path.Combine(rootDirFullPath, "IUISectionController.cs");
            if (File.Exists(sourceFilePath) && !File.Exists(destFilePath))
            {
                Directory.CreateDirectory(rootDirFullPath);
                File.Copy(sourceFilePath, destFilePath);
            }
            ProcessCurrentTarget(currentRootVisualElement);

            // convert absolute path into relative path
            string unityOutputDir = PathHelpers.GetPathFromRootDirProject(rootDirFullPath)
                .Replace("\\", "/")
                .TrimEnd('/');

            if (string.IsNullOrWhiteSpace(unityOutputDir))
                unityOutputDir = "Assets";

            //it create all necessary component for the ui launcher 
            UxmlPrefabAutoSetup.QueueSetupAfterCompilation(
                uxml: asset,
                launcherClassName: "uiLauncher", 
                outputDir: unityOutputDir,
                fileNameToPath:fileNameToPath
            );
        }

        

        
        private void ProcessCurrentTarget(VisualElement rootVisualElementOfTarget)
        {
            if(isRootUxml){
                rootUxmlPathFromRootUxml += rootVisualElementOfTarget.name;
            }else{
                rootUxmlPathFromRootUxml += "_"+rootVisualElementOfTarget.name;
            }
            
            // TargetedUxmlRelativePath is constant
            string dirOfCurrentUxml = Path.GetDirectoryName(TargetedUxmlRelativePath);

            List<VisualElement> childsUxml = new List<VisualElement>();
            //retrives only the visual element of the current uxml file 
            CollectOwnVisualElements(rootVisualElementOfTarget, rootVisualElementOfTarget, childsUxml);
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

            string sectionNameClean = NamingConventionHelpers.ExtractSectionName(rootVisualElementOfTarget.name);
            string outputDir;

            outputDir = Path.Combine(Path.GetDirectoryName(TargetedUxmlRelativePath), rootVisualElement.name+".generatedFiles");
            Directory.CreateDirectory(outputDir);
            string viewDir = Path.Combine(outputDir, MvcType.View.ToString());
            string controllerDir = Path.Combine(outputDir, MvcType.Controller.ToString());
            string dataDir = Path.Combine(outputDir, MvcType.Data.ToString());

            //TODO technicly should be in run
            Directory.CreateDirectory(viewDir);
            Directory.CreateDirectory(controllerDir);
            Directory.CreateDirectory(dataDir);

            string viewOutputPath = Path.Combine(viewDir, $"{sectionNameClean}.{MvcType.View}.{GENERATED}.cs");
            //modifiable tells the dev if they should relaunch the generator or manually add what they want a general rule is if you have to think the generator will probably nnot help u 
            string controllerOutputPath = Path.Combine(controllerDir, $"{sectionNameClean}.{MvcType.Controller}.{MODIFIABLE_GENERATED}.cs");
            string dataOutputPath = Path.Combine(dataDir, $"{sectionNameClean}.{MvcType.Data}.{GENERATED}.cs");

            string controllerTypeName = $"{sectionNameClean + MvcType.Controller}";

            string viewCode = BuildView(dirOfCurrentUxml, sectionNameClean + MvcType.View, controllerTypeName, namedElements);
            string controllerCode = BuildController(rootVisualElementOfTarget, dirOfCurrentUxml, sectionNameClean, sectionNameClean + MvcType.View, namedElements);
            string dataClassCode = BuildDataClass(dirOfCurrentUxml, sectionNameClean + MvcType.Data, namedElements);

            //TODO i'm pretty sure there is an awfful redondency between controllerOutputPath and WriteGeneratedFile
            // if there is already a file with correct name it fill it instead of creating a new one ,it allows flexibility for ex: the dev don't like how i ordered generated files
            fileNameToPath = PathHelpers.WriteGeneratedFile(fileNameToPath,NamingConventionHelpers.ToPascalCase(sectionNameClean) + "." +
            MvcType.View + ".{GENERATED}.cs", viewOutputPath, viewCode);

            fileNameToPath = PathHelpers.WriteGeneratedFile(fileNameToPath,NamingConventionHelpers.ToPascalCase(sectionNameClean) + "." +
            MvcType.Controller + ".{MODIFIABLE_GENERATED}.cs", controllerOutputPath, controllerCode);

            fileNameToPath = PathHelpers.WriteGeneratedFile(fileNameToPath,NamingConventionHelpers.ToPascalCase(sectionNameClean) + "." +
            MvcType.Data + ".{GENERATED}.cs", dataOutputPath, dataClassCode);

            isRootUxml = false;

            // File.WriteAllText(dataOutputPath, dataCode, Encoding.UTF8);
            //pour chaque template a chaque étage de l'arbre appeler process target avec le visual element en question 
            foreach (VisualElement element in rootVisualElementOfTarget.Query<TemplateContainer>().ToList())
            {
                if (element == rootVisualElementOfTarget) continue;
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
        private static void CollectOwnVisualElements(VisualElement current, VisualElement root, List<VisualElement> results)
        {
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

        private static readonly Regex MethodBlockRegex = new Regex(
    @"^[ \t]*// <methode:start:(?<name>[A-Za-z0-9_]+)>\r?\n(?<content>.*?^[ \t]*// <methode:end:\k<name>>[^\r\n]*)",
    RegexOptions.Multiline | RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex DevPartRegex = new Regex(
            @"// <dev-part:start>\r?\n(?<dev>.*?)[ \t]*// <dev-part:end>",
            RegexOptions.Singleline | RegexOptions.Compiled);
            
            
        public string MergeDevHandlersAndGeneratedCode(
            string existingDevBlock,
            List<namedElement> currentInputElements)
        {
            // build list of methodes that should be there -------------------------------------------------------------- 
            var expectedByMethod = new Dictionary<string, (string Signature, string ElementName,bool isButton)>(StringComparer.Ordinal);
            if (currentInputElements != null)
            {
                foreach (var item in currentInputElements)
                {
                    if (item.Equals(null) || string.IsNullOrWhiteSpace(item.ElementName))
                        continue;

                    string pascalName = NamingConventionHelpers.ToPascalCase(item.ElementName);
                    string methodName = $"On{pascalName}Changed";
                    string signature = $"public void {methodName}({item.valueCSharpType} value)";

                    expectedByMethod[methodName] = (signature, item.ElementName,item.unityType == "Button");
                }
            }
            //--------------------------------------------------------------

            var existingBlocksByName = new Dictionary<string, string>(StringComparer.Ordinal);
            var leftoverParts = new List<string>();

            if (!string.IsNullOrWhiteSpace(existingDevBlock))
            {
                string normalized = existingDevBlock.Replace("\r\n", "\n");
                int lastIndex = 0;
                //regex for ex: <methode:start:OnDropDownMenuChanged>
                foreach (Match match in MethodBlockRegex.Matches(normalized))
                {
                    // match.Index = pos de // <methode:methode:start:...> en nb de char
                    //   lastIndex= // <methode:methode:end:...> de la méthode précédente
                    if (match.Index > lastIndex)
                    {
                        string gap = normalized.Substring(lastIndex, match.Index - lastIndex).Trim();
                        if (!string.IsNullOrWhiteSpace(gap))
                            // garde tout le code entre les fonctions balisé
                            leftoverParts.Add(gap);
                    }
                    // Groups["name"] is declared in the regex with <name>
                    string methodName = match.Groups["name"].Value;
                    if (!existingBlocksByName.ContainsKey(methodName))
                        existingBlocksByName[methodName] = match.Value;

                    lastIndex = match.Index + match.Length;
                }
                //save the function after the last // <methode:end:...>
                if (lastIndex < normalized.Length)
                {
                    string tail = normalized.Substring(lastIndex).Trim();
                    if (!string.IsNullOrWhiteSpace(tail))
                        leftoverParts.Add(tail);
                }
            }
            var sb = new StringBuilder();

            //  Méthodes actives : crée si absente, ou reconstruit avec bloc auto + dev-part conservé
            foreach (var (methodName, expected) in expectedByMethod)
            {
                string existingDevCode = string.Empty;
                // check if the methode is already there
                if (existingBlocksByName.TryGetValue(methodName, out string existingBlock))
                {
                    existingDevCode = ExtractDevPart(existingBlock);
                }
                //recreate regardless of the if but add the dev code if it existed 
                AppendSection(sb, BuildMethodBlock(methodName, expected.Signature, expected.ElementName,expected.isButton, existingDevCode));
            }

            // Méthodes présentes dans l'existant mais absentes des inputs attendus
            var deprecatedMethodNames = existingBlocksByName.Keys
                .Except(expectedByMethod.Keys, StringComparer.Ordinal);

            foreach (string methodName in deprecatedMethodNames)
            {
                string existingBlock = existingBlocksByName[methodName];
                string cleanedBlock = StripLeadingDeprecatedTag(existingBlock);
                AppendSection(sb, $"    // [DEPRECATED] Input absent du UXML\n{cleanedBlock}");
            }

            // Reste du contenu non géré (autres fonctions, commentaires, etc.)
            foreach (var part in leftoverParts)
            {
                string cleanedPart = StripLeadingDeprecatedTag(part);
                if (string.IsNullOrWhiteSpace(cleanedPart))
                    continue;

                bool wasDeprecated = part.Contains("// [DEPRECATED]");
                AppendSection(sb, wasDeprecated ? $"    // [DEPRECATED] Input absent du UXML\n{cleanedPart}" : cleanedPart);
            }
            return sb.ToString().TrimEnd('\r', '\n');
        }

        private string ExtractDevPart(string methodBlock)
        {
            if (string.IsNullOrWhiteSpace(methodBlock))
                return string.Empty;

            Match devMatch = DevPartRegex.Match(methodBlock);
            if (!devMatch.Success)
            {
                Debug.LogWarning("ExtractDevPart called on :" + methodBlock + "no <dev-part:start> founded");
                return string.Empty;
            }
            return devMatch.Groups["dev"].Value.Trim('\r', '\n');
        }

        private string BuildMethodBlock(string methodName, string signature, string elementName,bool isButton, string existingDevCode)
        {
            string trimmedDev = string.IsNullOrWhiteSpace(existingDevCode)
                ? string.Empty
                : existingDevCode.TrimEnd('\r', '\n');

            var sb = new StringBuilder();
            sb.AppendLine($"    // <methode:start:{methodName}>");
            sb.AppendLine($"    {signature}");
            sb.AppendLine("    {");
            if(!isButton){ //(button don't need to update the ui or the back-end evrything is done by the dev)
                sb.AppendLine("        // <automatique-value-uptade:start>");
                sb.AppendLine($"        if (_view.{elementName} != null) _view.{elementName}.SetValueWithoutNotify(_data.{elementName});");
                sb.AppendLine("        // <automatique-value-uptade:end>");
            }
            sb.AppendLine("        // <dev-part:start>");
            if (!string.IsNullOrEmpty(trimmedDev))
                sb.AppendLine(trimmedDev);
            sb.AppendLine("        // <dev-part:end>");
            sb.AppendLine("    }");
            sb.Append($"    // <methode:end:{methodName}>");

            return sb.ToString();
        }

        private string StripLeadingDeprecatedTag(string block)
        {
            if (string.IsNullOrWhiteSpace(block))
                return string.Empty;

            return Regex.Replace(block.Trim(), @"^[ \t]*// \[DEPRECATED\][^\r\n]*\r?\n?", string.Empty);
        }

        private void AppendSection(StringBuilder sb, string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return;

            if (sb.Length > 0)
                sb.AppendLine().AppendLine();

            sb.Append(content.TrimEnd('\r', '\n'));
        }
        /*===================================================================================================
                                    build output file function 
        */
        private static string BuildView(
        string originalUxmlPath,
        string className,
        string controllerTypeName,
        List<namedElement> elements)
        {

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
                }else
                {
                    bindInputEventsSb.AppendLine($"        {propName}?.RegisterValueChangedCallback(evt =>");
                    bindInputEventsSb.AppendLine($"        {{");
                    bindInputEventsSb.AppendLine($"            _controller.On{propName}Changed(evt.newValue);");
                    bindInputEventsSb.AppendLine($"        }});");
                }
            }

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


        private static string GetCodeBetweenTag(string content, string startTag, string endTag)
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

        //TODO this should not have to remake the fileName plz fix this 
        private string GetExistingDevBlock(string className, MvcType mvcType)
        {
            if (string.IsNullOrWhiteSpace(className) || string.IsNullOrWhiteSpace(rootDirFullPath))
                return "";

            string fileName = className + "." + mvcType.ToString() + ".{MODIFIABLE_GENERATED}.cs";
            if (fileNameToPath == null || !fileNameToPath.TryGetValue(fileName, out string filePath) || string.IsNullOrWhiteSpace(filePath))
            {
                return string.Empty;
            }
            if (!File.Exists(filePath))
            {
                return string.Empty;
            }
            string content = File.ReadAllText(filePath, Encoding.UTF8);
            return GetCodeBetweenTag(content, "// --- DEV START ---", "// --- DEV END ---");
        }

        //TODO manage section name collilision
        //TODO MAKE id for perf key /name of attribute because currently collision are possible 
        private string BuildController(
        VisualElement rootElementOfCurrentTarget,
        string originalUxmlPath,
        string className,
        string viewTypeName,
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
            CollectTemplateContainers(rootElementOfCurrentTarget, templateList);
            foreach (VisualElement element in templateList)
            {
                if (element is TemplateContainer templateContainer)
                {
                    string sectionName = NamingConventionHelpers.ExtractSectionName(templateContainer.name);
                    string controllerName = sectionName + MvcType.Controller.ToString();
                    childDeclaration.AppendLine($"public {controllerName} child{controllerName};");
                    childInstantiation.AppendLine($"child{controllerName}  = new {controllerName}(nameToRootChildVisualElement[\"{templateContainer.name}\"]);");
                    childArray.AppendLine($"_childControllers.Add(\"{templateContainer.name}\", child{controllerName});");
                }
            }

            // if it doesn't exist existingDevBlock will == "" ou null
            string existingDevBlock = GetExistingDevBlock(className, MvcType.Controller);
            // MergeDevHandlersAndGeneratedCode 
            string mergedHandlers = MergeDevHandlersAndGeneratedCode(existingDevBlock, elements);

            string template = $@"// <auto-generated>
    // Généré depuis : {originalUxmlPath}
    // </auto-generated>
    using System;
    using System.Collections.Generic;
    using UnityEngine.UIElements;
    using UnityEngine;

    public class {className + MvcType.Controller} :IUISectionController
    {{
        private {className + MvcType.View} _view;
        /* IsShown doeas not directly means if the element is shown are not because the update of the attribute can be bypasse in certain 
         situation ex: parent hidden the child wil maintain it's internal state but will be hidden regardless*/
        public bool IsShown {{ get; private set; }}

        public {className + MvcType.Data} _data {{ get; private set; }}

        private const string PrefsKey = ""rootUxmlPathFromRootUxml"";
        {childDeclaration}

        private Dictionary<string, IUISectionController>  _childControllers = new Dictionary<string, IUISectionController>();


        public {NamingConventionHelpers.GetChildControllerTypeName(className)}(VisualElement rootVisualElement)
        {{
            _view = new {NamingConventionHelpers.GetChildViewTypeName(className)}();
            _view.SetController(this);
            _view.Bind(rootVisualElement);
            initAndCreateChildren(rootVisualElement);
            _data = new {NamingConventionHelpers.GetChildDataTypeName(className)}();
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
                _data = new {className+MvcType.Data}();
                return;
            }}

            string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
            _data = string.IsNullOrWhiteSpace(json)
                ? new {className + MvcType.Data}()
                : (JsonUtility.FromJson<{className + MvcType.Data}>(json) ?? new {className + MvcType.Data}());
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
    {mergedHandlers}
        // <dev-handlers:end>
    }}
    ";
            return template;
        }


        private static void CollectTemplateContainers(VisualElement current, List<TemplateContainer> results)
        {
            if (current == null) return;

            foreach (VisualElement child in current.Children())
            {
                if (child is TemplateContainer templateContainer)
                {
                    results.Add(templateContainer);
                }

                // Descend dans les enfants, même si 'child' est ou n'est pas un TemplateContainer
                CollectTemplateContainers(child, results);
            }
        }

        private static string BuildDataClass(
        string originalUxmlPath,
        string className,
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
        public class {className}
        {{
        {fieldsSb}
        }}
        ";
            return template;
        }

        private static string BuilduiLauncher(string sectionName)
        {
            return $@"using UnityEngine;
            using UnityEngine.UIElements;
            using UnityEngine.InputSystem;
            using System.Collections.Generic;
            using System.Collections;
            
            public class uiLauncher : MonoBehaviour
            {{
                private {NamingConventionHelpers.GetChildControllerTypeName(sectionName)} rootControllerClass;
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
                    rootControllerClass = new {NamingConventionHelpers.GetChildControllerTypeName(sectionName)}(rootUxml.rootVisualElement);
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
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.Text;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;


static class PathHelpers
{

        public static readonly Regex MethodBlockRegex = new Regex(
    @"^[ \t]*// <methode:start:(?<name>[A-Za-z0-9_]+)>\r?\n(?<content>.*?^[ \t]*// <methode:end:\k<name>>[^\r\n]*)",
    RegexOptions.Multiline | RegexOptions.Singleline | RegexOptions.Compiled);

        public static readonly Regex DevPartRegex = new Regex(
            @"// <dev-part:start>\r?\n(?<dev>.*?)[ \t]*// <dev-part:end>",
            RegexOptions.Singleline | RegexOptions.Compiled);
            
    public static Dictionary<string, string>  WriteGeneratedFile(Dictionary<string, string> fileNameToPath,string fileName, string defaultTargetPath, string newContent)
        {
            string outputPath = defaultTargetPath;

            if (fileNameToPath != null && fileNameToPath.TryGetValue(fileName, out string existingPath) && !string.IsNullOrWhiteSpace(existingPath))
            {
                outputPath = existingPath;
            }

            string directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(outputPath, newContent, Encoding.UTF8);

            if (fileNameToPath != null)
            {
                fileNameToPath[fileName] = outputPath;
            }
            return fileNameToPath;
        }

    public static string ToUnityAssetPath(string fullOrRelativePath)
    {
        if (string.IsNullOrWhiteSpace(fullOrRelativePath))
            return null;

        string normalized = fullOrRelativePath.Replace("\\", "/");
        if (normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
        {
            return normalized;
        }

        string dataPath = Application.dataPath.Replace("\\", "/");
        if (normalized.StartsWith(dataPath, StringComparison.OrdinalIgnoreCase))
        {
            return "Assets" + normalized.Substring(dataPath.Length);
        }

        return null;
    }

    public static string GetFullPath(string pathFromRootProjectDir)
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, pathFromRootProjectDir.TrimStart('/', '\\'));
    }
    
    public static string fullPathToAssetPath(string fullPath)
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.GetRelativePath(projectRoot, fullPath!=null?fullPath:"");
    }

    public static string GetSelectedUxmlFullPath()
    {
        if (Selection.activeObject == null){
            return null;
        }

        string subjectAssetPath = AssetDatabase.GetAssetPath(Selection.activeObject);
        if (string.IsNullOrWhiteSpace(subjectAssetPath) ||
            !subjectAssetPath.EndsWith(".uxml", StringComparison.OrdinalIgnoreCase)){
            return null;
        }
        return GetFullPath(subjectAssetPath);
    }

    public static string GetScriptDirectory([CallerFilePath] string filePath = "")
    {
        return string.IsNullOrEmpty(filePath)
            ? string.Empty
            : Path.GetDirectoryName(filePath);
    }

    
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
}
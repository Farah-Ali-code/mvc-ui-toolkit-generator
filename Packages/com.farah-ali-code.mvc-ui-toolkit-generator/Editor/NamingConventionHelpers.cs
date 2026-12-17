using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Runtime.CompilerServices;
using UxmlMvcGeneratorNs;

public static class NamingConventionHelpers{
    
    // UpperCamelCase
    public static string ToPascalCase(string raw){
        string[] parts = raw.Split(new[] { '-', '_', ' ', '.', '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "Element";

        var sb = new StringBuilder();
        foreach (string part in parts){
            string clean = new string(part.Where(char.IsLetterOrDigit).ToArray());
            if (clean.Length == 0) continue;

            if (char.IsDigit(clean[0])) sb.Append('_');

            sb.Append(char.ToUpperInvariant(clean[0]));
            if (clean.Length > 1) sb.Append(clean.Substring(1));
        }
        return sb.Length > 0 ? sb.ToString() : "Element";
    }

    public static string GetChildBaseName(string childTemplatePath)
    {
        string childFileName = Path.GetFileNameWithoutExtension(childTemplatePath ?? string.Empty);
        return ToPascalCase(childFileName);
    }

    /*
    it clean up attribute name in uxml so c# doesn't generate error 
    */
    public static string cleanUpSpecialChar(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "_";

        var sb = new System.Text.StringBuilder(input.Length);
        foreach (char c in input)
        {
            sb.Append(char.IsLetterOrDigit(c) ? c : '_');
        }

        string result = sb.ToString();
        return char.IsDigit(result[0]) ? "_" + result : result;
    }

    public static string ExtractSectionName(string rawName)
    {
        const string prefix = "Section";
        return rawName.StartsWith(prefix, StringComparison.Ordinal) && rawName.Length > prefix.Length
            ? rawName.Substring(prefix.Length)
            : rawName;
    }

    
    public static string GetChildViewTypeName(string childTemplatePath) => $"{GetChildBaseName(childTemplatePath)}View";
    public static string GetChildDataTypeName(string childTemplatePath) => $"{GetChildBaseName(childTemplatePath)}Data";
    public static string GetChildControllerTypeName(string childTemplatePath) => $"{GetChildBaseName(childTemplatePath)}Controller";


}



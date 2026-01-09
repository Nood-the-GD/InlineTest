using UnityEditor;
using System.IO;
using UnityEngine;

public class CreateTestAssembly
{
    [MenuItem("Assets/Create Test Assembly Folder (Code)", false, 10)]
    public static void CreateAssemblyDefinitionForTests()
    {
        // Define the folder path for the new test assembly

        string folderPath = AssetDatabase.GetAssetPath(Selection.activeObject);
        string asmdefFileName = "Tests_Generated.asmdef";
        string fullPath = Path.Combine(Application.dataPath, folderPath.Substring("Assets/".Length), asmdefFileName);

        // Check if the folder already exists
        if (!Directory.Exists(folderPath))
        {
            Directory.CreateDirectory(folderPath);
            AssetDatabase.Refresh(); // Refresh asset database to recognize the new folder
        }

        // Define the content of the .asmdef file as a JSON string
        // This configures the assembly to reference the necessary test frameworks (NUnit, UnityEngine.TestRunner, UnityEditor.TestRunner)
        // and sets it up for Editor-only testing by default.
        string jsonContent = @"{
    ""name"": ""Tests_Generated"",
    ""references"": [
        ""UnityEngine.TestRunner"",
        ""UnityEditor.TestRunner"",
        ""TNRD.NSubstitute""
    ],
    ""includePlatforms"": [
        ""Editor""
    ],
    ""excludePlatforms"": [],
    ""allowUnsafeCode"": false,
    ""overrideReferences"": false,
    ""precompiledReferences"": [],
    ""autoReferenced"": true,
    ""defineConstraints"": [
        ""UNITY_INCLUDE_TESTS""
    ],
    ""versionDefines"": [],
    ""noEngineReferences"": false
}";

        // Write the JSON content to the .asmdef file
        File.WriteAllText(fullPath, jsonContent);

        // Refresh the Asset Database to import the new .asmdef file
        AssetDatabase.Refresh();

        Debug.Log("Test Assembly Definition file created at: " + fullPath);
    }
}
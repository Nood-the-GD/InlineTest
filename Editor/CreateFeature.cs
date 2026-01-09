using System.IO;
using UnityEditor;
using UnityEngine;

public class CreateFeature
{
    [MenuItem("Assets/Create Feature Structure", false, 11)]
    public static void CreateFeatureMenu()
    {
        CreateFeatureWindow.ShowWindow(false);
    }

    [MenuItem("Assets/Create Feature Structure with Test Demo", false, 11)]
    public static void CreateFeatureMenuWithDemo()
    {
        CreateFeatureWindow.ShowWindow(true);
    }
}

public class CreateFeatureWindow : EditorWindow
{
    private string featureName = "";
    private bool isCreateDemo = false;

    public static void ShowWindow(bool isCreateDemo = false)
    {
        CreateFeatureWindow window = GetWindow<CreateFeatureWindow>("Create Feature");
        window.minSize = new Vector2(350, 120);
        window.maxSize = new Vector2(350, 120);
        window.isCreateDemo = isCreateDemo;
    }

    void OnGUI()
    {
        GUILayout.Space(10);
        GUILayout.Label("Enter Feature Name:", EditorStyles.boldLabel);
        featureName = EditorGUILayout.TextField(featureName);

        GUILayout.Space(15);

        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();

        if (GUILayout.Button("Create", GUILayout.Width(100)))
        {
            if (!string.IsNullOrEmpty(featureName))
            {
                CreateFeatureStructure(featureName);
                Close();
            }
            else
            {
                EditorUtility.DisplayDialog("Error", "Please enter a feature name", "OK");
            }
        }

        if (GUILayout.Button("Cancel", GUILayout.Width(100)))
        {
            Close();
        }

        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
    }

    private void CreateFeatureStructure(string name)
    {
        // Get the selected folder path or use Assets as default
        string basePath = "Assets";
        if (Selection.activeObject != null)
        {
            string selectedPath = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (Directory.Exists(selectedPath))
            {
                basePath = selectedPath;
            }
            else if (File.Exists(selectedPath))
            {
                basePath = Path.GetDirectoryName(selectedPath);
            }
        }

        // Create folder structure
        string featureFolderPath = Path.Combine(basePath, name);
        string scriptsFolderPath = Path.Combine(featureFolderPath, "Scripts");
        string testsFolderPath = Path.Combine(featureFolderPath, "Tests");
        string editorTestFolderPath = Path.Combine(testsFolderPath, "EditorTest");
        string runtimeTestFolderPath = Path.Combine(testsFolderPath, "RuntimeTest");

        // Create directories
        Directory.CreateDirectory(Path.Combine(Application.dataPath, scriptsFolderPath.Substring("Assets/".Length)));
        Directory.CreateDirectory(Path.Combine(Application.dataPath, editorTestFolderPath.Substring("Assets/".Length)));
        Directory.CreateDirectory(Path.Combine(Application.dataPath, runtimeTestFolderPath.Substring("Assets/".Length)));

        // Create Runtime asmdef
        string runtimeAsmdefPath = Path.Combine(scriptsFolderPath, $"{name}.Runtime.asmdef");
        string runtimeAsmdefContent = $@"{{
    ""name"": ""{name}.Runtime"",
    ""rootNamespace"": ""Mep.Feature.{name}"",
    ""references"": [],
    ""includePlatforms"": [],
    ""excludePlatforms"": [],
    ""allowUnsafeCode"": false,
    ""overrideReferences"": false,
    ""precompiledReferences"": [],
    ""autoReferenced"": true,
    ""defineConstraints"": [],
    ""versionDefines"": [],
    ""noEngineReferences"": false
}}";
        File.WriteAllText(Path.Combine(Application.dataPath, runtimeAsmdefPath.Substring("Assets/".Length)), runtimeAsmdefContent);

        // Create Model Interface script
        string modelScriptPath = Path.Combine(scriptsFolderPath, $"I{name}Model.cs");
        string modelScriptContent = $@"namespace Mep.Feature.{name}
{{
    public interface I{name}Model
    {{
        // Add your model properties and methods here
    }}
}}";
        File.WriteAllText(Path.Combine(Application.dataPath, modelScriptPath.Substring("Assets/".Length)), modelScriptContent);

        // Create View Interface script
        string viewScriptPath = Path.Combine(scriptsFolderPath, $"I{name}View.cs");
        string viewScriptContent = $@"namespace Mep.Feature.{name}
{{
    public interface I{name}View
    {{
        // Add your view methods here
    }}
}}";
        File.WriteAllText(Path.Combine(Application.dataPath, viewScriptPath.Substring("Assets/".Length)), viewScriptContent);

        // Create Presenter script
        string presenterScriptPath = Path.Combine(scriptsFolderPath, $"{name}Presenter.cs");
        string presenterScriptContent = $@"namespace Mep.Feature.{name}
{{
    public class {name}Presenter
    {{
        private readonly I{name}Model _model;
        private readonly I{name}View _view;

        public {name}Presenter(I{name}Model model, I{name}View view)
        {{
            _model = model;
            _view = view;
        }}

        // Add your presenter logic here
    }}
}}";
        File.WriteAllText(Path.Combine(Application.dataPath, presenterScriptPath.Substring("Assets/".Length)), presenterScriptContent);

        // Create Editor Test asmdef
        string editorTestAsmdefPath = Path.Combine(editorTestFolderPath, $"{name}.Editor.Test.asmdef");
        string editorTestAsmdefContent = $@"{{
    ""name"": ""{name}.Editor.Test"",
    ""rootNamespace"": ""Mep.Feature.{name}.Editor.Tests"",
    ""references"": [
        ""{name}.Runtime"",
        ""UnityEngine.TestRunner"",
        ""UnityEditor.TestRunner""
    ],
    ""includePlatforms"": [
        ""Editor""
    ],
    ""excludePlatforms"": [],
    ""allowUnsafeCode"": false,
    ""overrideReferences"": false,
    ""precompiledReferences"": [],
    ""autoReferenced"": false,
    ""defineConstraints"": [
        ""UNITY_INCLUDE_TESTS""
    ],
    ""versionDefines"": [],
    ""noEngineReferences"": false
}}";
        File.WriteAllText(Path.Combine(Application.dataPath, editorTestAsmdefPath.Substring("Assets/".Length)), editorTestAsmdefContent);

        // Create Runtime Test asmdef
        string runtimeTestAsmdefPath = Path.Combine(runtimeTestFolderPath, $"{name}.Runtime.Test.asmdef");
        string runtimeTestAsmdefContent = $@"{{
    ""name"": ""{name}.Runtime.Test"",
    ""rootNamespace"": ""Mep.Feature.{name}.Runtime.Tests"",
    ""references"": [
        ""{name}.Runtime"",
        ""UnityEngine.TestRunner"",
        ""UnityEditor.TestRunner""
    ],
    ""includePlatforms"": [],
    ""excludePlatforms"": [],
    ""allowUnsafeCode"": false,
    ""overrideReferences"": true,
    ""precompiledReferences"": [
        ""nunit.framework.dll""
    ],
    ""autoReferenced"": false,
    ""defineConstraints"": [
        ""UNITY_INCLUDE_TESTS""
    ],
    ""versionDefines"": [],
    ""noEngineReferences"": false
}}";
        File.WriteAllText(Path.Combine(Application.dataPath, runtimeTestAsmdefPath.Substring("Assets/".Length)), runtimeTestAsmdefContent);

        if (isCreateDemo)
            CreateDemo(editorTestFolderPath, runtimeTestFolderPath, name);

        // Refresh the Asset Database
        AssetDatabase.Refresh();

        Debug.Log($"Feature structure created for '{name}' at: {featureFolderPath}");
        EditorUtility.DisplayDialog("Success", $"Feature '{name}' created successfully!", "OK");
    }

    public void CreateDemo(string editorTestFolderPath, string runtimeTestFolderPath, string name)
    {
        // Create demo Editor Test script
        string editorTestScriptPath = Path.Combine(editorTestFolderPath, $"{name}EditorTests.cs");
        string editorTestScriptContent = $@"using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace {name}.Tests
{{
    public class {name}EditorTests
    {{
        [Test]
        public void EditorTest_SampleTest_Passes()
        {{
            // Arrange
            var testValue = 42;

            // Act
            var result = testValue * 2;

            // Assert
            Assert.AreEqual(84, result);
        }}

        [Test]
        public void EditorTest_AssetDatabaseAvailable()
        {{
            // This test demonstrates Editor-only functionality
            Assert.IsNotNull(AssetDatabase.GetAssetPath(Selection.activeObject));
        }}
    }}
}}";
        File.WriteAllText(Path.Combine(Application.dataPath, editorTestScriptPath.Substring("Assets/".Length)), editorTestScriptContent);

        // Create demo Runtime Test script
        string runtimeTestScriptPath = Path.Combine(runtimeTestFolderPath, $"{name}RuntimeTests.cs");
        string runtimeTestScriptContent = $@"using NUnit.Framework;
using UnityEngine;

namespace {name}.Tests
{{
    public class {name}RuntimeTests
    {{
        [Test]
        public void RuntimeTest_SampleTest_Passes()
        {{
            // Arrange
            var testValue = 10;

            // Act
            var result = testValue + 5;

            // Assert
            Assert.AreEqual(15, result);
        }}

        [Test]
        public void RuntimeTest_GameObjectCreation()
        {{
            // Arrange & Act
            var gameObject = new GameObject(""TestObject"");

            // Assert
            Assert.IsNotNull(gameObject);
            Assert.AreEqual(""TestObject"", gameObject.name);

            // Cleanup
            Object.DestroyImmediate(gameObject);
        }}
    }}
}}";
        File.WriteAllText(Path.Combine(Application.dataPath, runtimeTestScriptPath.Substring("Assets/".Length)), runtimeTestScriptContent);

    }
}
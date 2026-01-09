using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using System.IO;
using UnityEngine;
using System;
using System.Linq;

public class CreateInlineTest : AssetPostprocessor, IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    // Build order - lower numbers execute first
    public int callbackOrder => 0;

    private static string savedDefineSymbols = null;

    // Called before build starts - remove inline test symbols to exclude test code from build
    public void OnPreprocessBuild(BuildReport report)
    {
        var targetGroup = BuildPipeline.GetBuildTargetGroup(report.summary.platform);
        string currentDefines = PlayerSettings.GetScriptingDefineSymbolsForGroup(targetGroup);

        // Save current defines for restoration after build
        savedDefineSymbols = currentDefines;

        // Remove inline test symbols
        string updatedDefines = RemoveInlineTestSymbols(currentDefines);

        if (updatedDefines != currentDefines)
        {
            PlayerSettings.SetScriptingDefineSymbolsForGroup(targetGroup, updatedDefines);
            Debug.Log($"[InlineTest] Removed INLINE_TEST symbols from build. Test code will be excluded.");

            // Force recompile to apply changes
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        }
    }

    // Called after build completes - restore inline test symbols for editor use
    public void OnPostprocessBuild(BuildReport report)
    {
        if (string.IsNullOrEmpty(savedDefineSymbols))
            return;

        var targetGroup = BuildPipeline.GetBuildTargetGroup(report.summary.platform);
        PlayerSettings.SetScriptingDefineSymbolsForGroup(targetGroup, savedDefineSymbols);
        Debug.Log($"[InlineTest] Restored INLINE_TEST symbols after build.");

        savedDefineSymbols = null;

        // Refresh to restore editor functionality
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
    }

    private static string RemoveInlineTestSymbols(string defines)
    {
        if (string.IsNullOrEmpty(defines))
            return defines;

        // Split by semicolon, remove inline test symbols, rejoin
        var symbolList = defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                               .Where(s => s != "INLINE_TEST_RUNTIME" && s != "INLINE_TEST_EDITOR")
                               .ToArray();

        return string.Join(";", symbolList);
    }
    // Auto-run after compilation to ensure symbols are defined
    [UnityEditor.Callbacks.DidReloadScripts]
    private static void OnScriptsReloaded()
    {
        EnsureInlineTestDefineSymbol();
    }

    [MenuItem("Assets/Generate Inline Tests", false, 12)]
    public static void GenerateInlineTests()
    {
        GenerateInlineTestsFromFiles();
    }

    [MenuItem("Assets/Check InlineTest and Ensure Define Symbol", false, 13)]
    private static void EnsureInlineTestDefineSymbol()
    {
        string defineSymbolRuntime = "INLINE_TEST_RUNTIME";
        string defineSymbolEditor = "INLINE_TEST_EDITOR";
        var targetGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
        string defines = PlayerSettings.GetScriptingDefineSymbolsForGroup(targetGroup);

        // Only run if at least one symbol is missing
        if (!defines.Contains(defineSymbolRuntime) || !defines.Contains(defineSymbolEditor))
        {
            bool changed = false;

            if (!defines.Contains(defineSymbolEditor))
            {
                defines = DefineSymbolIfNeed(defineSymbolEditor, defines, targetGroup);
                changed = true;
            }

            if (!defines.Contains(defineSymbolRuntime))
            {
                defines = DefineSymbolIfNeed(defineSymbolRuntime, defines, targetGroup);
                changed = true;
            }

            if (changed)
            {
                AssetDatabase.Refresh();
            }
        }
    }

    private static string DefineSymbolIfNeed(string symbol, string defines, BuildTargetGroup targetGroup)
    {
        if (!defines.Contains(symbol))
        {
            if (string.IsNullOrEmpty(defines))
            {
                defines = symbol;
            }
            else
            {
                defines += ";" + symbol;
            }

            PlayerSettings.SetScriptingDefineSymbolsForGroup(targetGroup, defines);
            Debug.Log($"Added '{symbol}' to Scripting Define Symbols");
        }
        return defines;
    }

    // Auto-generate tests when scripts are modified
    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
    {
        bool hasInlineTestChanges = false;

        foreach (string assetPath in importedAssets)
        {
            // Only process .cs files
            if (!assetPath.EndsWith(".cs")) continue;

            // Skip generated test files to avoid infinite loops
            if (assetPath.Contains("Generated") && assetPath.Contains("Tests")) continue;

            // Skip InlineTest utility files
            if (assetPath.Contains("CreateInlineTest") || assetPath.Contains("CreateTestAssembly")) continue;

            // Check if the file contains inline tests
            string fullPath = Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length));
            if (!File.Exists(fullPath)) continue;

            string content = File.ReadAllText(fullPath);
            if (content.Contains("#if INLINE_TEST_RUNTIME") || content.Contains("#if INLINE_TEST_EDITOR"))
            {
                // Optimization: Check if inline test content actually changed
                if (!HasInlineTestContentChanged(fullPath, content))
                {
                    Debug.Log($"Inline test content unchanged, skipping generation for: {assetPath}");
                    continue;
                }

                hasInlineTestChanges = true;
                Debug.Log($"Detected inline test changes in: {assetPath}");

                // Generate tests for this file
                GenerateTestFileFromInlineTests(fullPath, assetPath, content);
            }
        }

        if (hasInlineTestChanges)
        {
            AssetDatabase.Refresh();
            Debug.Log("Auto-generated inline tests after file changes");
        }
    }

    private static bool HasInlineTestContentChanged(string fullPath, string content)
    {
        string className = Path.GetFileNameWithoutExtension(fullPath);
        string sourceDirectory = Path.GetDirectoryName(fullPath);
        string namespaceName = ExtractNamespace(content);

        // Quick check: if source assembly can't be detected, skip
        string sourceAssemblyName = DetectSourceAssembly(sourceDirectory);
        if (string.IsNullOrEmpty(sourceAssemblyName))
        {
            return false; // Will be skipped in main generation anyway
        }

        // Check both Runtime and Editor test files
        bool runtimeChanged = CheckTestTypeChanged(fullPath, content, className, namespaceName, "#if INLINE_TEST_RUNTIME", "Runtime");
        bool editorChanged = CheckTestTypeChanged(fullPath, content, className, namespaceName, "#if INLINE_TEST_EDITOR", "Editor");

        return runtimeChanged || editorChanged;
    }

    private static bool CheckTestTypeChanged(string fullPath, string content, string className,
                                              string namespaceName, string defineSymbol, string testType)
    {
        // Extract inline test sections for this type
        var inlineTestSections = new System.Text.StringBuilder();
        int searchStart = 0;
        int sectionsFound = 0;

        while (true)
        {
            int startIndex = content.IndexOf(defineSymbol, searchStart);
            if (startIndex == -1)
                break;

            int endIndex = content.IndexOf("#endif", startIndex);
            if (endIndex == -1)
                break;

            string section = content.Substring(startIndex, endIndex - startIndex);
            inlineTestSections.AppendLine(section);
            sectionsFound++;

            searchStart = endIndex + 6;
        }

        // If no sections found, check if generated file exists (should be deleted)
        if (sectionsFound == 0)
        {
            string testDirectory = "Assets/Scripts/InlineTests";
            string testDirName = testType == "Runtime" ? "RuntimeTest" : "EditorTest";
            string possibleTestPath = Path.Combine(Application.dataPath, "Scripts", "InlineTests", "Tests", testDirName, $"{className}Generated{testType}Tests.cs");

            // If file exists but no sections, it needs to be handled (changed state)
            return File.Exists(possibleTestPath);
        }

        string inlineTestCode = inlineTestSections.ToString();

        // Extract test methods
        string testMethods = ExtractTestMethods(inlineTestCode);
        if (string.IsNullOrEmpty(testMethods))
        {
            return false;
        }

        // Generate what the test file content would be
        string expectedContent = GenerateTestFileContent(className, namespaceName, testMethods, content);

        // Find the actual test file
        string testDirectory2 = "Assets/Scripts/InlineTests";
        string testDirName2 = testType == "Runtime" ? "RuntimeTest" : "EditorTest";
        string testFilePath = Path.Combine(Application.dataPath, "Scripts", "InlineTests", "Tests", testDirName2, $"{className}Generated{testType}Tests.cs");

        // If file doesn't exist, it's a change
        if (!File.Exists(testFilePath))
        {
            return true;
        }

        // Compare content
        string existingContent = File.ReadAllText(testFilePath);
        return existingContent != expectedContent;
    }

    public static void GenerateInlineTestsFromFiles()
    {
        // Find all .cs files in the Assets folder
        string assetsPath = Application.dataPath;
        string[] allCsFiles = Directory.GetFiles(assetsPath, "*.cs", SearchOption.AllDirectories);
        int testsGenerated = 0;

        Debug.Log("Scanning for inline tests in .cs files...");
        foreach (string fullPath in allCsFiles)
        {
            if (!File.Exists(fullPath)) continue;

            string content = File.ReadAllText(fullPath);

            // Check if file contains inline tests (runtime or editor)
            if (content.Contains("#if INLINE_TEST_RUNTIME") || content.Contains("#if INLINE_TEST_EDITOR"))
            {
                // Convert full path to asset path
                string assetPath = "Assets" + fullPath.Substring(assetsPath.Length).Replace("\\", "/");

                testsGenerated += GenerateTestFileFromInlineTests(fullPath, assetPath, content);
            }
        }

        AssetDatabase.Refresh();

        if (testsGenerated > 0)
        {
            Debug.Log($"Generated {testsGenerated} test file(s) from inline tests.");
            EditorUtility.DisplayDialog("Success", $"Generated {testsGenerated} test file(s) from inline tests.", "OK");
        }
        else
        {
            Debug.Log("No inline tests found.");
            EditorUtility.DisplayDialog("Info", "No inline tests found in the project.", "OK");
        }
    }

    private static int GenerateTestFileFromInlineTests(string fullPath, string assetPath, string content)
    {
        // Extract namespace and class name
        string className = Path.GetFileNameWithoutExtension(fullPath);
        if (className == nameof(CreateTestAssembly) || className == nameof(CreateInlineTest))
        {
            // Skip generating tests for CreateTestAssembly and CreateInlineTest classes themselves
            return 0;
        }

        // Detect the assembly that contains this script
        string sourceDirectory = Path.GetDirectoryName(fullPath);
        string sourceAssemblyName = DetectSourceAssembly(sourceDirectory);

        if (string.IsNullOrEmpty(sourceAssemblyName))
        {
            Debug.LogWarning($"Skipping test generation for {className}: Script is in Assembly-CSharp (default Unity assembly). Please create an assembly definition for your scripts first.");
            return 0;
        }

        Debug.Log($"Detected source assembly: {sourceAssemblyName}");
        string namespaceName = ExtractNamespace(content);

        Debug.Log("Generating test file from inline tests in: " + fullPath);

        int filesGenerated = 0;

        // Process Runtime Tests
        filesGenerated += ProcessTestType(fullPath, content, className, namespaceName, sourceAssemblyName,
                                          "#if INLINE_TEST_RUNTIME", "Runtime");

        // Process Editor Tests
        filesGenerated += ProcessTestType(fullPath, content, className, namespaceName, sourceAssemblyName,
                                          "#if INLINE_TEST_EDITOR", "Editor");

        return filesGenerated;
    }

    private static int ProcessTestType(string fullPath, string content, string className,
                                       string namespaceName, string sourceAssemblyName,
                                       string defineSymbol, string testType)
    {
        // Extract inline test code sections for this test type
        var inlineTestSections = new System.Text.StringBuilder();
        int searchStart = 0;
        int sectionsFound = 0;

        while (true)
        {
            int startIndex = content.IndexOf(defineSymbol, searchStart);
            if (startIndex == -1)
                break;

            // Find the matching #endif after the start
            int endIndex = content.IndexOf("#endif", startIndex);
            if (endIndex == -1)
            {
                Debug.LogWarning($"No #endif found after {defineSymbol} at position {startIndex} in {className}");
                break;
            }

            string section = content.Substring(startIndex, endIndex - startIndex);
            inlineTestSections.AppendLine(section);
            sectionsFound++;

            Debug.Log($"Found {defineSymbol} section #{sectionsFound} from position {startIndex} to {endIndex}");

            // Move search position past this #endif
            searchStart = endIndex + 6; // length of "#endif"
        }

        if (sectionsFound == 0)
        {
            Debug.Log($"No {defineSymbol} sections found in {className}");
            return 0;
        }

        string inlineTestCode = inlineTestSections.ToString();
        Debug.Log($"Merged {sectionsFound} {defineSymbol} section(s), total length: {inlineTestCode.Length}");

        // Extract test methods from inline code
        string testMethods = ExtractTestMethods(inlineTestCode);
        if (string.IsNullOrEmpty(testMethods))
        {
            Debug.LogWarning($"No test methods extracted from {className} for {testType} tests");
            return 0;
        }

        // Determine test file location based on test type
        string sourceDirectory = "Assets/Scripts/InlineTests";
        string testDirectory = FindOrCreateTestDirectory(sourceDirectory, testType);

        if (string.IsNullOrEmpty(testDirectory))
        {
            Debug.LogWarning($"No test directory found for {className} at {sourceDirectory}");
            return 0;
        }

        // Ensure assembly definition exists in test directory
        EnsureAssemblyDefinitionExists(testDirectory, sourceAssemblyName);

        string testFileName = $"{className}Generated{testType}Tests.cs";
        string testFilePath = Path.Combine(testDirectory, testFileName);

        // Generate test file content
        string testFileContent = GenerateTestFileContent(className, namespaceName, testMethods, content);

        // Check if file already exists and content is the same (optimization)
        if (File.Exists(testFilePath))
        {
            string existingContent = File.ReadAllText(testFilePath);
            if (existingContent == testFileContent)
            {
                Debug.Log($"{testType} test file unchanged, skipping write: {testFilePath}");
                return 1; // Still count as processed
            }
        }

        // Write test file only if content changed or file doesn't exist
        File.WriteAllText(testFilePath, testFileContent);
        Debug.Log($"Generated {testType} test file: {testFilePath}");

        return 1;
    }

    private static string ExtractNamespace(string content)
    {
        var namespaceMatch = System.Text.RegularExpressions.Regex.Match(content, @"namespace\s+([\w\.]+)");
        return namespaceMatch.Success ? namespaceMatch.Groups[1].Value : "";
    }

    private static string ExtractTestMethods(string inlineCode)
    {
        var lines = inlineCode.Split('\n');
        var testCode = new System.Text.StringBuilder();
        int depth = 0;
        bool skipClassDeclaration = false;
        int classStartDepth = -1;

        Debug.Log("Extracting test methods from inline code...");
        Debug.Log($"Total lines to process: {lines.Length}");

        foreach (var line in lines)
        {
            string trimmedLine = line.Trim();

            // Skip preprocessor directives
            if (trimmedLine.StartsWith("#if") || trimmedLine.StartsWith("#endif"))
            {
                continue;
            }

            // Skip using statements - we'll add those in the generated file
            if (trimmedLine.StartsWith("using "))
            {
                continue;
            }

            // Count braces to track depth
            int openBraces = line.Split('{').Length - 1;
            int closeBraces = line.Split('}').Length - 1;

            // Detect class declarations to skip them (but keep their content)
            if ((trimmedLine.Contains("public class") || trimmedLine.Contains("private class")) &&
                !trimmedLine.Contains("[") && !trimmedLine.Contains("//"))
            {
                Debug.Log($"Found class declaration, will skip: {trimmedLine}");
                skipClassDeclaration = true;
                classStartDepth = depth;
                depth += openBraces - closeBraces;
                continue;
            }

            // If we're skipping a class declaration, check if we've closed it
            if (skipClassDeclaration)
            {
                depth += openBraces - closeBraces;

                // Skip the opening brace line if it's just a brace
                if (trimmedLine == "{" && depth == classStartDepth + 1)
                {
                    Debug.Log("Skipping class opening brace");
                    continue;
                }

                // If we're back to the depth we started at, we've closed the class
                if (depth == classStartDepth && trimmedLine == "}")
                {
                    Debug.Log("Reached end of class declaration, resuming normal processing");
                    skipClassDeclaration = false;
                    classStartDepth = -1;
                    continue;
                }
            }
            else
            {
                depth += openBraces - closeBraces;
            }

            // Convert InlineTest namespace references
            string processedLine = line.Replace("InlineTest.TestAttribute", "NUnit.Framework.TestAttribute")
                                       .Replace("InlineTest.TestCaseAttribute", "NUnit.Framework.TestCaseAttribute")
                                       .Replace("InlineTest.SetUpAttribute", "NUnit.Framework.SetUpAttribute")
                                       .Replace("InlineTest.TearDownAttribute", "NUnit.Framework.TearDownAttribute");

            // Convert Expect() syntax to Assert
            if (processedLine.Contains("Expect(") && (processedLine.Contains(").Return(") || processedLine.Contains(").Is(")))
            {
                processedLine = ExpectToAssertConverter.ConvertExpectToAssert(processedLine);
            }
            else if (processedLine.Contains("Expect(") && processedLine.Contains(").IsTrue()"))
            {
                processedLine = ExpectToAssertConverter.ConvertExpectToBoolAssert(processedLine, true);
            }
            else if (processedLine.Contains("Expect(") && processedLine.Contains(").IsFalse()"))
            {
                processedLine = ExpectToAssertConverter.ConvertExpectToBoolAssert(processedLine, false);
            }
            else if (processedLine.Contains("Expect(") && processedLine.Contains(").IsNotNull()"))
            {
                processedLine = ExpectToAssertConverter.ConvertExpectToNotNullAssert(processedLine);
            }
            else if (processedLine.Contains("Expect(") && processedLine.Contains(").IsNull()"))
            {
                processedLine = ExpectToAssertConverter.ConvertExpectToNullAssert(processedLine);
            }

            testCode.AppendLine(processedLine);
            Debug.Log($"Depth: {depth} - Line: {trimmedLine}");
        }

        string result = testCode.ToString();
        Debug.Log("Extract content: " + result);
        Debug.Log($"Extracted test code length: {result.Length}");

        return result;
    }

    private static string FindOrCreateTestDirectory(string sourceDirectory, string testType)
    {
        // Determine the test directory name based on test type
        string testDirName = testType == "Runtime" ? "RuntimeTest" : "EditorTest";

        // Try to find Tests/RuntimeTest or Tests/EditorTest folder
        string currentDir = sourceDirectory;

        Debug.Log($"Searching for {testDirName} directory starting from: {sourceDirectory}");

        while (currentDir.Contains("Assets"))
        {
            string testDir = Path.Combine(currentDir, "Tests", testDirName);
            Debug.Log($"Checking: {testDir}");
            if (Directory.Exists(testDir))
            {
                Debug.Log($"Found {testDirName} directory: {testDir}");
                return testDir;
            }

            string parentDir = Directory.GetParent(currentDir)?.FullName;
            if (parentDir == currentDir || parentDir == null) break;
            currentDir = parentDir;
        }

        // No test directory found, create one in the source directory
        Debug.Log($"No test directory found, creating new {testDirName} structure in: {sourceDirectory}");

        string testsDir = Path.Combine(sourceDirectory, "Tests");
        string testDirectory = Path.Combine(testsDir, testDirName);

        try
        {
            Directory.CreateDirectory(testDirectory);
            Debug.Log($"Created {testDirName} directory: {testDirectory}");

            // Refresh AssetDatabase to recognize the new folders
            AssetDatabase.Refresh();

            return testDirectory;
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to create test directory: {ex.Message}");
            return null;
        }
    }

    private static void EnsureAssemblyDefinitionExists(string testDirectory, string sourceAssemblyName)
    {
        // Check if the directory already has an .asmdef file
        string[] asmdefFiles = Directory.GetFiles(testDirectory, "*.asmdef");
        string asmdefContent = "";

        if (asmdefFiles.Length > 0)
        {
            string existingAsmdefPath = asmdefFiles[0];
            Debug.Log($"Assembly definition already exists: {existingAsmdefPath}");

            // Check if it references the source assembly
            asmdefContent = File.ReadAllText(existingAsmdefPath);

            // Check if source assembly is already referenced
            if (asmdefContent.Contains($"\"{sourceAssemblyName}\""))
            {
                Debug.Log($"Assembly definition already references {sourceAssemblyName}");
                return;
            }

            // Add the source assembly to references
            Debug.Log($"Adding reference to {sourceAssemblyName} in existing assembly definition");

            // Parse the references section
            var referencesMatch = System.Text.RegularExpressions.Regex.Match(
                asmdefContent,
                @"""references""\s*:\s*\[(.*?)\]",
                System.Text.RegularExpressions.RegexOptions.Singleline
            );

            if (referencesMatch.Success)
            {
                string referencesContent = referencesMatch.Groups[1].Value.Trim();
                string newReference = $"\"{sourceAssemblyName}\"";

                string updatedReferences;
                if (string.IsNullOrWhiteSpace(referencesContent))
                {
                    // Empty references array
                    updatedReferences = $"\"references\": [\n        {newReference}\n    ]";
                }
                else
                {
                    // Add to existing references
                    updatedReferences = $"\"references\": [\n        {newReference},\n{referencesContent}\n    ]";
                }

                // Replace the references section
                string updatedContent = System.Text.RegularExpressions.Regex.Replace(
                    asmdefContent,
                    @"""references""\s*:\s*\[.*?\]",
                    updatedReferences,
                    System.Text.RegularExpressions.RegexOptions.Singleline
                );

                // Write the updated content
                File.WriteAllText(existingAsmdefPath, updatedContent);
                Debug.Log($"Updated assembly definition to reference {sourceAssemblyName}");
            }
            else
            {
                Debug.LogWarning($"Could not parse references section in {existingAsmdefPath}");
            }

            return;
        }

        // Determine if this is EditorTest or RuntimeTest
        bool isEditorTest = testDirectory.Contains("EditorTest");
        bool isRuntimeTest = testDirectory.Contains("RuntimeTest");

        if (!isEditorTest && !isRuntimeTest)
        {
            Debug.LogWarning($"Unable to determine test type for directory: {testDirectory}");
            return;
        }

        // Get feature name from directory structure
        string featureName = ExtractFeatureName(testDirectory);
        string asmdefName = isEditorTest ? $"{featureName}.Editor.Test" : $"{featureName}.Runtime.Test";
        string asmdefFileName = $"{asmdefName}.asmdef";
        string asmdefPath = Path.Combine(testDirectory, asmdefFileName);

        // Create assembly definition content
        asmdefContent = "";
        if (isEditorTest)
        {
            asmdefContent = $@"{{
    ""name"": ""{asmdefName}"",
    ""rootNamespace"": ""Mep.Feature.{featureName}.Editor.Tests"",
    ""references"": [
        ""{sourceAssemblyName}"",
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
        }
        else
        {
            asmdefContent = $@"{{
    ""name"": ""{asmdefName}"",
    ""rootNamespace"": ""Mep.Feature.{featureName}.Runtime.Tests"",
    ""references"": [
        ""{sourceAssemblyName}"",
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
        }

        // Write the assembly definition file
        File.WriteAllText(asmdefPath, asmdefContent);
        Debug.Log($"Created assembly definition: {asmdefPath}");
    }

    private static string DetectSourceAssembly(string sourceDirectory)
    {
        // Search for .asmdef file in the current directory and parent directories
        string currentDir = sourceDirectory;

        while (currentDir.Contains("Assets"))
        {
            string[] asmdefFiles = Directory.GetFiles(currentDir, "*.asmdef");

            if (asmdefFiles.Length > 0)
            {
                // Found an assembly definition file
                string asmdefPath = asmdefFiles[0];
                string asmdefContent = File.ReadAllText(asmdefPath);

                // Extract the assembly name from the JSON content
                var nameMatch = System.Text.RegularExpressions.Regex.Match(asmdefContent, @"""name""\s*:\s*""([^""]+)""");
                if (nameMatch.Success)
                {
                    return nameMatch.Groups[1].Value;
                }
            }

            string parentDir = Directory.GetParent(currentDir)?.FullName;
            if (parentDir == currentDir || parentDir == null) break;
            currentDir = parentDir;
        }

        // No assembly definition found, which means it's in Assembly-CSharp
        return null;
    }

    private static string ExtractFeatureName(string testDirectory)
    {
        // Extract feature name from path like: .../Feature/ResultRank/Tests/RuntimeTest
        // Expected result: "ResultRank"
        string normalizedPath = testDirectory.Replace("\\", "/");
        string[] pathParts = normalizedPath.Split('/');

        // Find the index of "Tests" and get the parent folder name
        for (int i = pathParts.Length - 1; i >= 0; i--)
        {
            if (pathParts[i] == "Tests" && i > 0)
            {
                return pathParts[i - 1];
            }
        }

        // Fallback: return "Generated" if we can't determine the feature name
        Debug.LogWarning($"Could not extract feature name from path: {testDirectory}");
        return "Generated";
    }

    private static string GenerateTestFileContent(string className, string namespaceName, string testMethods, string originalContent)
    {
        // Extract using statements from original file
        var usingStatements = new System.Text.StringBuilder();
        usingStatements.AppendLine("using NUnit.Framework;");
        usingStatements.AppendLine("using UnityEngine;");

        if (!string.IsNullOrEmpty(namespaceName))
        {
            usingStatements.AppendLine($"using {namespaceName};");
        }

        // Check if original file uses NSubstitute
        if (originalContent.Contains("NSubstitute"))
        {
            usingStatements.AppendLine("using NSubstitute;");
        }

        string testNamespace = !string.IsNullOrEmpty(namespaceName) ? $"{namespaceName}.Tests" : "Tests";

        return $@"{usingStatements}
namespace {testNamespace}
{{
    // Auto-generated from inline tests in {className}.cs
    // Do not edit manually - regenerate using 'Assets > Generate Inline Tests'
    public class {className}GeneratedTests
    {{
{testMethods}
    }}
}}";
    }
}

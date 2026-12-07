using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class ScenarioJsonImporter : AssetPostprocessor
{
    private const string ScenariosFolder = "Assets/Scenarios";

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        List<string> jsonPaths = new List<string>();

        foreach (string assetPath in importedAssets)
        {
            if (assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
                assetPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                jsonPaths.Add(assetPath);
            }
        }

        if (jsonPaths.Count == 0)
        {
            return;
        }

        // Delay asset creation/modification until after Unity finishes the current import pass
        EditorApplication.delayCall += () => ProcessJsonFiles(jsonPaths);
    }

    private static void ProcessJsonFiles(List<string> jsonPaths)
    {
        EnsureScenariosFolderExists();

        // Load all existing DialogueScenarioSO assets once, indexed by scenarioId
        Dictionary<string, DialogueScenarioSO> scenariosById = LoadExistingScenarios();
        bool anyAssetCreatedOrUpdated = false;

        // PASS 1: Validate each JSON and create/update its .asset file
        foreach (string assetPath in jsonPaths)
        {
            string fullPath = Path.GetFullPath(assetPath);
            string fileName = Path.GetFileName(assetPath);

            if (!File.Exists(fullPath))
            {
                continue;
            }

            string rawJson;
            try
            {
                rawJson = File.ReadAllText(fullPath);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ScenarioJsonImporter] Failed to read '{fileName}': {ex.Message}");
                continue;
            }

            if (!ScenarioValidator.Validate(rawJson, fullPath, out ScenarioDto dto, out string errorReason))
            {
                Debug.LogError($"[ScenarioJsonImporter] Validation failed for '{fileName}': {errorReason}");
                continue;
            }

            // Convert ChoiceDto[] -> DialogueChoice[] (target stays null until Pass 2)
            DialogueChoice[] mappedChoices = new DialogueChoice[dto.choices.Length];
            for (int i = 0; i < dto.choices.Length; i++)
            {
                ChoiceDto choiceDto = dto.choices[i];
                mappedChoices[i] = new DialogueChoice
                {
                    choiceId = choiceDto.choiceId,
                    choiceText = choiceDto.choiceText,
                    targetScenarioId = choiceDto.targetScenarioId,
                    target = null
                };
            }

            string[] copiedLines = (string[])dto.dialogueLines.Clone();

            // Update existing asset if scenarioId already exists; otherwise create a new .asset
            if (scenariosById.TryGetValue(dto.scenarioId, out DialogueScenarioSO existingAsset))
            {
                ApplyDtoToAsset(existingAsset, dto, copiedLines, mappedChoices);
                EditorUtility.SetDirty(existingAsset);
                anyAssetCreatedOrUpdated = true;
            }
            else
            {
                DialogueScenarioSO newAsset = ScriptableObject.CreateInstance<DialogueScenarioSO>();
                ApplyDtoToAsset(newAsset, dto, copiedLines, mappedChoices);

                string baseName = Path.GetFileNameWithoutExtension(assetPath);
                string targetAssetPath = $"{ScenariosFolder}/{baseName}.asset";

                // Prevent accidentally overwriting an unrelated scenario that shares the filename
                if (AssetDatabase.LoadAssetAtPath<DialogueScenarioSO>(targetAssetPath) != null)
                {
                    targetAssetPath = AssetDatabase.GenerateUniqueAssetPath(targetAssetPath);
                }

                AssetDatabase.CreateAsset(newAsset, targetAssetPath);
                scenariosById[dto.scenarioId] = newAsset;
                anyAssetCreatedOrUpdated = true;
            }
        }

        if (!anyAssetCreatedOrUpdated)
        {
            return;
        }

        // PASS 2: Resolve targetScenarioId -> direct ScriptableObject reference
        ResolveAllScenarioLinks(scenariosById);

        AssetDatabase.SaveAssets();
    }

    private static void ApplyDtoToAsset(
        DialogueScenarioSO asset,
        ScenarioDto dto,
        string[] dialogueLines,
        DialogueChoice[] choices)
    {
        asset.scenarioId = dto.scenarioId;
        asset.scenarioName = dto.scenarioName;
        asset.speakerName = dto.speakerName;
        asset.fontFamily = dto.fontFamily;
        asset.dialogueLines = dialogueLines;
        asset.choices = choices;
    }

    private static void EnsureScenariosFolderExists()
    {
        if (!AssetDatabase.IsValidFolder(ScenariosFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Scenarios");
        }
    }

    private static Dictionary<string, DialogueScenarioSO> LoadExistingScenarios()
    {
        Dictionary<string, DialogueScenarioSO> lookup = new Dictionary<string, DialogueScenarioSO>();
        string[] guids = AssetDatabase.FindAssets("t:DialogueScenarioSO", new[] { ScenariosFolder });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            DialogueScenarioSO scenario = AssetDatabase.LoadAssetAtPath<DialogueScenarioSO>(path);

            if (scenario == null || string.IsNullOrEmpty(scenario.scenarioId))
            {
                continue;
            }

            if (lookup.ContainsKey(scenario.scenarioId))
            {
                Debug.LogWarning($"[ScenarioJsonImporter] Duplicate scenarioId '{scenario.scenarioId}' found at '{path}'. Skipping duplicate.");
                continue;
            }

            lookup[scenario.scenarioId] = scenario;
        }

        return lookup;
    }

    private static void ResolveAllScenarioLinks(Dictionary<string, DialogueScenarioSO> scenariosById)
    {
        foreach (DialogueScenarioSO scenario in scenariosById.Values)
        {
            if (scenario == null || scenario.choices == null)
            {
                continue;
            }

            bool modified = false;

            foreach (DialogueChoice choice in scenario.choices)
            {
                if (choice == null)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(choice.targetScenarioId))
                {
                    if (choice.target != null)
                    {
                        choice.target = null;
                        modified = true;
                    }
                    continue;
                }

                if (scenariosById.TryGetValue(choice.targetScenarioId, out DialogueScenarioSO targetAsset))
                {
                    if (choice.target != targetAsset)
                    {
                        choice.target = targetAsset;
                        modified = true;
                    }
                }
                else
                {
                    if (choice.target != null)
                    {
                        choice.target = null;
                        modified = true;
                    }

                    Debug.LogWarning(
                        $"[ScenarioJsonImporter] Scenario '{scenario.scenarioId}' choice '{choice.choiceId}' " +
                        $"references missing targetScenarioId '{choice.targetScenarioId}'. Target left empty and will retry on future imports."
                    );
                }
            }

            if (modified)
            {
                EditorUtility.SetDirty(scenario);
            }
        }
    }
}
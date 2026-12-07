using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

public static class ScenarioValidator
{
    private const long MaxFileSizeBytes = 1024 * 1024; // 1 MB

    private static readonly Regex _versionPattern = new Regex(@"^1\.\d+$");
    private static readonly Regex _idPattern = new Regex(@"^[A-Za-z0-9_-]+$");
    private static readonly Regex _forbiddenNameChars = new Regex(@"[\\/:*?""<>|]");
    private static readonly Regex _richTextTagPattern = new Regex(@"<(/?)(b|i|u)>", RegexOptions.IgnoreCase);

    public static bool Validate(string rawJson, string filePath, out ScenarioDto dto, out string errorReason)
    {
        dto = null;
        errorReason = "";

        // --- Gate 1: File Existence & Size (<= 1 MB) ---
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
        {
            errorReason = "File path does not exist.";
            return false;
        }

        FileInfo fileInfo = new FileInfo(filePath);
        if (fileInfo.Length > MaxFileSizeBytes)
        {
            errorReason = $"File size ({fileInfo.Length} bytes) exceeds the 1 MB limit.";
            return false;
        }

        // --- Gate 2: Safe JSON Deserialization ---
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            errorReason = "JSON file is empty or contains only whitespace.";
            return false;
        }

        ScenarioDto parsed;
        try
        {
            parsed = JsonUtility.FromJson<ScenarioDto>(rawJson);
        }
        catch (ArgumentException ex)
        {
            errorReason = $"Malformed JSON: {ex.Message}";
            return false;
        }

        if (parsed == null)
        {
            errorReason = "Failed to deserialize JSON into ScenarioDto.";
            return false;
        }

        // --- Gate 3: Top-Level String Fields ---
        if (string.IsNullOrEmpty(parsed.schemaVersion) || !_versionPattern.IsMatch(parsed.schemaVersion))
        {
            errorReason = $"Unsupported or missing schemaVersion '{parsed.schemaVersion}'. Expected format '1.x'.";
            return false;
        }

        if (string.IsNullOrEmpty(parsed.scenarioId) || parsed.scenarioId.Length > 64 || !_idPattern.IsMatch(parsed.scenarioId))
        {
            errorReason = $"Invalid scenarioId '{parsed.scenarioId}'. Must be 1-64 characters using only letters, digits, '_', and '-'.";
            return false;
        }

        if (string.IsNullOrEmpty(parsed.scenarioName) || parsed.scenarioName.Length > 100 || _forbiddenNameChars.IsMatch(parsed.scenarioName))
        {
            errorReason = $"Invalid scenarioName '{parsed.scenarioName}'. Must be 1-100 characters with no forbidden filename characters.";
            return false;
        }

        if (parsed.speakerName == null)
        {
            parsed.speakerName = "";
        }
        else if (parsed.speakerName.Length > 100)
        {
            errorReason = "speakerName exceeds the 100-character limit.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(parsed.fontFamily))
        {
            errorReason = "fontFamily is required and must be at least 1 character.";
            return false;
        }

        // --- Gate 4: Dialogue Lines & Rich Text Tag Balance ---
        if (parsed.dialogueLines == null || parsed.dialogueLines.Length == 0)
        {
            errorReason = "dialogueLines must contain at least 1 line.";
            return false;
        }

        for (int i = 0; i < parsed.dialogueLines.Length; i++)
        {
            string line = parsed.dialogueLines[i];
            if (line == null)
            {
                errorReason = $"dialogueLines[{i}] is null.";
                return false;
            }

            if (!AreRichTextTagsBalanced(line))
            {
                errorReason = $"dialogueLines[{i}] contains unbalanced <b>, <i>, or <u> rich text tags.";
                return false;
            }
        }

        // --- Gate 5: Choices Array & Choice ID Uniqueness ---
        if (parsed.choices == null)
        {
            parsed.choices = Array.Empty<ChoiceDto>();
        }

        if (parsed.choices.Length > 10)
        {
            errorReason = $"Scenario has {parsed.choices.Length} choices, exceeding the maximum of 10.";
            return false;
        }

        HashSet<string> seenChoiceIds = new HashSet<string>();

        for (int i = 0; i < parsed.choices.Length; i++)
        {
            ChoiceDto choice = parsed.choices[i];
            if (choice == null)
            {
                errorReason = $"choices[{i}] is null.";
                return false;
            }

            if (string.IsNullOrEmpty(choice.choiceId) || !_idPattern.IsMatch(choice.choiceId))
            {
                errorReason = $"choices[{i}] has an invalid choiceId '{choice.choiceId}'.";
                return false;
            }

            if (!seenChoiceIds.Add(choice.choiceId))
            {
                errorReason = $"Duplicate choiceId '{choice.choiceId}' found in scenario '{parsed.scenarioId}'.";
                return false;
            }

            if (string.IsNullOrEmpty(choice.choiceText))
            {
                errorReason = $"choices[{i}] ('{choice.choiceId}') must have non-empty choiceText.";
                return false;
            }

            if (choice.targetScenarioId == null)
            {
                choice.targetScenarioId = "";
            }
            else if (choice.targetScenarioId.Length > 0 &&
                     (choice.targetScenarioId.Length > 64 || !_idPattern.IsMatch(choice.targetScenarioId)))
            {
                errorReason = $"choices[{i}] ('{choice.choiceId}') has an invalid targetScenarioId '{choice.targetScenarioId}'.";
                return false;
            }
        }

        // --- Gate 6: All Checks Passed ---
        dto = parsed;
        return true;
    }

    private static bool AreRichTextTagsBalanced(string line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return true;
        }

        Stack<string> openTags = new Stack<string>();
        MatchCollection matches = _richTextTagPattern.Matches(line);

        foreach (Match match in matches)
        {
            bool isClosing = match.Groups[1].Value == "/";
            string tagName = match.Groups[2].Value.ToLowerInvariant();

            if (!isClosing)
            {
                openTags.Push(tagName);
            }
            else
            {
                if (openTags.Count == 0 || openTags.Pop() != tagName)
                {
                    return false;
                }
            }
        }

        return openTags.Count == 0;
    }
}
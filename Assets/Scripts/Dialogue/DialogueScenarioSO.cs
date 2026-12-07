using System;
using UnityEngine;

// Compiled asset created by the importer at Assets/Scenarios/<JSON filename>.asset
[CreateAssetMenu(menuName = "Dialogue/Scenario")]
public class DialogueScenarioSO : ScriptableObject
{
    public string scenarioId;
    public string scenarioName;
    public string speakerName;
    public string fontFamily;
    [TextArea] public string[] dialogueLines;
    public DialogueChoice[] choices;
}

[Serializable]
public class DialogueChoice
{
    public string choiceId;
    public string choiceText;
    public string targetScenarioId;       // kept for debugging and re-import
    public DialogueScenarioSO target;     // resolved in a second pass; null = dialogue ends
}

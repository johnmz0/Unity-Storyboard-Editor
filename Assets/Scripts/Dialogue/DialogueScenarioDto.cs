using System;



[Serializable]
public class ChoiceDto
{
    public string choiceId;
    public string choiceText;
    public string targetScenarioId;   // "" means the dialogue ends
}

[Serializable]
public class ScenarioDto
{
    public string schemaVersion;
    public string scenarioId;
    public string scenarioName;
    public string speakerName;
    public string fontFamily;
    public string[] dialogueLines;    // may contain TMP rich text tags: <b>, <i>, <u>
    public ChoiceDto[] choices;
}

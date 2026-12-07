using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class DialogueDisplay : MonoBehaviour
{
    [Header("Scenario")]
    [SerializeField] private DialogueScenarioSO scenario;

    [Header("UI References")]
    [SerializeField] private TMP_Text scenarioNameText;
    [SerializeField] private TMP_Text speakerNameText;
    [SerializeField] private TMP_Text dialogueText;

    [Header("Choice Buttons")]
    [SerializeField] private Button[] choiceButtons;
    [SerializeField] private TMP_Text[] choiceButtonTexts;

    private int currentLineIndex = 0;

    private void Start()
    {
        DisplayScenario();
    }

    // Displays a scenario
    public void DisplayScenario()
    {
        if (scenario == null)
        {
            Debug.LogWarning("No scenario assigned!");
            return;
        }

        currentLineIndex = 0;

        scenarioNameText.text = scenario.scenarioName;
        speakerNameText.text = scenario.speakerName;

        DisplayCurrentLine();
        DisplayChoices();
    }

    // Displays the current dialogue line
    private void DisplayCurrentLine()
    {
        if (currentLineIndex < scenario.dialogueLines.Length)
        {
            dialogueText.text = scenario.dialogueLines[currentLineIndex];
        }
    }

    // Advances to the next dialogue line
    public void NextLine()
    {
        if (currentLineIndex < scenario.dialogueLines.Length - 1)
        {
            currentLineIndex++;
            DisplayCurrentLine();
        }
    }

    // Displays available choices
    private void DisplayChoices()
    {
        // Hide all choice buttons first
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            choiceButtons[i].gameObject.SetActive(false);
        }

        // Display the scenario's choices
        for (int i = 0; i < scenario.choices.Length && i < choiceButtons.Length; i++)
        {
            int choiceIndex = i;

            choiceButtons[i].gameObject.SetActive(true);
            choiceButtonTexts[i].text = scenario.choices[i].choiceText;

            // Assign button click event
            choiceButtons[i].onClick.RemoveAllListeners();
            choiceButtons[i].onClick.AddListener(() => SelectChoice(choiceIndex));
        }
    }

    // Handles player selecting a choice
    private void SelectChoice(int choiceIndex)
    {
        DialogueScenarioSO nextScenario = scenario.choices[choiceIndex].target;

        if (nextScenario != null)
        {
            scenario = nextScenario;
            DisplayScenario();
        }
        else
        {
            Debug.Log("Dialogue ended.");
            dialogueText.text = "End of dialogue.";
        }
    }
}
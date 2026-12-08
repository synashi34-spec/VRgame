using UnityEngine;
using TMPro;

public class DifficultyManager : MonoBehaviour
{
    public static int selectedDifficulty = -1;

    public TextMeshProUGUI selectedText;

    void Start()
    {
        selectedText.text = "Selected : NONE";
    }

    public void SetEasy()
    {
        selectedDifficulty = 0;
        selectedText.text = "Selected : EASY";
        Debug.Log("Easy");
    }

    public void SetNormal()
    {
        selectedDifficulty = 1;
        selectedText.text = "Selected : NORMAL";
        Debug.Log("Normal");
    }

    public void SetHard()
    {
        selectedDifficulty = 2;
        selectedText.text = "Selected : HARD";
        Debug.Log("Hard");
    }
}
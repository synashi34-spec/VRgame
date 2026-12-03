using UnityEngine;

public class DifficultyManager : MonoBehaviour
{
    public static int selectedDifficulty = 0;

    public void SetEasy()
    {
        selectedDifficulty = 0;
        Debug.Log("Easy");
    }

    public void SetNormal()
    {
        selectedDifficulty = 1;
        Debug.Log("Normal");
    }

    public void SetHard()
    {
        selectedDifficulty = 2;
        Debug.Log("Hard");
    }
}

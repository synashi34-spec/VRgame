using System.Collections;
using UnityEngine;
using TMPro;

public class QuestNotificationUI : MonoBehaviour
{
    public TextMeshProUGUI notificationText;
    public float displayDuration = 4.0f; // 何秒間表示するか

    private Coroutine hideCoroutine;

    private void Start()
    {
        if (notificationText != null)
        {
            notificationText.text = "";
            notificationText.gameObject.SetActive(false);
        }
    }

    // 外部から呼び出して右上に通知を出す
    public void ShowCompleteMessage(string speakerName, string itemName)
    {
        if (notificationText == null) return;

        notificationText.text = $"{speakerName}：{itemName}達成"; 
        notificationText.gameObject.SetActive(true);

        if (hideCoroutine != null) StopCoroutine(hideCoroutine);
        hideCoroutine = StartCoroutine(HideAfterDelay());
    }

    private IEnumerator HideAfterDelay()
    {
        yield return new WaitForSeconds(displayDuration);
        notificationText.gameObject.SetActive(false);
    }
}
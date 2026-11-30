using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;

public class SpeakerHandoverZone : MonoBehaviour
{
    public enum DeliveryActionType
    {
        ReleaseItem,    // 範囲内でグリップを離して渡す
        PressTrigger    // 範囲内でトリガーボタン（Activate）を押して渡す
    }

    [Header("話者・UI連携（★追加）")]
    public string speakerName = "話者A";         // 画面に表示する話者名
    public string displayItemName = "みかん";     // 画面に表示するアイテム名
    public QuestNotificationUI notificationUI;   // 作成したCanvasのUIスクリプトを紐づけ

    [Header("依頼・アクション設定")]
    public string requiredItemId = "Mikan";
    public DeliveryActionType actionType = DeliveryActionType.ReleaseItem;
    public bool isCompleted = false;

    [Header("演出・フィードバック")]
    public AudioSource speakerAudio;
    public AudioClip readySound;    // 渡せる範囲に入った時の合図音（「ピコン」など）
    public AudioClip thankYouVoice; // 依頼達成時の感謝ボイス

    private GrabbableItem itemInZone = null;

    // みかん（GrabbableItem）が話者のトリガー範囲に入ったとき
    private void OnTriggerEnter(Collider other)
    {
        if (isCompleted) return;

        GrabbableItem item = other.GetComponentInParent<GrabbableItem>();
        if (item != null && item.itemId == requiredItemId)
        {
            itemInZone = item;

            // 「ここなら渡せる！」という合図の音と振動を出す
            if (speakerAudio && readySound) speakerAudio.PlayOneShot(readySound);
            SendHapticsToHolder(item, 0.4f, 0.2f);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        GrabbableItem item = other.GetComponentInParent<GrabbableItem>();
        if (item != null && item == itemInZone)
        {
            itemInZone = null;
        }
    }

    private void Update()
    {
        if (isCompleted || itemInZone == null) return;

        // パターンA：範囲内で手を離した瞬間に達成
        if (actionType == DeliveryActionType.ReleaseItem)
        {
            if (!itemInZone.isHeld)
            {
                CompleteDelivery(itemInZone);
            }
        }
        // パターンB：掴んだままトリガー（Activate）を押した瞬間に達成
        else if (actionType == DeliveryActionType.PressTrigger)
        {
            if (itemInZone.isHeld && IsActivatePressed(itemInZone))
            {
                CompleteDelivery(itemInZone);
            }
        }
    }

    private bool IsActivatePressed(GrabbableItem item)
    {
        var grab = item.GetComponent<XRGrabInteractable>();
        if (grab.firstInteractorSelecting is XRBaseControllerInteractor controllerInteractor)
        {
            // コントローラーのトリガー（Activate）入力が押されているか判定
            if (controllerInteractor.xrController is ActionBasedController actionController)
            {
                return actionController.activateAction.action.WasPressedThisFrame();
            }
        }
        return false;
    }

    private void SendHapticsToHolder(GrabbableItem item, float amplitude, float duration)
    {
        var grab = item.GetComponent<XRGrabInteractable>();
        if (grab.firstInteractorSelecting is XRBaseControllerInteractor controllerInteractor)
        {
            controllerInteractor.xrController.SendHapticImpulse(amplitude, duration);
        }
    }

    private void CompleteDelivery(GrabbableItem item)
    {
        isCompleted = true;

        // みかんを消す
        item.gameObject.SetActive(false);

        if (speakerAudio && thankYouVoice)
        {
            speakerAudio.Stop();
            speakerAudio.PlayOneShot(thankYouVoice);
        }

        // ★追加：右上に「（話者名）：みかん達成」を表示
        if (notificationUI != null)
        {
            notificationUI.ShowCompleteMessage(speakerName, displayItemName);
        }

        Debug.Log($"手渡しアクション完了！{speakerName}：{displayItemName}達成");
    }
}
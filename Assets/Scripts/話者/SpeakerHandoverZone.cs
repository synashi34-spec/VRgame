using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;

public class SpeakerHandoverZone : MonoBehaviour
{
    public enum DeliveryActionType
    {
        ReleaseItem,
        PressTrigger
    }

    [Header("霧・ターゲット連携")]
    public FocusFog2 focusFog;        // FogManage を紐づけ
    public Transform targetItem;      // （※不要なら空でもOKですが、そのまま残して問題ありません）

    [Header("★追加：音声カット連携")]
    public SoundCut soundCut;         // この話者の SoundCut を紐づけ

    [Header("話者・UI連携")]
    public string speakerName = "話者A";
    public string displayItemName = "オレンジ";
    public QuestNotificationUI notificationUI;

    [Header("依頼・アクション設定")]
    public string requiredItemId = "Orange";
    public DeliveryActionType actionType = DeliveryActionType.ReleaseItem;
    public bool isCompleted = false;

    [Header("演出・フィードバック")]
    public AudioSource speakerAudio;
    public AudioClip readySound;
    public AudioClip thankYouVoice;

    private GrabbableItem itemInZone = null;

    private void OnTriggerEnter(Collider other)
    {
        if (isCompleted) return;

        // 該当アイテムが範囲に入ったか判定
        GrabbableItem item = other.GetComponentInParent<GrabbableItem>();
        if (item != null && item.itemId == requiredItemId)
        {
            itemInZone = item;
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

        if (actionType == DeliveryActionType.ReleaseItem)
        {
            if (!itemInZone.isHeld) CompleteDelivery(itemInZone);
        }
        else if (actionType == DeliveryActionType.PressTrigger)
        {
            if (itemInZone.isHeld && IsActivatePressed(itemInZone)) CompleteDelivery(itemInZone);
        }
    }

    private bool IsActivatePressed(GrabbableItem item)
    {
        var grab = item.GetComponent<XRGrabInteractable>();
        if (grab.firstInteractorSelecting is XRBaseControllerInteractor controllerInteractor)
        {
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
        item.gameObject.SetActive(false);

        // ★追加：依頼達成したので話者の途切れ音声（SoundCut）を止める
        if (soundCut != null)
        {
            soundCut.StopVoice();
        }

        // 納品完了したら、持っていたアイテムの霧解除をオフに戻す
        if (focusFog != null)
        {
            focusFog.SetTargetItem(null, false);
        }

        if (speakerAudio && thankYouVoice)
        {
            speakerAudio.Stop();
            speakerAudio.PlayOneShot(thankYouVoice);
        }

        if (notificationUI != null)
        {
            notificationUI.ShowCompleteMessage(speakerName, displayItemName);
        }
    }
}
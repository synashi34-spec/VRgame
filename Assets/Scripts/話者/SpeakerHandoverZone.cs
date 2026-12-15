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

    [Header("���E�^�[�Q�b�g�A�g")]
    public FocusFog2 focusFog;        // FogManage ��R�Â�
    public Transform targetItem;      // �i���s�v�Ȃ��ł�OK�ł����A���̂܂܎c���Ė�肠��܂���j

    [Header("���ǉ��F�����J�b�g�A�g")]
    public SoundCut soundCut;         // ���̘b�҂� SoundCut ��R�Â�

    [Header("�b�ҁEUI�A�g")]
    public string speakerName = "�b��A";
    public string displayItemName = "�I�����W";
    public QuestNotificationUI notificationUI;

    [Header("�˗��E�A�N�V�����ݒ�")]
    public string requiredItemId = "Orange";
    public DeliveryActionType actionType = DeliveryActionType.ReleaseItem;
    public bool isCompleted = false;
    
    [Header("偽物話者の設定")]
    public bool isFakeSpeaker = false;
    public FakeSpeakerAudio fakeSpeakerAudio;

    [Header("偽物話者の連動設定")]
    public GameObject fakeSpeakerObject;
    public FakeSpeakerAudio linkedFakeAudio;

    [Header("演出・フィードバック")]
    public AudioSource speakerAudio;
    public AudioClip readySound;
    public AudioClip thankYouVoice;

    private GrabbableItem itemInZone = null;

    private void OnTriggerEnter(Collider other)
    {
        if (isCompleted) return;

        // �Y���A�C�e�����͈͂ɓ�����������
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
        // 偽物の話者の場合
        if (isFakeSpeaker)
        {
            if (fakeSpeakerAudio != null)
            {
                fakeSpeakerAudio.PlayFakeVoice();
            }

            // 偽物への納品は成立させない
            itemInZone = null;
            return;
        }

        // 本物の話者の場合は通常の納品処理
        isCompleted = true;
        item.gameObject.SetActive(false);
        // 偽物の音声を停止
        if (linkedFakeAudio != null)
        {
        linkedFakeAudio.StopFakeVoice();
        }

        // 偽物の話者を消す
        if (fakeSpeakerObject != null)
        {
        fakeSpeakerObject.SetActive(false);
        }

        // 話者の音声を停止
        if (soundCut != null)
        {
            soundCut.StopVoice();
        }

        // 霧のターゲットを解除
        if (focusFog != null)
        {
            focusFog.SetTargetItem(null, false);
        }

        // お礼の音声を再生
        if (speakerAudio && thankYouVoice)
        {
            speakerAudio.Stop();
            speakerAudio.PlayOneShot(thankYouVoice);
        }

        // 完了メッセージを表示
        if (notificationUI != null)
        {
            notificationUI.ShowCompleteMessage(
                speakerName,
                displayItemName
            );
        }
    }

}
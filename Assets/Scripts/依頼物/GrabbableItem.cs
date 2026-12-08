using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[RequireComponent(typeof(XRGrabInteractable))]
public class GrabbableItem : MonoBehaviour
{
    [Header("アイテム識別ID（Orange / Apple / Watermelon）")]
    public string itemId = "Orange";
    public bool isHeld = false;

    [Header("フィードバック")]
    public AudioSource itemAudio;
    public AudioClip grabSound;
    public AudioClip releaseSound;

    private XRGrabInteractable grabInteractable;

    private void Awake()
    {
        grabInteractable = GetComponent<XRGrabInteractable>();
    }

    private void OnEnable()
    {
        grabInteractable.selectEntered.AddListener(OnGrab);
        grabInteractable.selectExited.AddListener(OnRelease);
    }

    private void OnDisable()
    {
        grabInteractable.selectEntered.RemoveListener(OnGrab);
        grabInteractable.selectExited.RemoveListener(OnRelease);
    }

    private void OnGrab(SelectEnterEventArgs args)
    {
        isHeld = true;
        if (itemAudio && grabSound) itemAudio.PlayOneShot(grabSound);

        // ★ここにあった「掴んだら霧を晴らす処理」を削除しました

        if (args.interactorObject is XRBaseControllerInteractor controllerInteractor)
        {
            controllerInteractor.xrController.SendHapticImpulse(0.5f, 0.15f);
        }
    }

    private void OnRelease(SelectExitEventArgs args)
    {
        isHeld = false;
        if (itemAudio && releaseSound) itemAudio.PlayOneShot(releaseSound);
    }
}

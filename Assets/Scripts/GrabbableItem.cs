using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[RequireComponent(typeof(XRGrabInteractable))]
public class GrabbableItem : MonoBehaviour
{
    public string itemId = "Mikan";
    public bool isHeld = false;

    [Header("霧スクリプト連携")]
    public FocusFog2 focusFog; // ← ここが Inspector に空欄として表示されます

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

        // みかんを掴んだら霧を晴らす
        if (focusFog != null)
        {
            focusFog.SetTargetItem(this.transform, true);
        }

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

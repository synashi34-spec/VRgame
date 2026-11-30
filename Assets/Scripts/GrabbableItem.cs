using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[RequireComponent(typeof(XRGrabInteractable))]
public class GrabbableItem : MonoBehaviour
{
    public string itemId = "Mikan";
    public bool isHeld = false; // 現在手で掴まれているか

    [Header("フィードバック")]
    public AudioSource itemAudio;
    public AudioClip grabSound;    // 掴んだ時の音（「ギュッ」など）
    public AudioClip releaseSound; // 離した時の音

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

        // 掴んだ側のコントローラーを振動させる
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

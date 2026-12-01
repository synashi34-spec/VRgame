using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;

// デスクトップ（ヘッドセット未接続）のときに、マウスでオブジェクトをつかむ・離す。
// ・左クリック：狙っているオブジェクトをつかむ。もう一度左クリックで離す
// ・狙い：DesktopMouseLook の視点操作中（カーソルが消えている間）は画面中央、それ以外はマウスカーソルの位置
// ・つかんだ物はカメラの少し前に持つ
// XR Interaction Toolkit の「つかむ」処理（XRGrabInteractable の selectEntered / selectExited）をそのまま使うので、
// GrabbableItem や SpeakerHandoverZone（手を離して渡す納品）も VR と同じように動く。
// ・ヘッドセットや XR Device Simulator が動いているときは何もしない（持っている物があれば離す）
// シーンに置かなくても、ゲーム開始時にカメラの子として自動で追加される。
public class DesktopGrabInteractor : XRBaseInteractor
{
    [Header("デスクトップでつかむ（ヘッドセット未接続時）")]
    public float reach = 3f;                                   // つかめる距離（m）
    public Vector3 holdOffset = new Vector3(0f, -0.15f, 0.5f); // 持つ位置（カメラから見た位置、m）
    public bool showCrosshair = true;                          // 視点操作中に画面中央の照準を表示する

    Camera m_Camera;
    IXRSelectInteractable m_AimTarget;
    readonly List<IXRSelectInteractable> m_ToRelease = new List<IXRSelectInteractable>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Attach();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Attach();
    }

    static void Attach()
    {
        var origin = Object.FindObjectOfType<XROrigin>();
        Camera cam = origin != null && origin.Camera != null ? origin.Camera : Camera.main;
        if (cam == null || cam.GetComponentInChildren<DesktopGrabInteractor>(true) != null)
            return;

        var go = new GameObject("Desktop Grab Interactor");
        go.transform.SetParent(cam.transform, false);
        go.AddComponent<DesktopGrabInteractor>().m_Camera = cam;
    }

    protected override void Awake()
    {
        base.Awake();
        // どのインタラクションレイヤーの物でもつかめるようにする
        interactionLayers = -1;
    }

    void Update()
    {
        // ヘッドセットが動いているときは何もしない
        if (DesktopMouseLook.UsingVrInput)
        {
            ReleaseAll();
            m_AimTarget = null;
            return;
        }

        if (m_Camera == null)
            m_Camera = GetComponentInParent<Camera>();
        if (m_Camera == null || interactionManager == null)
            return;

        transform.localPosition = holdOffset;
        transform.localRotation = Quaternion.identity;

        m_AimTarget = hasSelection ? null : FindAimTarget();

        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
            return;

        if (hasSelection)
            ReleaseAll();
        else if (m_AimTarget != null)
            interactionManager.SelectEnter(this, m_AimTarget);
    }

    IXRSelectInteractable FindAimTarget()
    {
        Ray ray;
        var mouse = Mouse.current;
        if (Cursor.lockState == CursorLockMode.Locked || mouse == null)
            ray = m_Camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        else
            ray = m_Camera.ScreenPointToRay(mouse.position.ReadValue());

        if (!Physics.Raycast(ray, out RaycastHit hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return null;

        if (interactionManager.TryGetInteractableForCollider(hit.collider, out IXRInteractable interactable) &&
            interactable is IXRSelectInteractable selectable &&
            !selectable.isSelected &&
            selectable.IsSelectableBy(this))
            return selectable;

        return null;
    }

    void ReleaseAll()
    {
        if (!hasSelection || interactionManager == null)
            return;

        m_ToRelease.Clear();
        m_ToRelease.AddRange(interactablesSelected);
        foreach (var interactable in m_ToRelease)
            interactionManager.SelectExit(this, interactable);
    }

    void OnGUI()
    {
        // 視点操作中（カーソルが消えている間）だけ、画面中央に照準を出す。つかめる物を狙うと緑になる
        if (!showCrosshair || DesktopMouseLook.UsingVrInput || Cursor.lockState != CursorLockMode.Locked)
            return;

        const float size = 6f;
        var rect = new Rect((Screen.width - size) * 0.5f, (Screen.height - size) * 0.5f, size, size);
        var previous = GUI.color;
        GUI.color = m_AimTarget != null ? Color.green : new Color(1f, 1f, 1f, 0.8f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}

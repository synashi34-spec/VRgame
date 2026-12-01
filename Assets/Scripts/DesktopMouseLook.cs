using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

// デスクトップ（ヘッドセット未接続）のときに、マウスやキーで視点を動かす。
// ・右クリックで視点操作の開始／終了を切り替える（Esc でも終了）。操作中はカーソルが消え、マウスの動きで視点が動く
// ・R / F キーで上／下を向く（左右は EditorKeyMove の Q / E）
//   ノート PC のタッチパッドはキーを押している間は反応しないことがあるので、移動しながら見回すときはキーを使う
// ・左右の向きは XR Origin ごと回す。上下の向きは Camera Offset を傾ける
// ・ヘッドセットが動いているときは何もしない
// シーンに置かなくても、ゲーム開始時に XR Origin へ自動で追加される。
public class DesktopMouseLook : MonoBehaviour
{
    [Header("マウスやキーで視点を動かす（デスクトップ用）")]
    public float sensitivity = 0.15f;   // マウス 1ピクセルあたりの回転量（度）
    public float keyPitchSpeed = 90f;   // R / F キーで上下を向く速さ（度/秒）
    public float maxPitch = 80f;        // 上下を向ける最大角度（度）
    public bool invertY = false;        // マウスの上下を反転する

    XROrigin m_Origin;
    Transform m_PitchTarget;
    Quaternion m_PitchBase;
    float m_Pitch;
    bool m_Looking;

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
        if (origin != null && origin.GetComponent<DesktopMouseLook>() == null)
            origin.gameObject.AddComponent<DesktopMouseLook>();
    }

    void Start()
    {
        m_Origin = GetComponent<XROrigin>();
        m_PitchTarget = m_Origin != null && m_Origin.CameraFloorOffsetObject != null
            ? m_Origin.CameraFloorOffsetObject.transform
            : null;
        if (m_PitchTarget != null)
            m_PitchBase = m_PitchTarget.localRotation;
    }

    void Update()
    {
        // ヘッドセットが動いているときは何もしない（傾けていた分は戻す）
        if (XRSettings.isDeviceActive)
        {
            if (m_Pitch != 0f)
                ResetPitch();
            SetLooking(false);
            return;
        }

        // キーで上下を向く（マウスの視点操作中でなくても使える）
        var kb = Keyboard.current;
        if (kb != null)
        {
            float keyPitch = 0f;
            if (kb.rKey.isPressed) keyPitch -= 1f;
            if (kb.fKey.isPressed) keyPitch += 1f;
            if (keyPitch != 0f)
                AddPitch(keyPitch * keyPitchSpeed * Time.deltaTime);

            if (m_Looking && kb.escapeKey.wasPressedThisFrame)
                SetLooking(false);
        }

        var mouse = Mouse.current;
        if (mouse == null)
            return;

        // 右クリックで視点操作の開始／終了を切り替える
        if (mouse.rightButton.wasPressedThisFrame)
            SetLooking(!m_Looking);

        if (!m_Looking)
            return;

        Vector2 delta = mouse.delta.ReadValue() * sensitivity;

        // 左右：XR Origin ごと、カメラの位置を軸に回す（立ち位置がずれないように）
        if (delta.x != 0f)
        {
            Vector3 pivot = m_Origin != null && m_Origin.Camera != null
                ? m_Origin.Camera.transform.position
                : transform.position;
            transform.RotateAround(pivot, Vector3.up, delta.x);
        }

        // 上下：Camera Offset を傾ける
        if (delta.y != 0f)
            AddPitch(invertY ? delta.y : -delta.y);
    }

    void AddPitch(float degrees)
    {
        if (m_PitchTarget == null)
            return;

        m_Pitch = Mathf.Clamp(m_Pitch + degrees, -maxPitch, maxPitch);
        m_PitchTarget.localRotation = m_PitchBase * Quaternion.Euler(m_Pitch, 0f, 0f);
    }

    void SetLooking(bool looking)
    {
        if (m_Looking == looking)
            return;

        m_Looking = looking;
        Cursor.lockState = looking ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !looking;
    }

    void ResetPitch()
    {
        m_Pitch = 0f;
        if (m_PitchTarget != null)
            m_PitchTarget.localRotation = m_PitchBase;
    }

    void OnDisable()
    {
        SetLooking(false);
    }
}

using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// デスクトップ（ヘッドセット未接続）のときに、マウスやキーで視点を動かす。
// ・右クリックで視点操作の開始／終了を切り替える（Esc でも終了）。操作中はカーソルが消え、マウスの動きで視点が動く
// ・R / F キーで上／下を向く（左右は EditorKeyMove の Q / E）
//   ノート PC のタッチパッドはキーを押している間は反応しないことがあるので、移動しながら見回すときはキーを使う
// ・左右の向きは XR Origin ごと回す。上下の向きは Camera Offset を傾ける
// ・ヘッドセットが動いているとき、XR Device Simulator を使っているときは何もしない
//   （シミュレーター使用中は、操作がぶつからないよう EditorKeyMove も止める。
//    また、マウスがウィンドウの外に出ないようカーソルをロックする。Esc で外し、Game ビューのクリックで戻す）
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

    // ヘッドセットか XR Device Simulator で VR の入力が来ているか（デスクトップ用の操作を止める判定）
    public static bool UsingVrInput =>
        XRSettings.isDeviceActive ||
        (XRDeviceSimulator.instance != null && XRDeviceSimulator.instance.isActiveAndEnabled);

    bool m_KeyMoveDisabled;
    readonly System.Collections.Generic.List<EditorKeyMove> m_DisabledKeyMoves = new System.Collections.Generic.List<EditorKeyMove>();
    bool m_SimCursorLocked;
    bool m_SimCursorReleased;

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
        // ヘッドセットかシミュレーターが動いているときは何もしない（傾けていた分は戻す）
        if (UsingVrInput)
        {
            if (m_Pitch != 0f)
                ResetPitch();
            SetLooking(false);
            DisableKeyMoveForSimulator();
            KeepCursorLockedForSimulator();
            return;
        }

        // シミュレーターから戻ったら、止めていた EditorKeyMove を有効に戻す
        RestoreKeyMoveAfterSimulator();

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

    // シミュレーター使用中は、マウスがウィンドウの外に出ないようにカーソルをロックしておく。
    // Esc（またはシミュレーターの \ キー）で外れたら、Game ビューをクリックするまでロックしない
    void KeepCursorLockedForSimulator()
    {
        if (XRSettings.isDeviceActive)
            return;

        // 自分でロックしたのに外れている＝Esc などで外された
        if (m_SimCursorLocked && Cursor.lockState != CursorLockMode.Locked)
        {
            m_SimCursorLocked = false;
            m_SimCursorReleased = true;
        }

        if (m_SimCursorReleased)
        {
            var mouse = Mouse.current;
            bool clicked = mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
            if (!clicked)
                return;
            m_SimCursorReleased = false;
        }

        if (!m_SimCursorLocked && Application.isFocused)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            m_SimCursorLocked = true;
        }
    }

    // シミュレーターも WASD などを使うので、使用中は EditorKeyMove を止める（実行中だけ。ファイルは変更しない）
    void DisableKeyMoveForSimulator()
    {
        if (m_KeyMoveDisabled || XRSettings.isDeviceActive)
            return;

        m_DisabledKeyMoves.Clear();
        foreach (var keyMove in FindObjectsOfType<EditorKeyMove>())
        {
            keyMove.enabled = false;
            m_DisabledKeyMoves.Add(keyMove);
        }
        m_KeyMoveDisabled = true;
    }

    void RestoreKeyMoveAfterSimulator()
    {
        if (!m_KeyMoveDisabled)
            return;

        foreach (var keyMove in m_DisabledKeyMoves)
        {
            if (keyMove != null)
                keyMove.enabled = true;
        }
        m_DisabledKeyMoves.Clear();
        m_KeyMoveDisabled = false;
        m_SimCursorLocked = false;
        m_SimCursorReleased = false;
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

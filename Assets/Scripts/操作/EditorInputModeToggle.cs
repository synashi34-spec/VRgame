#if UNITY_EDITOR
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// エディタで Play 中に、F8 キーで「VR 操作モード」と「デスクトップ操作モード」を切り替える。
// ・VR 操作モード：XR Device Simulator を出す（キーボードとマウスでヘッドセットと左右のコントローラーを操作）
// ・デスクトップ操作モード：シミュレーターを消す（WASD 移動、右クリックで視点、左クリックでつかむ）
// 切り替えたときは、画面にモード名を少しの間表示する。Play 開始時には、F8 で切り替えられることを Console に出す。
// 実機のヘッドセットがつながっているときは何もしない。エディタ専用で、ビルドには含まれない。
// シーンに置かなくても、Play 開始時に自動で動く。
public class EditorInputModeToggle : MonoBehaviour
{
    const string k_SimulatorPrefabGuid = "18ddb545287c546e19cc77dc9fbb2189"; // XR Device Simulator.prefab
    const float k_MessageTime = 2f;

    static EditorInputModeToggle s_Instance;

    GameObject m_SpawnedSimulator;
    string m_Message;
    float m_MessageUntil;

    // デスクトップに戻ったときに元に戻すための、Camera Offset とカメラの初期状態
    Transform m_CameraOffset;
    Transform m_Camera;
    Vector3 m_OffsetPosition;
    Quaternion m_OffsetRotation;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (s_Instance != null)
            return;

        var go = new GameObject("Editor Input Mode Toggle") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        s_Instance = go.AddComponent<EditorInputModeToggle>();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        s_Instance.CaptureRig();

        string current = SimulatorActive ? "VR 操作モード" : "デスクトップ操作モード";
        Debug.Log($"[操作モード] F8 キーで「VR 操作モード（XR Device Simulator）」と「デスクトップ操作モード」を切り替えられます。今は {current} です。");
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (s_Instance != null)
            s_Instance.CaptureRig();
    }

    void CaptureRig()
    {
        var origin = FindObjectOfType<XROrigin>();
        if (origin == null)
            return;

        m_CameraOffset = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : null;
        m_Camera = origin.Camera != null ? origin.Camera.transform : null;
        if (m_CameraOffset != null)
        {
            m_OffsetPosition = m_CameraOffset.localPosition;
            m_OffsetRotation = m_CameraOffset.localRotation;
        }
    }

    void OnDestroy()
    {
        if (s_Instance == this)
            s_Instance = null;
    }

    static bool SimulatorActive =>
        XRDeviceSimulator.instance != null && XRDeviceSimulator.instance.isActiveAndEnabled;

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || !kb.f8Key.wasPressedThisFrame || XRSettings.isDeviceActive)
            return;

        if (SimulatorActive)
            SwitchToDesktop();
        else
            SwitchToVr();
    }

    void SwitchToVr()
    {
        var path = AssetDatabase.GUIDToAssetPath(k_SimulatorPrefabGuid);
        var prefab = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            ShowMessage("XR Device Simulator が見つかりません");
            return;
        }

        m_SpawnedSimulator = Instantiate(prefab);
        m_SpawnedSimulator.name = prefab.name;
        ShowMessage("VR 操作モード（F8 でデスクトップに戻る）");
    }

    void SwitchToDesktop()
    {
        // 自分で出したものに限らず、今動いているシミュレーターを消す
        var simulator = XRDeviceSimulator.instance != null ? XRDeviceSimulator.instance.gameObject : m_SpawnedSimulator;
        if (simulator != null)
            Destroy(simulator);
        m_SpawnedSimulator = null;

        // シミュレーターや右スティックで動いた頭の位置・向き、傾けた視点を元に戻す
        if (m_CameraOffset != null)
        {
            m_CameraOffset.localPosition = m_OffsetPosition;
            m_CameraOffset.localRotation = m_OffsetRotation;
        }
        if (m_Camera != null)
        {
            m_Camera.localPosition = Vector3.zero;
            m_Camera.localRotation = Quaternion.identity;
        }
        foreach (var turnMode in FindObjectsOfType<RightStickTurnMode>(true))
            turnMode.ResetPitch();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ShowMessage("デスクトップ操作モード（F8 で VR に切り替え）");
    }

    void ShowMessage(string message)
    {
        m_Message = message;
        m_MessageUntil = Time.unscaledTime + k_MessageTime;
    }

    void OnGUI()
    {
        if (string.IsNullOrEmpty(m_Message) || Time.unscaledTime > m_MessageUntil)
            return;

        var style = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        var size = style.CalcSize(new GUIContent(m_Message)) + new Vector2(24f, 12f);
        var rect = new Rect((Screen.width - size.x) * 0.5f, 40f, size.x, size.y);
        GUI.Box(rect, m_Message, style);
    }
}
#endif

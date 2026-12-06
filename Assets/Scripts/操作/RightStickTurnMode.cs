using System.Reflection;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

// VR の右スティックの動きを切り替える。
// ・普段（押し込んでいない）：左右に倒すと、なめらかに回転する。テレポートや 180° 振り向きはしない
//   前に倒すと上を向き、後ろに倒すと下を向く（頭の位置を軸に、プレイヤーの周りの世界ごと傾ける）
// ・右スティックを押し込みながら倒す：XRI サンプルの初期設定の動き
//     前に倒して離す＝テレポート / 左右＝45° 回転 / 後ろ＝180° 振り向き
//   （押し込んでから倒す。テレポート中に押し込みを離しても、テレポートは最後まで行う）
// XR Origin のプレハブやシーン、XRI サンプルのファイルは変更せず、実行中に切り替える。
// シーンに置かなくても、ゲーム開始時に右手の ActionBasedControllerManager へ自動で追加される。
[RequireComponent(typeof(ActionBasedControllerManager))]
public class RightStickTurnMode : MonoBehaviour
{
    [Header("右スティック前後で視点を上下に向ける")]
    public float pitchSpeed = 60f;   // 上下を向く速さ（度/秒）
    public float maxPitch = 60f;     // 上下を向ける最大角度（度）
    public float deadZone = 0.2f;    // これより小さい倒し方は無視する

    ActionBasedControllerManager m_Manager;
    XROrigin m_Origin;
    InputAction m_Stick;
    float m_Pitch;
    InputActionReference m_TeleportModeActivate;
    InputActionReference m_TeleportModeCancel;
    XRRayInteractor m_TeleportInteractor;
    InputAction m_StickClick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachToRightHand();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachToRightHand();
    }

    static void AttachToRightHand()
    {
        foreach (var manager in Resources.FindObjectsOfTypeAll<ActionBasedControllerManager>())
        {
            // シーン上の物だけ（プレハブのアセットは除く）
            if (!manager.gameObject.scene.IsValid())
                continue;
            if (!IsRightHand(manager) || manager.GetComponent<RightStickTurnMode>() != null)
                continue;
            manager.gameObject.AddComponent<RightStickTurnMode>();
        }
    }

    // 名前に Right が付いていれば右手。名前で判断できないときは、右手の初期設定（なめらか移動オフ）で判断する
    static bool IsRightHand(ActionBasedControllerManager manager)
    {
        string name = manager.gameObject.name;
        if (name.Contains("Right"))
            return true;
        if (name.Contains("Left"))
            return false;
        return !manager.smoothMotionEnabled;
    }

    void Awake()
    {
        m_Manager = GetComponent<ActionBasedControllerManager>();

        // サンプルのクラスでは非公開のフィールドなので、リフレクションで参照する
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(ActionBasedControllerManager);
        m_TeleportModeActivate = type.GetField("m_TeleportModeActivate", flags)?.GetValue(m_Manager) as InputActionReference;
        m_TeleportModeCancel = type.GetField("m_TeleportModeCancel", flags)?.GetValue(m_Manager) as InputActionReference;
        m_TeleportInteractor = type.GetField("m_TeleportInteractor", flags)?.GetValue(m_Manager) as XRRayInteractor;

        // 右スティックの押し込み（Quest のコントローラーやシミュレーターなど、XR コントローラー共通）
        m_StickClick = new InputAction("Right Stick Click", InputActionType.Button);
        // 環境ごとに部品名が違うので、いくつかの書き方で指定する（当てはまらないものは無視される）
        m_StickClick.AddBinding("<XRController>{RightHand}/{Primary2DAxisClick}");
        m_StickClick.AddBinding("<XRController>{RightHand}/thumbstickClicked");
        m_StickClick.AddBinding("<XRController>{RightHand}/primary2DAxisClick");

        // 右スティックの倒し具合
        m_Stick = new InputAction("Right Stick", InputActionType.Value, expectedControlType: "Vector2");
        m_Stick.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
        m_Stick.AddBinding("<XRController>{RightHand}/thumbstick");
        m_Stick.AddBinding("<XRController>{RightHand}/primary2DAxis");

        m_Origin = GetComponentInParent<XROrigin>();
        if (m_Origin == null)
            m_Origin = FindObjectOfType<XROrigin>();
    }

    void OnEnable()
    {
        m_StickClick.Enable();
        m_Stick.Enable();
    }

    void OnDisable()
    {
        m_StickClick.Disable();
        m_Stick.Disable();
    }

    void OnDestroy()
    {
        m_StickClick.Dispose();
        m_Stick.Dispose();
    }

    // 傾けた角度の記録を 0 に戻す（Camera Offset の向きは呼び出し側で戻す）
    public void ResetPitch()
    {
        m_Pitch = 0f;
    }

    // 頭の位置を軸に、Camera Offset（プレイヤーの周りの世界）を視線の左右方向の軸で傾ける
    void UpdatePitch()
    {
        if (m_Origin == null || m_Origin.Camera == null || m_Origin.CameraFloorOffsetObject == null)
            return;

        float y = m_Stick.ReadValue<Vector2>().y;
        if (Mathf.Abs(y) < deadZone)
            return;

        float delta = -y * pitchSpeed * Time.deltaTime; // 前に倒す（+y）と上を向く
        float next = Mathf.Clamp(m_Pitch + delta, -maxPitch, maxPitch);
        delta = next - m_Pitch;
        if (Mathf.Approximately(delta, 0f))
            return;
        m_Pitch = next;

        Transform head = m_Origin.Camera.transform;
        Vector3 axis = Vector3.ProjectOnPlane(head.right, m_Origin.transform.up);
        if (axis.sqrMagnitude < 1e-4f)
            return;
        m_Origin.CameraFloorOffsetObject.transform.RotateAround(head.position, axis.normalized, delta);
    }

    void Update()
    {
        if (m_Manager == null)
            return;

        bool clicked = m_StickClick.IsPressed();
        bool teleporting = m_TeleportInteractor != null && m_TeleportInteractor.gameObject.activeSelf;
        bool defaultMode = clicked || teleporting;

        if (defaultMode)
        {
            // 初期設定の動き：45° 回転・180° 振り向き・テレポート
            if (m_Manager.smoothTurnEnabled)
                m_Manager.smoothTurnEnabled = false; // テレポートの入力もここで有効に戻る
            SetEnabled(m_TeleportModeActivate, !m_Manager.smoothMotionEnabled);
            SetEnabled(m_TeleportModeCancel, !m_Manager.smoothMotionEnabled);
        }
        else
        {
            // 普段：なめらか回転だけ
            if (!m_Manager.smoothTurnEnabled)
                m_Manager.smoothTurnEnabled = true;
            SetEnabled(m_TeleportModeActivate, false);
            SetEnabled(m_TeleportModeCancel, false);
            UpdatePitch();
        }
    }

    static void SetEnabled(InputActionReference reference, bool enabled)
    {
        var action = reference != null ? reference.action : null;
        if (action == null || action.enabled == enabled)
            return;

        if (enabled)
            action.Enable();
        else
            action.Disable();
    }
}

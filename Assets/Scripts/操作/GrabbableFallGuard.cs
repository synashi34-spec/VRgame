using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

// つかめる物（XRGrabInteractable）が床の下に落ちてしまったら、元の位置に戻す。
// ・ゲーム開始時の位置・向きを覚えておき、そこから resetDepth（m）以上下に落ちたら戻す
// ・手に持っている間は戻さない（離したあとに落ちたら戻す）
// シーンに置かなくても、ゲーム開始時に XRGrabInteractable の付いた物すべてに自動で追加される。
[DisallowMultipleComponent]
public class GrabbableFallGuard : MonoBehaviour
{
    [Header("床下に落ちたら元の位置に戻す")]
    public float resetDepth = 3f;   // 開始位置からこれだけ下に落ちたら戻す（m）

    XRGrabInteractable m_Grab;
    Rigidbody m_Rigidbody;
    Vector3 m_StartPosition;
    Quaternion m_StartRotation;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachAll();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachAll();
    }

    static void AttachAll()
    {
        foreach (var grab in Object.FindObjectsOfType<XRGrabInteractable>())
        {
            if (grab.GetComponent<GrabbableFallGuard>() == null)
                grab.gameObject.AddComponent<GrabbableFallGuard>();
        }
    }

    void Awake()
    {
        m_Grab = GetComponent<XRGrabInteractable>();
        m_Rigidbody = GetComponent<Rigidbody>();
        m_StartPosition = transform.position;
        m_StartRotation = transform.rotation;
    }

    void Update()
    {
        if (m_Grab != null && m_Grab.isSelected)
            return;

        if (transform.position.y < m_StartPosition.y - resetDepth)
            ResetToStart();
    }

    void ResetToStart()
    {
        if (m_Rigidbody != null)
        {
            if (!m_Rigidbody.isKinematic)
            {
                m_Rigidbody.velocity = Vector3.zero;
                m_Rigidbody.angularVelocity = Vector3.zero;
            }
            m_Rigidbody.position = m_StartPosition;
            m_Rigidbody.rotation = m_StartRotation;
        }
        transform.SetPositionAndRotation(m_StartPosition, m_StartRotation);
    }
}

using UnityEngine;

public class FocusFog2 : MonoBehaviour
{
    [Header("プレイヤー設定")]
    public Transform playerTransform; // XR Origin の Main Camera を指定

    [Header("霧の見た目・範囲")]
    public Color fogColor = new Color(0.6f, 0.65f, 0.7f);
    public float smoothTime = 0.8f;

    [Header("依頼物ビーコン（Orange / Apple / Watermelon を登録）")]
    public Transform[] beaconItems = new Transform[3];
    public bool enableItemBeacons = true; // 常に依頼物の周囲だけうっすら晴らす

    [Header("背景設定")]
    public Camera targetCamera;

    private Vector3 currentSpeakerPos;
    private float currentSpeakerWeight;
    private float weightVelocity;

    private static readonly int PlayerPosID = Shader.PropertyToID("_PlayerPos");
    private static readonly int SpeakerPosID = Shader.PropertyToID("_SpeakerPos");
    private static readonly int ItemPos0ID = Shader.PropertyToID("_ItemPos0");
    private static readonly int ItemPos1ID = Shader.PropertyToID("_ItemPos1");
    private static readonly int ItemPos2ID = Shader.PropertyToID("_ItemPos2");

    void Start()
    {
        RenderSettings.fog = false;

        if (targetCamera == null) targetCamera = Camera.main;
        if (playerTransform == null && targetCamera != null)
        {
            playerTransform = targetCamera.transform;
        }

        if (targetCamera != null)
        {
            targetCamera.clearFlags = CameraClearFlags.SolidColor;
            targetCamera.backgroundColor = fogColor;
        }
    }

    SoundCut GetNearestSpeaker(out float bestFocus)
    {
        bestFocus = 0f;
        SoundCut nearest = null;

        for (int i = 0; i < SoundCut.All.Count; i++)
        {
            SoundCut s = SoundCut.All[i];
            if (s == null || s.player == null) continue;

            float d = Vector3.Distance(s.player.position, s.transform.position);
            float f = Mathf.InverseLerp(s.farDistance, s.nearDistance, d);
            if (f > bestFocus)
            {
                bestFocus = f;
                nearest = s;
            }
        }
        return nearest;
    }

    void Update()
    {
        if (playerTransform == null) return;

        // 1. 最も近い話者の判定
        float targetFocus;
        SoundCut nearestSpeaker = GetNearestSpeaker(out targetFocus);

        if (nearestSpeaker != null && targetFocus > 0.01f)
        {
            currentSpeakerPos = nearestSpeaker.transform.position;
        }

        currentSpeakerWeight = Mathf.SmoothDamp(currentSpeakerWeight, targetFocus, ref weightVelocity, smoothTime);

        // 2. 依頼物3つの座標送信（非表示＝納品済みのものは自動でオフになる）
        Shader.SetGlobalVector(ItemPos0ID, GetItemVector(0));
        Shader.SetGlobalVector(ItemPos1ID, GetItemVector(1));
        Shader.SetGlobalVector(ItemPos2ID, GetItemVector(2));

        // 3. プレイヤーと話者の座標送信
        Shader.SetGlobalVector(PlayerPosID, new Vector4(playerTransform.position.x, playerTransform.position.y, playerTransform.position.z, 1f));
        Shader.SetGlobalVector(SpeakerPosID, new Vector4(currentSpeakerPos.x, currentSpeakerPos.y, currentSpeakerPos.z, currentSpeakerWeight));
    }

    private Vector4 GetItemVector(int index)
    {
        if (!enableItemBeacons || beaconItems == null || index >= beaconItems.Length)
            return Vector4.zero;

        Transform item = beaconItems[index];
        // 存在していて、かつアクティブ（まだ納品されて消えていない）場合のみ有効
        if (item != null && item.gameObject.activeInHierarchy)
        {
            return new Vector4(item.position.x, item.position.y, item.position.z, 1f);
        }
        return Vector4.zero;
    }

    // 既存スクリプト（SpeakerHandoverZone等）から呼ばれてもエラーにならないよう残しておく
    public void SetTargetItem(Transform item, bool isActive)
    {
        // ビーコン方式では自動追従するため何もしない
    }
}
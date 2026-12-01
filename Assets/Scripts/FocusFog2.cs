using UnityEngine;

public class FocusFog2 : MonoBehaviour
{
    [Header("プレイヤー設定")]
    public Transform playerTransform; // XR Origin の Main Camera を指定

    [Header("霧の見た目・範囲")]
    public Color fogColor = new Color(0.6f, 0.65f, 0.7f);
    public float smoothTime = 0.3f;

    [Header("依頼物（みかん等）の追跡")]
    public Transform activeTargetItem;    // 現在の依頼対象アイテム（なければ空）
    public bool showItemFogClear = false; // 依頼受注中〜納品まで true にする

    [Header("背景設定")]
    public Camera targetCamera;

    private Vector3 currentSpeakerPos;
    private float currentSpeakerWeight;
    private float weightVelocity;

    // シェーダープロパティIDのキャッシュ（Quest 1 最適化）
    private static readonly int PlayerPosID = Shader.PropertyToID("_PlayerPos");
    private static readonly int SpeakerPosID = Shader.PropertyToID("_SpeakerPos");
    private static readonly int ItemPosID = Shader.PropertyToID("_ItemPos");

    void Start()
    {
        // シーン全体の均一フォグは無効化する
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

    // 一番近い話者と、その接近度（0〜1）を取得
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

        // 近づいたときだけスムーズに霧を晴らす（w成分を1に近づける）
        currentSpeakerWeight = Mathf.SmoothDamp(currentSpeakerWeight, targetFocus, ref weightVelocity, smoothTime);

        // 2. 依頼物の判定（依頼受注中〜納品完了まで霧を晴らす）
        float itemWeight = (showItemFogClear && activeTargetItem != null) ? 1.0f : 0.0f;
        Vector3 itemPos = (activeTargetItem != null) ? activeTargetItem.position : Vector3.zero;

        // 3. シェーダーへ一括送信
        Shader.SetGlobalVector(PlayerPosID, new Vector4(playerTransform.position.x, playerTransform.position.y, playerTransform.position.z, 1f));
        Shader.SetGlobalVector(SpeakerPosID, new Vector4(currentSpeakerPos.x, currentSpeakerPos.y, currentSpeakerPos.z, currentSpeakerWeight));
        Shader.SetGlobalVector(ItemPosID, new Vector4(itemPos.x, itemPos.y, itemPos.z, itemWeight));
    }

    // 外部（依頼受注時や納品完了時）から呼び出す用メソッド
    public void SetTargetItem(Transform item, bool isActive)
    {
        activeTargetItem = item;
        showItemFogClear = isActive;
    }
}
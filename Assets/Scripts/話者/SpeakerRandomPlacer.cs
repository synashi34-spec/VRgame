using System;
using UnityEngine;

public class SpeakerRandomPlacer : MonoBehaviour
{
    [Header("基準")]
    public Transform origin;              // XR Origin (XR Rig)：出発点と最初の向き

    [Header("距離（メートル）")]
    public float minDistance = 4f;        // 出発点より近くには出さない
    public float maxDistance = 10f;

    [Header("向き")]
    public float angleJitter = 25f;       // 各人物の角度の揺らぎ（±度）
    public float avoidForwardAngle = 30f; // 最初の正面 ±この角度には置かない

    [Header("床の範囲（任意）")]
    public Renderer floorRenderer;        // Plane（入れると床の外を避ける）
    public float floorMargin = 0.5f;

    [Header("乱数")]
    public bool useFixedSeed = false;     // 同じ配置を再現したいときにオン
    public int fixedSeed = 1;

    [Header("デバッグ（読み取り用）")]
    public int usedSeed;

    void Start()
    {
        if (origin == null)
        {
            Debug.LogError("SpeakerRandomPlacer: Origin が未設定です。");
            return;
        }

        int n = SoundCut.All.Count;
        if (n == 0)
        {
            Debug.LogWarning("SpeakerRandomPlacer: Sound Cut が付いた人物が見つかりません。");
            return;
        }

        SoundCut[] speakers = SoundCut.All.ToArray();
        Array.Sort(speakers, (a, b) => string.CompareOrdinal(a.name, b.name));

        usedSeed = useFixedSeed ? fixedSeed : Environment.TickCount;
        System.Random rng = new System.Random(usedSeed);

        Vector3[] positions = new Vector3[n];

        bool ok = false;
        for (int attempt = 0; attempt < 100 && !ok; attempt++)
        {
            ok = TryGenerate(rng, true, speakers, positions);
        }

        if (!ok)
        {
            Debug.LogWarning("SpeakerRandomPlacer: 条件を満たす配置が見つかりませんでした。" +
                "床の広さ、最小/最大距離、正面を避ける角度を見直してください。" +
                "条件をゆるめた配置を使います。");
            TryGenerate(rng, false, speakers, positions);
        }

        for (int k = 0; k < n; k++)
        {
            speakers[k].transform.position = positions[k];

            float dist = Vector3.Distance(origin.position, positions[k]);
            Debug.Log("SpeakerRandomPlacer: " + speakers[k].name +
                " 距離=" + dist.ToString("F1") + "m, seed=" + usedSeed);
        }
    }

    // strict = true のとき、正面と床の範囲の条件を確認する
    bool TryGenerate(System.Random rng, bool strict, SoundCut[] speakers, Vector3[] positions)
    {
        int n = speakers.Length;
        float sector = 360f / n;
        float jitter = Mathf.Min(angleJitter, sector * 0.5f);
        float forwardYaw = origin.eulerAngles.y;
        Vector3 center = origin.position;

        float baseOffset = Range(rng, 0f, sector);

        for (int k = 0; k < n; k++)
        {
            float yaw = forwardYaw + baseOffset + sector * k + Range(rng, -jitter, jitter);

            if (strict && Mathf.Abs(Mathf.DeltaAngle(yaw, forwardYaw)) < avoidForwardAngle)
                return false;

            float r = Range(rng, minDistance, maxDistance);
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

            Vector3 p = center + dir * r;
            p.y = speakers[k].transform.position.y; // 高さは、今の高さのまま

            if (strict && !InsideFloor(p)) return false;

            positions[k] = p;
        }
        return true;
    }

    bool InsideFloor(Vector3 p)
    {
        if (floorRenderer == null) return true;

        Bounds b = floorRenderer.bounds;
        return p.x >= b.min.x + floorMargin && p.x <= b.max.x - floorMargin
            && p.z >= b.min.z + floorMargin && p.z <= b.max.z - floorMargin;
    }

    static float Range(System.Random rng, float a, float b)
    {
        return a + (float)rng.NextDouble() * (b - a);
    }
}
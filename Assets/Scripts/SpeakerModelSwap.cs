using UnityEngine;

/// <summary>
/// 話者オブジェクト（カプセル）の見た目を 3D モデルに差し替える。
/// 話者本体の音声・トリガー・スクリプトはそのまま残し、見た目だけを入れ替える。
/// modelPrefab が未設定（モデルを持っていない人の環境など）のときは、カプセルのまま動く。
/// </summary>
public class SpeakerModelSwap : MonoBehaviour
{
    [Tooltip("表示するモデルのプレハブ（例: Assets/Characters/Zundamon の VRM）。未設定ならカプセルのまま")]
    public GameObject modelPrefab;

    [Tooltip("モデルの足元を、カプセルの底に合わせる")]
    public bool alignFeetToCapsuleBottom = true;

    [Tooltip("足元位置からの追加のずらし（ローカル座標）")]
    public Vector3 extraOffset = Vector3.zero;

    [Tooltip("モデルの向き（Y 軸回転、度）")]
    public float yaw = 0f;

    [Tooltip("プレイヤーの方を向き続ける（Y 軸のみ）")]
    public bool facePlayer = true;

    [Tooltip("向く相手。未設定ならメインカメラ")]
    public Transform player;

    [Tooltip("振り向く速さ（度/秒）")]
    public float turnSpeed = 180f;

    [Header("霧（LocalFocusFog）")]
    [Tooltip("モデルのマテリアルを、局所的な霧がかかる MToon10 に差し替える")]
    public bool applyLocalFog = true;

    [Tooltip("霧つき MToon10（Assets/Shader/MToon10LocalFog）")]
    public Shader localFogShader;

    [Tooltip("霧の色や半径をコピーする元のマテリアル。未設定ならシーン内の LocalFocusFog マテリアルを探す")]
    public Material fogSourceMaterial;

    private static readonly string[] FogPropertyNames =
    {
        "_BaseFogAmount", "_PlayerClearRadius", "_PlayerEdgeSoftness",
        "_ClearRadius", "_EdgeSoftness", "_ItemClearRadius", "_ItemEdgeSoftness", "_ItemMaxReveal",
    };

    [Tooltip("modelPrefab が空のとき、エディターでこのパスのモデルを自動で設定する（モデルが無い環境では何もしない）")]
    public string modelAssetPath = "";

    private Transform model;

#if UNITY_EDITOR
    private void OnValidate()
    {
        bool needModel = modelPrefab == null && !string.IsNullOrEmpty(modelAssetPath);
        bool needShader = localFogShader == null;
        if (!needModel && !needShader) return;

        // OnValidate 中にアセットを読むと警告が出ることがあるので、次のフレームで設定する
        // （シーンに参照を保存して、ビルドにもシェーダーが入るようにする）
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            bool changed = false;
            if (modelPrefab == null && !string.IsNullOrEmpty(modelAssetPath))
            {
                var found = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(modelAssetPath);
                if (found != null) { modelPrefab = found; changed = true; }
            }
            if (localFogShader == null)
            {
                var shader = FindLocalFogShader();
                if (shader != null) { localFogShader = shader; changed = true; }
            }
            if (!changed) return;
            UnityEditor.EditorUtility.SetDirty(this);
            if (!Application.isPlaying)
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            }
        };
    }
#endif

    private void Awake()
    {
#if UNITY_EDITOR
        if (modelPrefab == null && !string.IsNullOrEmpty(modelAssetPath))
        {
            modelPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(modelAssetPath);
        }
#endif
        if (modelPrefab == null) return;

        // カプセルの見た目を消す（コライダーや音声はそのまま）
        var capsuleRenderer = GetComponent<MeshRenderer>();
        if (capsuleRenderer != null) capsuleRenderer.enabled = false;

        model = Instantiate(modelPrefab, transform).transform;
        model.name = modelPrefab.name;

        Vector3 offset = extraOffset;
        var meshFilter = GetComponent<MeshFilter>();
        if (alignFeetToCapsuleBottom && meshFilter != null && meshFilter.sharedMesh != null)
        {
            offset.y += meshFilter.sharedMesh.bounds.min.y;
        }
        model.localPosition = offset;
        model.localRotation = Quaternion.Euler(0f, yaw, 0f);

        // 親のスケールがモデルにかからないよう打ち消す
        Vector3 s = transform.lossyScale;
        model.localScale = new Vector3(SafeInverse(s.x), SafeInverse(s.y), SafeInverse(s.z));

        if (applyLocalFog) ApplyLocalFog();
    }

    private void ApplyLocalFog()
    {
        // isSupported はエディターの非同期シェーダーコンパイル中に false になることがあるので見ない
        if (localFogShader == null) localFogShader = FindLocalFogShader();
        if (localFogShader == null)
        {
            Debug.LogWarning($"{name}: 霧つき MToon10 シェーダーが見つからないため、霧なしで表示します", this);
            return;
        }
        int swapped = 0;

        Material source = fogSourceMaterial != null ? fogSourceMaterial : FindFogSourceMaterial();

        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.materials; // このモデル用の複製（元アセットは変更しない）
            foreach (var m in mats)
            {
                if (m == null || !m.shader.name.Contains("MToon10")) continue;

                int queue = m.renderQueue; // シェーダー変更で描画順が戻らないよう保持
                m.shader = localFogShader;
                m.renderQueue = queue;
                swapped++;

                if (source == null) continue;
                if (source.HasProperty("_FogColor")) m.SetColor("_FogColor", source.GetColor("_FogColor"));
                foreach (var p in FogPropertyNames)
                {
                    if (source.HasProperty(p)) m.SetFloat(p, source.GetFloat(p));
                }
            }
            r.materials = mats;
        }
        Debug.Log($"{name}: {swapped} 個のマテリアルを霧つき MToon10 に切り替えました（霧の設定元: {(source != null ? source.name : "なし")}）", this);
    }

    private const string LocalFogShaderName = "Custom/MToon10 LocalFocusFog";
    private const string LocalFogShaderPath = "Assets/Shader/MToon10LocalFog/MToon10LocalFog_urp.shader";

    private static Shader FindLocalFogShader()
    {
#if UNITY_EDITOR
        var s = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(LocalFogShaderPath);
        if (s != null) return s;
#endif
        // ビルドでは、シーンから参照されているか Always Included のときだけ見つかる
        return Shader.Find(LocalFogShaderName);
    }

    private static Material FindFogSourceMaterial()
    {
        foreach (var r in FindObjectsOfType<Renderer>())
        {
            var m = r.sharedMaterial;
            if (m != null && m.shader != null && m.shader.name == "Custom/LocalFocusFog") return m;
        }
        return null;
    }

    private void LateUpdate()
    {
        if (model == null || !facePlayer) return;

        Transform target = player;
        if (target == null && Camera.main != null) target = Camera.main.transform;
        if (target == null) return;

        Vector3 to = target.position - model.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.0001f) return;

        Quaternion goal = Quaternion.LookRotation(to.normalized, Vector3.up) * Quaternion.Euler(0f, yaw, 0f);
        model.rotation = Quaternion.RotateTowards(model.rotation, goal, turnSpeed * Time.deltaTime);
    }

    private static float SafeInverse(float v) => Mathf.Abs(v) > 0.0001f ? 1f / v : 1f;
}

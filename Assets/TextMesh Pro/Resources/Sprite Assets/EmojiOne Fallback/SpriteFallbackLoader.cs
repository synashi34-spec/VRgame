using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Unity.VRTemplate
{
    // BasicScene 再生中、まれに霧の向こうでイラストと鉢合わせる演出。
    // 1. プレイヤーの進行方向（止まっていれば顔の向き）の先、霧で完全に見えない距離に静かに立つ
    // 2. プレイヤーが進むと霧の中から姿が浮かび、うっすら見えたところで少し見つめ合う
    // 3. こちらを向いたまま霧の奥へ後退し、霧に溶けきったら消える（後退中は追いかけても距離は縮まらない）
    // 霧が晴れて急にはっきり見えそうになったときは、霧を一時的に濃くして隠してから消える。
    // シーンやプレハブには何も置かず、実行時に自動で起動する。FocusFog などの既存スクリプトは変更しない。
    // このフォルダ（EmojiOne Fallback）ごと消せば完全に削除できる。
    //
    // テスト用の隠し操作（待ち時間を飛ばして、プレイヤーの真正面の霧の先に出現させる）
    // ・VR：左右のスティックを両方押し込んだまま 3 秒（発動するとコントローラーが短く振動する）
    // ・エディタ：F9 と F10 を同時に押したまま 2 秒
    public class SpriteFallbackLoader : MonoBehaviour
    {
        // 演出全体のオン／オフ。false にすると起動しない（テスト操作も効かず、霧にも一切触れない）
        static readonly bool s_Enabled = false;

        const string k_TargetScene = "BasicScene";
        const string k_MaterialPath = "Sprite Assets/EmojiOne Fallback/EmojiOne Fallback";

        // 出現間隔（分）。1時間に1回あるかないか
        static readonly Vector2 s_FirstDelayMin = new Vector2(15f, 90f);
        static readonly Vector2 s_IntervalMin = new Vector2(45f, 100f);

        // 霧越しの見え方（0 = 霧で完全に隠れる, 1 = 霧の影響なし）
        // この見え方以下なら「霧に隠れている」とみなす（出現位置・消える判定に使う）
        const float k_HiddenVisibility = 0.02f;
        // 出現位置は、霧に隠れる距離よりさらにこれだけ奥（m）
        const float k_SpawnExtraDistance = 1.5f;
        // 霧に隠れる距離がこの範囲に収まるときだけ出現する（霧が薄すぎるときは出ない）
        static readonly Vector2 s_HiddenDistanceLimit = new Vector2(6f, 20f);
        // 出現方向のばらつき（進行方向から ±度）。テスト出現では 0
        const float k_SpawnAngleJitter = 20f;

        // この見え方まで浮かび上がったら「鉢合わせ」
        const float k_EncounterVisibility = 0.3f;
        // 鉢合わせてから後退し始めるまで見つめ合う秒数
        const float k_EncounterStare = 1.5f;
        // 後退の速さ（m/s）。プレイヤーとの距離がこの速さで開いていく
        const float k_RetreatSpeed = 2f;
        // 鉢合わせる前に、ここまで見えてしまったら（霧が晴れた・テレポートで近づかれた）霧を濃くして隠す
        const float k_RevealLimit = 0.5f;
        // 霧を濃くするのにかける秒数、元に戻すのにかける秒数
        const float k_ThickenTime = 2.5f;
        const float k_ReleaseTime = 5f;
        // 鉢合わせないまま、この秒数がたったら（霧に隠れた状態で）引っ込む
        const float k_MaxWaitUnmet = 120f;
        // 出現できる霧の濃さになるまで待つ最大秒数
        const float k_PlaceTimeout = 60f;

        // 大きさ（等身大の胸像）と、顔がイラストのどの高さにあるか（下端=0, 上端=1）
        const float k_Width = 0.75f;
        const float k_FaceHeightRatio = 0.667f;

        // 進行方向とみなす最低速度（m/s）
        const float k_MoveThreshold = 0.3f;
        // テスト操作：両スティック押し込みを続ける秒数
        const float k_TestHoldTime = 3f;
        // テスト操作：エディタで F9 と F10 を同時に押し続ける秒数
        const float k_TestKeyHoldTime = 2f;

        static SpriteFallbackLoader s_Instance;

        Transform m_Figure;
        float m_Height;
        bool m_Forced;
        float m_TestHold;

        // プレイヤーの移動方向の推定用
        Vector3 m_LastPlayerPos;
        Vector3 m_PlayerVelocity;
        bool m_HasLastPos;

        // 霧の上書き（0 なら上書きしない）。FocusFog が Update で書いた値より濃いときだけ LateUpdate で上書きする
        float m_FogOverride;
        bool m_Thickening;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (!s_Enabled)
                return;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != k_TargetScene || s_Instance != null)
                return;

            var material = Resources.Load<Material>(k_MaterialPath);
            if (material == null)
                return;

            var host = new GameObject(string.Empty) { hideFlags = HideFlags.HideInHierarchy };
            SceneManager.MoveGameObjectToScene(host, scene);
            s_Instance = host.AddComponent<SpriteFallbackLoader>();
            s_Instance.Setup(material);
        }

        void Setup(Material material)
        {
            var tex = material.GetTexture("_BaseMap");
            float aspect = tex != null ? (float)tex.height / tex.width : 1.25f;
            m_Height = k_Width * aspect;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.name = string.Empty;
            quad.hideFlags = HideFlags.HideInHierarchy;
            quad.transform.SetParent(transform, false);
            quad.transform.localScale = new Vector3(k_Width, m_Height, 1f);

            m_Figure = quad.transform;
            var renderer = quad.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            quad.SetActive(false);
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        void Update()
        {
            TrackPlayerVelocity();

            if (m_Forced)
                return;

            bool sticks = BothSticksPressed();
            if (sticks || TestKeysHeld())
            {
                m_TestHold += Time.deltaTime;
                if (m_TestHold >= (sticks ? k_TestHoldTime : k_TestKeyHoldTime))
                    Force();
            }
            else
            {
                m_TestHold = 0f;
            }
        }

        void LateUpdate()
        {
            // 霧を濃くしていないときは、上書きをゆっくり 0 に戻す
            if (!m_Thickening && m_FogOverride > 0f)
            {
                float rate = Mathf.Max(m_FogOverride, 0.05f) / k_ReleaseTime;
                m_FogOverride = Mathf.MoveTowards(m_FogOverride, 0f, rate * Time.deltaTime);
            }

            if (m_FogOverride > RenderSettings.fogDensity)
                RenderSettings.fogDensity = m_FogOverride;
        }

        void TrackPlayerVelocity()
        {
            var cam = Camera.main;
            if (cam == null || Time.deltaTime <= 0f)
                return;

            Vector3 pos = Ground(cam.transform.position);
            if (m_HasLastPos)
            {
                Vector3 v = (pos - m_LastPlayerPos) / Time.deltaTime;
                // テレポートなどの瞬間移動は無視する
                if (v.magnitude < 10f)
                    m_PlayerVelocity = Vector3.Lerp(m_PlayerVelocity, v, 1f - Mathf.Exp(-4f * Time.deltaTime));
            }
            m_LastPlayerPos = pos;
            m_HasLastPos = true;
        }

        // ---- テスト操作 ----

        void Force()
        {
            m_Forced = true;
            m_TestHold = 0f;
            Pulse(XRNode.LeftHand);
            Pulse(XRNode.RightHand);
        }

        static bool BothSticksPressed()
        {
            return StickPressed(XRNode.LeftHand) && StickPressed(XRNode.RightHand);
        }

        static bool StickPressed(XRNode node)
        {
            var device = InputDevices.GetDeviceAtXRNode(node);
            return device.isValid &&
                   device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick, out bool pressed) &&
                   pressed;
        }

        static void Pulse(XRNode node)
        {
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid)
                device.SendHapticImpulse(0, 0.4f, 0.15f);
        }

        // Unity エディタのショートカットと重ならないよう、F9 と F10 の同時長押しにしている
        static bool TestKeysHeld()
        {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.f9Key.isPressed && kb.f10Key.isPressed;
#else
            return false;
#endif
        }

        // ---- 霧の計算 ----

        // 今の霧（FocusFog の値と上書きの濃い方）
        float EffectiveDensity()
        {
            return Mathf.Max(RenderSettings.fogDensity, m_FogOverride);
        }

        // 距離 d の物が、霧越しにどれだけ見えるか（1 = くっきり, 0 = 完全に隠れる）
        static float Visibility(float density, float d)
        {
            if (!RenderSettings.fog)
                return 1f;

            switch (RenderSettings.fogMode)
            {
                case FogMode.Linear:
                    float start = RenderSettings.fogStartDistance;
                    float end = RenderSettings.fogEndDistance;
                    return end > start ? Mathf.Clamp01((end - d) / (end - start)) : 1f;
                case FogMode.Exponential:
                    return Mathf.Exp(-density * d);
                default:
                    float x = density * d;
                    return Mathf.Exp(-x * x);
            }
        }

        // 見え方が v になる距離（指数系の霧のみ）
        static float DistanceForVisibility(float density, float v)
        {
            if (density <= 1e-5f)
                return float.PositiveInfinity;
            if (RenderSettings.fogMode == FogMode.Exponential)
                return -Mathf.Log(v) / density;
            return Mathf.Sqrt(-Mathf.Log(v)) / density;
        }

        // 距離 d で見え方が v になる霧の濃さ（指数系の霧のみ）
        static float DensityForVisibility(float d, float v)
        {
            d = Mathf.Max(d, 0.5f);
            if (RenderSettings.fogMode == FogMode.Exponential)
                return -Mathf.Log(v) / d;
            return Mathf.Sqrt(-Mathf.Log(v)) / d;
        }

        // ---- 本体 ----

        // 指定秒数待つ。テスト操作が入ったら途中で切り上げる
        IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds && !m_Forced; t += Time.deltaTime)
                yield return null;
        }

        IEnumerator Run()
        {
            yield return Wait(Random.Range(s_FirstDelayMin.x, s_FirstDelayMin.y) * 60f);

            while (true)
            {
                var cam = Camera.main;
                if (cam != null && RenderSettings.fog && RenderSettings.fogMode != FogMode.Linear)
                    yield return Encounter(cam);

                m_Forced = false;
                yield return Wait(Random.Range(s_IntervalMin.x, s_IntervalMin.y) * 60f);
            }
        }

        IEnumerator Encounter(Camera cam)
        {
            // 1. 霧で完全に隠れる距離が取れるまで待ち、進行方向の霧の奥に立つ
            float hiddenDistance = 0f;
            for (float t = 0f; t < k_PlaceTimeout && cam != null; t += Time.deltaTime)
            {
                hiddenDistance = DistanceForVisibility(EffectiveDensity(), k_HiddenVisibility);
                if (hiddenDistance >= s_HiddenDistanceLimit.x && hiddenDistance <= s_HiddenDistanceLimit.y)
                    break;
                hiddenDistance = 0f;
                yield return null;
            }

            if (cam == null || hiddenDistance <= 0f)
                yield break;

            Vector3 player = Ground(cam.transform.position);
            Vector3 dir = SpawnDirection(cam.transform);
            Vector3 anchor = player + dir * (hiddenDistance + k_SpawnExtraDistance);
            PlaceAt(anchor, cam.transform);
            m_Figure.gameObject.SetActive(true);

            // 2. プレイヤーが近づいて、霧の中から浮かび上がるのを待つ（その場から動かない）
            float waited = 0f;
            bool met = false;
            while (cam != null)
            {
                PlaceAt(anchor, cam.transform);
                float dist = DistanceTo(cam);
                float vis = Visibility(EffectiveDensity(), dist);
                waited += Time.deltaTime;

                if (vis > k_RevealLimit)
                {
                    // 急にはっきり見えそうになった（霧が晴れた・テレポートで近づかれた）
                    yield return HideInFog(cam, anchor);
                    yield break;
                }

                if (vis >= k_EncounterVisibility)
                {
                    met = true;
                    break;
                }

                // 時間切れ：霧に隠れていればそのまま消え、うっすら見えていれば後退して消える
                if (waited >= k_MaxWaitUnmet)
                {
                    met = vis > k_HiddenVisibility;
                    break;
                }

                yield return null;
            }

            if (!met)
            {
                m_Figure.gameObject.SetActive(false);
                yield break;
            }

            // 3. 少し見つめ合ってから、こちらを向いたまま霧の奥へ後退する
            //    後退中はプレイヤーとの距離を保ちながら広げていくので、追いかけても縮まらない
            float keepDistance = DistanceTo(cam);
            float stare = 0f;
            while (cam != null)
            {
                Vector3 p = Ground(cam.transform.position);
                Vector3 offset = anchor - p;
                float dist = offset.magnitude;
                Vector3 away = dist > 1e-3f ? offset / dist : dir;

                if (stare < k_EncounterStare)
                    stare += Time.deltaTime;
                else
                    keepDistance += k_RetreatSpeed * Time.deltaTime;

                // 近づかれた分は下がり、後退中は距離を広げる（離れられた分は詰めない）
                if (dist < keepDistance)
                    anchor = p + away * keepDistance;

                PlaceAt(anchor, cam.transform);
                dist = DistanceTo(cam);
                float vis = Visibility(EffectiveDensity(), dist);

                if (vis <= k_HiddenVisibility)
                    break;

                // 霧が晴れてはっきり見えそうなとき、またはいくら下がっても隠れきらないときは霧を濃くする
                if (vis > k_RevealLimit || keepDistance > s_HiddenDistanceLimit.y)
                {
                    yield return HideInFog(cam, anchor);
                    yield break;
                }

                yield return null;
            }

            m_Figure.gameObject.SetActive(false);
        }

        // 霧を一時的に濃くして、その場で霧に隠してから消す
        IEnumerator HideInFog(Camera cam, Vector3 anchor)
        {
            m_Thickening = true;
            m_FogOverride = Mathf.Max(m_FogOverride, RenderSettings.fogDensity);

            while (cam != null)
            {
                PlaceAt(anchor, cam.transform);
                float dist = DistanceTo(cam);
                float target = DensityForVisibility(dist, k_HiddenVisibility * 0.5f);
                float rate = Mathf.Max(target - RenderSettings.fogDensity, 0.05f) / k_ThickenTime;
                m_FogOverride = Mathf.MoveTowards(m_FogOverride, target, rate * Time.deltaTime);

                if (Visibility(EffectiveDensity(), dist) <= k_HiddenVisibility)
                    break;

                yield return null;
            }

            m_Figure.gameObject.SetActive(false);

            // 少し濃いまま待ってから戻し始める
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
                yield return null;
            m_Thickening = false;
        }

        // 出現方向：歩いていれば進行方向、止まっていれば顔の向き（テスト出現は顔の真正面）
        Vector3 SpawnDirection(Transform viewer)
        {
            Vector3 dir;
            if (!m_Forced && m_PlayerVelocity.magnitude >= k_MoveThreshold)
            {
                dir = m_PlayerVelocity.normalized;
            }
            else
            {
                dir = Vector3.ProjectOnPlane(viewer.forward, Vector3.up);
                dir = dir.sqrMagnitude < 1e-4f ? Vector3.forward : dir.normalized;
            }

            if (!m_Forced)
                dir = Quaternion.AngleAxis(Random.Range(-k_SpawnAngleJitter, k_SpawnAngleJitter), Vector3.up) * dir;
            return dir;
        }

        float DistanceTo(Camera cam)
        {
            return Vector3.Distance(Ground(m_Figure.position), Ground(cam.transform.position));
        }

        static Vector3 Ground(Vector3 p)
        {
            return new Vector3(p.x, 0f, p.z);
        }

        // 顔の高さをプレイヤーの目の高さに合わせ、常にこちらを向く
        void PlaceAt(Vector3 anchor, Transform viewer)
        {
            float centerY = viewer.position.y - (k_FaceHeightRatio - 0.5f) * m_Height;
            m_Figure.position = new Vector3(anchor.x, centerY, anchor.z);

            Vector3 away = m_Figure.position - viewer.position;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-4f)
                m_Figure.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
    }
}

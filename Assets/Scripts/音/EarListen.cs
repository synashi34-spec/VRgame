using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class EarListen : MonoBehaviour
{
    // 耳を澄ましている度合い（0〜1）。他のスクリプトから読める
    public static float Amount { get; private set; }

    [Header("参照")]
    public Transform head;       // Main Camera
    public Transform leftHand;   // Left Controller
    public Transform rightHand;  // Right Controller

    [Header("耳の位置（頭の中心からの相対位置・メートル）")]
    public Vector3 earLocalOffset = new Vector3(0.09f, -0.03f, -0.08f);

    [Header("判定の距離（メートル）")]
    public float fullDistance = 0.15f; // この距離以内で、度合い 1
    public float noneDistance = 0.30f; // この距離以上で、度合い 0
    public float smoothTime = 0.2f;

    [Header("PCでの確認用（エディタのみ）")]
    public bool useSpaceKeyInEditor = true; // Space を押している間、耳を澄ます

    [Header("効果の強さ")]
    [Range(0f, 0.5f)] public float listenFocusBoost = 0.25f;   // 向いている人物の focus に足す量
    [Range(0f, 0.5f)] public float listenVolumeBoost = 0.2f;   // 向いている人物の音量に足す量
    [Range(0.3f, 1f)] public float offAxisVolume = 0.7f;       // 遠い・向いていない音の倍率

    [Header("振動")]
    public bool useHaptics = true;
    [Range(0f, 1f)] public float hapticAmplitude = 0.15f;
    public float hapticDuration = 0.06f;

    [Header("デバッグ（読み取り用）")]
    public float debugAmount;
    public float debugNearestHandDistance;

    private struct BaseValues
    {
        public float reveal;
        public float volumeBoost;
        public float unfocused;
    }

    private readonly Dictionary<SoundCut, BaseValues> bases =
        new Dictionary<SoundCut, BaseValues>();

    private float smoothAmount;
    private float amountVelocity;
    private bool wasListening;

    // 手と、左右どちらかの耳との、近い方の距離
    float NearestEarDistance(Transform hand)
    {
        if (hand == null || head == null) return float.MaxValue;

        Vector3 leftEar = head.TransformPoint(
            new Vector3(-earLocalOffset.x, earLocalOffset.y, earLocalOffset.z));
        Vector3 rightEar = head.TransformPoint(
            new Vector3(earLocalOffset.x, earLocalOffset.y, earLocalOffset.z));

        float dL = Vector3.Distance(hand.position, leftEar);
        float dR = Vector3.Distance(hand.position, rightEar);
        return Mathf.Min(dL, dR);
    }

    void Update()
    {
        float dLeft = NearestEarDistance(leftHand);
        float dRight = NearestEarDistance(rightHand);
        float handDistance = Mathf.Min(dLeft, dRight);
        bool leftIsNearer = dLeft <= dRight;

        float target = 0f;
        if (handDistance < float.MaxValue)
        {
            target = 1f - Mathf.InverseLerp(fullDistance, noneDistance, handDistance);
        }

        // PCでの確認用：Space を押している間は、耳を澄ます
        if (useSpaceKeyInEditor && Application.isEditor)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.spaceKey.isPressed) target = 1f;
        }

        smoothAmount = Mathf.SmoothDamp(
            smoothAmount, target, ref amountVelocity, smoothTime);
        Amount = smoothAmount;

        debugAmount = smoothAmount;
        debugNearestHandDistance = handDistance < float.MaxValue ? handDistance : -1f;

        // 振動：耳を澄まし始めたときに 1 回だけ
        if (!wasListening && smoothAmount > 0.6f)
        {
            wasListening = true;
            if (useHaptics) Pulse(leftIsNearer);
        }
        else if (wasListening && smoothAmount < 0.3f)
        {
            wasListening = false;
        }

        ApplyToSpeakers();
    }

    void ApplyToSpeakers()
    {
        for (int i = 0; i < SoundCut.All.Count; i++)
        {
            SoundCut s = SoundCut.All[i];
            if (s == null) continue;

            BaseValues b;
            if (!bases.TryGetValue(s, out b))
            {
                b.reveal = s.facingReveal;
                b.volumeBoost = s.facingVolumeBoost;
                b.unfocused = s.unfocusedVolume;
                bases[s] = b;
            }

            s.facingReveal = b.reveal + listenFocusBoost * smoothAmount;
            s.facingVolumeBoost = b.volumeBoost + listenVolumeBoost * smoothAmount;
            s.unfocusedVolume = b.unfocused * Mathf.Lerp(1f, offAxisVolume, smoothAmount);
        }
    }

    void Pulse(bool left)
    {
        UnityEngine.XR.XRNode node = left
            ? UnityEngine.XR.XRNode.LeftHand
            : UnityEngine.XR.XRNode.RightHand;

        UnityEngine.XR.InputDevice device =
            UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid)
        {
            device.SendHapticImpulse(0u, hapticAmplitude, hapticDuration);
        }
    }

    // 無効にしたとき、人物の設定を元の値に戻す
    void OnDisable()
    {
        Amount = 0f;
        foreach (KeyValuePair<SoundCut, BaseValues> pair in bases)
        {
            if (pair.Key == null) continue;
            pair.Key.facingReveal = pair.Value.reveal;
            pair.Key.facingVolumeBoost = pair.Value.volumeBoost;
            pair.Key.unfocusedVolume = pair.Value.unfocused;
        }
        bases.Clear();
    }
}
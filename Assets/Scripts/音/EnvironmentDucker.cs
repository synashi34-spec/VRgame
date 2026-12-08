using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class EnvironmentDucker : MonoBehaviour
{
    [Header("誰かに完全に近づいたときの環境音の音量（元の音量に対する割合）")]
    [Range(0f, 1f)] public float duckedRatio = 0.4f;

    [Header("耳を澄ましているときの環境音の音量（元の音量に対する割合）")]
    [Range(0f, 1f)] public float earListenRatio = 0.7f;

    private AudioSource source;
    private float baseVolume;

    void Start()
    {
        source = GetComponent<AudioSource>();
        baseVolume = source.volume;
    }

    void Update()
    {
        float focus = SoundCut.MaxFocus;
        float ear = EarListen.Amount;

        source.volume = baseVolume
            * Mathf.Lerp(1f, duckedRatio, focus)
            * Mathf.Lerp(1f, earListenRatio, ear);
    }
}
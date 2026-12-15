using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class FakeSpeakerAudio : MonoBehaviour
{
    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();

        // 繰り返し再生
        audioSource.loop = true;
    }

    private void Start()
    {
        PlayFakeVoice();
    }

    // 偽物の音声を再生する
    public void PlayFakeVoice()
    {
        if (audioSource == null || audioSource.clip == null)
        {
            Debug.LogWarning("偽物の音声が設定されていません。");
            return;
        }

        if (!audioSource.isPlaying)
        {
            audioSource.Play();
        }
    }

    // 偽物の音声を停止する
    public void StopFakeVoice()
    {
        if (audioSource != null)
        {
            audioSource.Stop();
        }
    }
}

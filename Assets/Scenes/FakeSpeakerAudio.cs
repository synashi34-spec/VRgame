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
    }

    // 偽物の音声を再生する
    public void PlayFakeVoice()
    {
        if (audioSource == null || audioSource.clip == null)
        {
            Debug.LogWarning("偽物の音声が設定されていません。");
            return;
        }

        audioSource.Play();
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

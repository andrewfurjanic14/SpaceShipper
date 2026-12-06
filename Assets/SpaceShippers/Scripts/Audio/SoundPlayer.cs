using System.Collections;
using UnityEngine;

[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(AudioSource))]
public class SoundPlayer : MonoBehaviour
{
    [Header("Audio Settings")]
    [SerializeField] private AudioClip soundClip;
    [SerializeField] private bool playOnSpawn = false;

    [Header("Pitch Variation")]
    [SerializeField] private float minPitch = 1f;
    [SerializeField] private float maxPitch = 1f;

    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();

        if (playOnSpawn)
        {
            PlaySound();
        }
    }

    public void PlaySound()
    {
        if (soundClip == null) return;
        audioSource.volume = 1f;
        audioSource.pitch = Random.Range(minPitch, maxPitch);
        
        audioSource.PlayOneShot(soundClip);
        StartCoroutine(FadeVolume(0f, soundClip.length));
    }
    
    public IEnumerator FadeVolume(float targetVolume, float duration)
    {
        float startVolume = audioSource.volume;
        float elapsedTime = 0f;

        while (elapsedTime < duration - 1f)
        {
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            audioSource.volume = Mathf.Lerp(startVolume, targetVolume, elapsedTime / duration);
            yield return null;
        }

        audioSource.volume = targetVolume;
    }

    public void StartLoop()
    {
        if (soundClip == null || audioSource.isPlaying) return;

        audioSource.clip = soundClip;
        audioSource.loop = true;
        audioSource.pitch = Random.Range(minPitch, maxPitch);
        audioSource.Play();
    }

    public void StopLoop()
    {
        audioSource.Stop();
    }

    public void SetPitch(float pitch)
    {
        audioSource.pitch = pitch;
    }

    public void SetVolume(float volume)
    {
        audioSource.volume = Mathf.Clamp01(volume);
    }
}

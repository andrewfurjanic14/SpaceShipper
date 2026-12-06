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

        audioSource.pitch = Random.Range(minPitch, maxPitch);
        audioSource.PlayOneShot(soundClip);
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

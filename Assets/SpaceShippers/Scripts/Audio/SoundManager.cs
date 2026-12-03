using UnityEngine;

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Audio Sources")]
    [SerializeField] private AudioSource soundEffectsSource;

    [Header("Laser Audio")]
    [SerializeField] private AudioClip laserSound;
    [SerializeField] private AudioClip enemyLaserSound;
    [SerializeField] private float enemyLaserVolume = 0.5f;

    [Header("Boost Audio")]
    [SerializeField] private AudioClip boostSound;
    [SerializeField] private AudioSource boostSource;
    [SerializeField] private float boostVolume = 0.5f;

    [Header("Pitch Variation")]
    [SerializeField] private float minPitch = 0.9f;
    [SerializeField] private float maxPitch = 1.1f;

    [Header("Mining Audio")]
    [SerializeField] private AudioSource miningSource;



    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public void PlayLaserSound()
    {
        soundEffectsSource.pitch = Random.Range(minPitch, maxPitch);
        soundEffectsSource.PlayOneShot(laserSound);
    }

    public void PlayEnemyLaserSound(Vector3 position)
    {
        GameObject soundObject = new GameObject("EnemyLaserAudio");
        soundObject.transform.position = position;

        AudioSource source = soundObject.AddComponent<AudioSource>();

        source.clip = enemyLaserSound;
        source.volume = enemyLaserVolume;
        source.pitch = Random.Range(minPitch, maxPitch);
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;

        source.Play();

        Destroy(soundObject, enemyLaserSound.length / source.pitch);
    }
    public void PlayBoostSound()
    {
        boostSource.PlayOneShot(boostSound, boostVolume);
    }

    public void PlayMiningSound()
    {
        if (!miningSource.isPlaying)
        {
            miningSource.Play();
        }
    }

    public void StopMiningSound()
    {
        miningSource.Stop();
    }

}

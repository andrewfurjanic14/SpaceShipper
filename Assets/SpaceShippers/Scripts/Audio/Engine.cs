using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class ShipMovementAudio : MonoBehaviour
{
    [SerializeField] private AudioClip thrusterLoopClip;


    [SerializeField] private float minSpeedThreshold = 0.05f;
    [SerializeField] private float maxSpeedForFullVolume = 10f;

    [SerializeField] private float minMovingVolume = 0.35f;
    [SerializeField] private float maxVolume = 0.85f;
    [SerializeField] private float fadeSpeed = 8f;
    [SerializeField] private float minPitch = 0.9f;
    [SerializeField] private float maxPitch = 1.25f;

// debug
  [SerializeField] private float currentDetectedSpeed;

    private AudioSource thrusterSource;
    private Vector3 lastPosition;

    private void Awake()
    {
        thrusterSource = GetComponent<AudioSource>();

        if (thrusterLoopClip != null)
        {
            thrusterSource.clip = thrusterLoopClip;
        }

        thrusterSource.loop = true;
        thrusterSource.playOnAwake = false;
        thrusterSource.spatialBlend = 0f; // 2D sound so SmoothShipCamera distance never mutes it
        thrusterSource.volume = 0f;
    }

    private void Start()
    {
        lastPosition = transform.position;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Calculate actual displacement speed after PlayerMovement / EngineControl has moved the ship
        currentDetectedSpeed = (transform.position - lastPosition).magnitude / dt;
        lastPosition = transform.position;

        bool isMoving = currentDetectedSpeed > minSpeedThreshold;

        if (isMoving)
        {
            if (thrusterSource.clip != null && !thrusterSource.isPlaying)
            {
                thrusterSource.Play();
            }

            float speedFactor = Mathf.InverseLerp(minSpeedThreshold, maxSpeedForFullVolume, currentDetectedSpeed);
            float targetVolume = Mathf.Lerp(minMovingVolume, maxVolume, speedFactor);
            float targetPitch = Mathf.Lerp(minPitch, maxPitch, speedFactor);

            thrusterSource.volume = Mathf.MoveTowards(thrusterSource.volume, targetVolume, fadeSpeed * dt);
            thrusterSource.pitch = Mathf.Lerp(thrusterSource.pitch, targetPitch, fadeSpeed * dt);
        }
        else
        {
            thrusterSource.volume = Mathf.MoveTowards(thrusterSource.volume, 0f, fadeSpeed * dt);
            thrusterSource.pitch = Mathf.Lerp(thrusterSource.pitch, minPitch, fadeSpeed * dt);

            if (thrusterSource.volume <= 0.01f && thrusterSource.isPlaying)
            {
                thrusterSource.Stop();
            }
        }
    }
}
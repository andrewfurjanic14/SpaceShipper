using UnityEngine;

public class SmoothShipCamera : MonoBehaviour
{
    [SerializeField] private Transform ship;

    [Header("Camera Follow")]
    [SerializeField] private Vector3 offset = new Vector3(0, 2, -6);
    [SerializeField] private float positionSmoothSpeed = 15f;
    [SerializeField] private float rotationSmoothSpeed = 4f;

    [Header("Speed Effects")]
    [SerializeField] private float speedForMaxEffect = 80f;
    [SerializeField] private float maxPullback = 1f;
    [SerializeField] private float normalFOV = 60f;
    [SerializeField] private float fastFOV = 65f;
    [SerializeField] private float effectSmoothSpeed = 2f;

    private Camera cam;
    private Vector3 lastShipPosition;
    private float currentPullback;

    void Start()
    {
        transform.SetParent(null, true);

        cam = GetComponent<Camera>();

        lastShipPosition = ship.position;

        transform.position = ship.position + ship.rotation * offset;
        transform.rotation = ship.rotation;
    }

    void LateUpdate()
    {
        if (ship == null || Time.deltaTime <= 0f)
            return;

        float speed = Vector3.Distance(
            ship.position, lastShipPosition
        ) / Time.deltaTime;

        lastShipPosition = ship.position;

        float speedPercent = Mathf.Clamp01(
            speed / speedForMaxEffect
        );

        currentPullback = Mathf.Lerp(
            currentPullback,
            speedPercent * maxPullback,
            1f - Mathf.Exp(-effectSmoothSpeed * Time.deltaTime)
        );

        Vector3 dynamicOffset = offset;
        dynamicOffset.z -= currentPullback;

        Vector3 desiredPosition =
            ship.position + ship.rotation * dynamicOffset;

        transform.position = Vector3.Lerp(
            transform.position,
            desiredPosition,
            1f - Mathf.Exp(-positionSmoothSpeed * Time.deltaTime)
        );

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            ship.rotation,
            1f - Mathf.Exp(-rotationSmoothSpeed * Time.deltaTime)
        );

        float desiredFOV = Mathf.Lerp(
            normalFOV, fastFOV, speedPercent
        );

        cam.fieldOfView = Mathf.Lerp(
            cam.fieldOfView,
            desiredFOV,
            1f - Mathf.Exp(-effectSmoothSpeed * Time.deltaTime)
        );
    }
}

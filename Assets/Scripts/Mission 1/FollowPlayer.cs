using UnityEngine;

public class FollowPlayer : MonoBehaviour
{
    private enum CameraMode
    {
        Auto,
        FirstPerson,
        ThirdPersonOrbit
    }

    public GameObject player;

    [SerializeField] private Vector3 offset = new Vector3(0, 5, -11.5f);
    [SerializeField] private CameraMode mode = CameraMode.Auto;
    [SerializeField] private float mouseSensitivity = 3f;
    [SerializeField] private float minPitch = -10f;
    [SerializeField] private float maxPitch = 60f;
    [SerializeField] private float followSmoothTime = 0.12f;
    [SerializeField] private float rotationSmoothSpeed = 12f;
    [SerializeField] private float lookHeight = 1.5f;

    private float orbitYaw;
    private float orbitPitch = 15f;
    private Vector3 followVelocity;

    private void Start()
    {
        if (player == null)
        {
            return;
        }

        if (mode == CameraMode.Auto && gameObject.name.Contains("Secondary"))
        {
            mode = CameraMode.FirstPerson;
            return;
        }

        if (mode == CameraMode.Auto)
        {
            mode = CameraMode.ThirdPersonOrbit;
        }

        Vector3 initialOffset = transform.position - player.transform.position;
        initialOffset.y = 0f;


        orbitYaw = 0;
    }

    private void LateUpdate()
    {
        if (player == null)
        {
            return;
        }

        if (mode == CameraMode.FirstPerson)
        {
            UpdateFirstPersonCamera();
            return;
        }

        UpdateThirdPersonCamera();
    }

    private void UpdateFirstPersonCamera()
    {
        transform.position = player.transform.TransformPoint(offset);
        transform.rotation = player.transform.rotation;
    }

    private void UpdateThirdPersonCamera()
    {
        if (Input.GetMouseButton(0))
        {
            orbitYaw += Input.GetAxis("Mouse X") * mouseSensitivity;
        }

        transform.rotation = Quaternion.Euler(0f, orbitYaw, 0f);
        Vector3 rotatedOffset = transform.rotation * offset;
        transform.position = player.transform.position + rotatedOffset;
    }
}

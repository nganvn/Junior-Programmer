using UnityEngine;

[DisallowMultipleComponent]
public class CarEngine : MonoBehaviour
{
    private enum DriveDirection
    {
        Forward = 1,
        Reverse = -1
    }

    [Header("Movement")]
    [SerializeField] private float turnSpeed = 100f;
    [SerializeField] private float maxSteerAngle = 35f;
    [SerializeField] private float minSteerAngleAtMaxSpeed = 10f;
    [SerializeField] private float steerReturnSpeed = 120f;
    [SerializeField] private float wheelRadius = 0.35f;

    [Header("Wheel Visuals")]
    [SerializeField] private Transform frontLeftWheel;
    [SerializeField] private Transform frontRightWheel;
    [SerializeField] private Transform rearLeftWheel;
    [SerializeField] private Transform rearRightWheel;

    [Header("Engine Tuning")]
    [SerializeField] private float maxSpeedKmh = 180f;
    [SerializeField] private float maxReverseSpeedKmh = 50f;
    [SerializeField] private float maxRpm = 8000f;
    [SerializeField] private float accelerationMultiplier = 1.5f;
    [SerializeField] private float shiftUpRpm = 7500f;
    [SerializeField] private float shiftDownRpm = 3000f;
    [SerializeField] private float brakeDecelerationKmhPerSecond = 50f;
    [SerializeField] private float timeToMaxReverseRpmSeconds = 2f;
    [SerializeField] private string currentGear = "N";
    [SerializeField] private DriveDirection direction = DriveDirection.Forward;

    private readonly float[] gearMaxSpeedsKmh = { 50f, 90f, 140f, 180f };
    private readonly float[] gearAccelerationKmhPerSecond =
    {
        50f / 2f,
        40f / 3f,
        50f / 5f,
        40f / 10f
    };

    private float steeringInput;
    private float throttleInput;
    private bool brakeInput;
    private float currentSpeedKmh;
    private float currentRpm;
    private int currentForwardGear = 1;
    private float currentSteerAngle;
    private float wheelBase = 2.7f;
    private Vector3 frontAxleLocalPosition;
    private Vector3 rearAxleLocalPosition;
    private float frontWheelSpinAngle;
    private float rearWheelSpinAngle;
    private Quaternion frontLeftBaseLocalRotation;
    private Quaternion frontRightBaseLocalRotation;
    private Quaternion rearLeftBaseLocalRotation;
    private Quaternion rearRightBaseLocalRotation;

    private void Awake()
    {
        AutoAssignWheelTransforms();
        CacheWheelBase();
        CacheWheelLocalRotations();
    }

    private void Update()
    {
        UpdateEngineState();
        UpdateWheelVisuals();
    }

    private void FixedUpdate()
    {
        float speedMetersPerSecond = currentSpeedKmh / 3.6f;
        float signedSpeedMetersPerSecond = speedMetersPerSecond * (float)direction;

        UpdateSteeringState();
        ApplyBicycleSteering(signedSpeedMetersPerSecond);
    }

    public void SetInput(float steering, float throttle, bool brake)
    {
        steeringInput = Mathf.Clamp(steering, -1f, 1f);
        throttleInput = Mathf.Clamp(throttle, -1f, 1f);
        brakeInput = brake;
    }

    public float SpeedKmh => currentSpeedKmh;

    public float Rpm => currentRpm;

    public string CurrentGear => currentGear;

    private void UpdateEngineState()
    {
        if (direction == DriveDirection.Forward)
        {
            UpdateForwardState();
            return;
        }

        UpdateReverseState();
    }

    private void UpdateForwardState()
    {
        if (brakeInput)
        {
            ApplyForwardBrake();
            return;
        }

        if (throttleInput > 0f)
        {
            UpdateForwardGearboxUnderThrottle();
            return;
        }

        if (throttleInput < 0f)
        {
            ApplyForwardCoast();

            if (currentSpeedKmh <= 0.01f)
            {
                currentRpm = 0f;
                currentSpeedKmh = 0f;
                direction = DriveDirection.Reverse;
                currentGear = "R";
            }
            else
            {
                currentGear = currentForwardGear.ToString();
            }

            return;
        }

        ApplyForwardCoast();
    }

    private void UpdateReverseState()
    {
        if (brakeInput)
        {
            ApplyReverseBrake();

            if (currentSpeedKmh <= 0.01f)
            {
                currentRpm = 0f;
                currentSpeedKmh = 0f;
                currentGear = "N";
            }
            else
            {
                currentGear = "R";
            }

            return;
        }

        if (throttleInput < 0f)
        {
            float reverseSpeedStep = maxReverseSpeedKmh / Mathf.Max(0.1f, timeToMaxReverseRpmSeconds) * accelerationMultiplier * Time.deltaTime;
            currentSpeedKmh = Mathf.MoveTowards(currentSpeedKmh, maxReverseSpeedKmh, reverseSpeedStep);
            currentRpm = CalculateReverseRpmFromSpeed(currentSpeedKmh);
            currentGear = "R";
            return;
        }

        if (throttleInput > 0f)
        {
            ApplyReverseCoast();

            if (currentSpeedKmh <= 0.01f)
            {
                currentRpm = 0f;
                currentSpeedKmh = 0f;
                direction = DriveDirection.Forward;
                currentForwardGear = 1;
                currentGear = "N";
            }

            return;
        }

        ApplyReverseCoast();
    }

    private void UpdateForwardGearboxUnderThrottle()
    {
        currentForwardGear = Mathf.Clamp(currentForwardGear, 1, gearMaxSpeedsKmh.Length);
        currentRpm = Mathf.MoveTowards(currentRpm, maxRpm, GetForwardRpmAcceleration(currentForwardGear) * Time.deltaTime);
        UpdateForwardSpeedFromRpm();
        UpdateForwardGearboxFromSpeed();
    }

    private void ApplyForwardBrake()
    {
        currentForwardGear = Mathf.Clamp(currentForwardGear, 1, gearMaxSpeedsKmh.Length);
        float brakeSpeedDelta = brakeDecelerationKmhPerSecond * Time.deltaTime;
        float brakeRpmDelta = SpeedDeltaToRpmDelta(currentForwardGear, brakeSpeedDelta);
        float coastRpmDelta = GetForwardRpmDeceleration(currentForwardGear) * Time.deltaTime;
        currentRpm = Mathf.Max(0f, currentRpm - brakeRpmDelta - coastRpmDelta);

        if (currentRpm <= 0.01f)
        {
            currentRpm = 0f;
            currentSpeedKmh = 0f;
            currentGear = "N";
            return;
        }

        UpdateForwardSpeedFromRpm();
        UpdateForwardGearboxFromSpeed();
    }

    private void ApplyForwardCoast()
    {
        currentForwardGear = Mathf.Clamp(currentForwardGear, 1, gearMaxSpeedsKmh.Length);
        currentRpm = Mathf.MoveTowards(currentRpm, 0f, GetForwardRpmDeceleration(currentForwardGear) * Time.deltaTime);

        if (currentRpm <= 0.01f)
        {
            currentRpm = 0f;
            currentSpeedKmh = 0f;
            currentGear = "N";
            return;
        }

        UpdateForwardSpeedFromRpm();
        UpdateForwardGearboxFromSpeed();
    }

    private void ApplyReverseBrake()
    {
        float brakeSpeedDelta = brakeDecelerationKmhPerSecond * Time.deltaTime;
        float reverseRpmPerKmh = maxRpm / Mathf.Max(0.01f, maxReverseSpeedKmh);
        float brakeRpmDelta = brakeSpeedDelta * reverseRpmPerKmh;
        float coastRpmDelta = GetForwardRpmDeceleration(1) * Time.deltaTime;
        currentRpm = Mathf.Max(0f, currentRpm - brakeRpmDelta - coastRpmDelta);

        if (currentRpm <= 0.01f)
        {
            currentRpm = 0f;
            currentSpeedKmh = 0f;
            currentGear = "N";
            return;
        }

        currentSpeedKmh = CalculateReverseSpeedFromRpm(currentRpm);
        currentGear = "R";
    }

    private void ApplyReverseCoast()
    {
        currentRpm = Mathf.MoveTowards(currentRpm, 0f, GetForwardRpmDeceleration(1) * Time.deltaTime);

        if (currentRpm <= 0.01f)
        {
            currentRpm = 0f;
            currentSpeedKmh = 0f;
            currentGear = "N";
            return;
        }

        currentSpeedKmh = CalculateReverseSpeedFromRpm(currentRpm);
        currentGear = "R";
    }

    private void UpdateForwardSpeedFromRpm()
    {
        currentForwardGear = Mathf.Clamp(currentForwardGear, 1, gearMaxSpeedsKmh.Length);
        float gearMaxSpeed = gearMaxSpeedsKmh[currentForwardGear - 1];
        currentSpeedKmh = gearMaxSpeed * (currentRpm / Mathf.Max(0.01f, maxRpm));
    }

    private void UpdateForwardGearboxFromSpeed()
    {
        currentForwardGear = Mathf.Clamp(currentForwardGear, 1, gearMaxSpeedsKmh.Length);
        currentRpm = CalculateRpmForForwardGear(currentForwardGear, currentSpeedKmh);

        if (currentRpm > shiftUpRpm && currentForwardGear < gearMaxSpeedsKmh.Length)
        {
            currentForwardGear++;

            currentRpm = CalculateRpmForForwardGear(currentForwardGear, currentSpeedKmh);
        }
        else if (currentRpm < shiftDownRpm && currentForwardGear > 1)
        {
            currentForwardGear--;
            currentRpm = CalculateRpmForForwardGear(currentForwardGear, currentSpeedKmh);
        }

        currentGear = currentForwardGear.ToString();
    }

    private float CalculateRpmForForwardGear(int gear, float speedKmh)
    {
        int gearIndex = Mathf.Clamp(gear - 1, 0, gearMaxSpeedsKmh.Length - 1);
        return Mathf.Clamp(maxRpm / gearMaxSpeedsKmh[gearIndex] * speedKmh, 0f, maxRpm);
    }

    private float GetForwardRpmAcceleration(int gear)
    {
        int gearIndex = Mathf.Clamp(gear - 1, 0, gearMaxSpeedsKmh.Length - 1);
        float speedAcceleration = gearAccelerationKmhPerSecond[gearIndex] * accelerationMultiplier;
        float rpmPerKmh = maxRpm / gearMaxSpeedsKmh[gearIndex];
        return speedAcceleration * rpmPerKmh;
    }

    private float GetForwardRpmDeceleration(int gear)
    {
        return GetForwardRpmAcceleration(gear) * 0.4f;
    }

    private float SpeedDeltaToRpmDelta(int gear, float speedDeltaKmh)
    {
        int gearIndex = Mathf.Clamp(gear - 1, 0, gearMaxSpeedsKmh.Length - 1);
        float rpmPerKmh = maxRpm / gearMaxSpeedsKmh[gearIndex];
        return speedDeltaKmh * rpmPerKmh;
    }

    private float CalculateReverseRpmFromSpeed(float speedKmh)
    {
        return maxRpm * (speedKmh / Mathf.Max(0.01f, maxReverseSpeedKmh));
    }

    private float CalculateReverseSpeedFromRpm(float rpm)
    {
        return maxReverseSpeedKmh * (rpm / Mathf.Max(0.01f, maxRpm));
    }

    private void UpdateSteeringState()
    {
        float speedRatio = Mathf.Clamp01(currentSpeedKmh / Mathf.Max(0.01f, maxSpeedKmh));
        float availableSteerAngle = Mathf.Lerp(maxSteerAngle, minSteerAngleAtMaxSpeed, speedRatio);
        float targetSteerAngle = steeringInput * availableSteerAngle;
        float steerStep = (Mathf.Abs(steeringInput) > 0.01f ? turnSpeed : steerReturnSpeed) * Time.fixedDeltaTime;
        currentSteerAngle = Mathf.MoveTowards(currentSteerAngle, targetSteerAngle, steerStep);
    }

    private void ApplyBicycleSteering(float signedSpeedMetersPerSecond)
    {
        if (Mathf.Abs(signedSpeedMetersPerSecond) < 0.01f)
        {
            return;
        }

        Vector3 frontAxleWorldPosition = transform.TransformPoint(frontAxleLocalPosition);

        if (Mathf.Abs(currentSteerAngle) < 0.01f)
        {
            frontAxleWorldPosition += transform.forward * signedSpeedMetersPerSecond * Time.fixedDeltaTime;
            transform.position = frontAxleWorldPosition - transform.rotation * frontAxleLocalPosition;
            return;
        }

        float steerRadians = currentSteerAngle * Mathf.Deg2Rad;
        float yawRateRadians = signedSpeedMetersPerSecond / Mathf.Max(0.1f, wheelBase) * Mathf.Tan(steerRadians);
        float yawDegrees = yawRateRadians * Mathf.Rad2Deg * Time.fixedDeltaTime;
        Quaternion rotationDelta = Quaternion.Euler(0f, yawDegrees, 0f);
        Quaternion steerRotation = Quaternion.Euler(0f, currentSteerAngle, 0f);
        Vector3 frontAxleForward = steerRotation * transform.forward;

        frontAxleWorldPosition += frontAxleForward.normalized * signedSpeedMetersPerSecond * Time.fixedDeltaTime;

        Quaternion newRotation = rotationDelta * transform.rotation;
        transform.SetPositionAndRotation(frontAxleWorldPosition - newRotation * frontAxleLocalPosition, newRotation);
    }

    private void UpdateWheelVisuals()
    {
        float signedSpeedMetersPerSecond = currentSpeedKmh / 3.6f * (float)direction;
        float wheelCircumference = 2f * Mathf.PI * Mathf.Max(0.01f, wheelRadius);
        float wheelSpinDelta = signedSpeedMetersPerSecond / wheelCircumference * 360f * Time.deltaTime;

        frontWheelSpinAngle += wheelSpinDelta;
        rearWheelSpinAngle += wheelSpinDelta;

        ApplyWheelVisual(frontLeftWheel, frontLeftBaseLocalRotation, currentSteerAngle, frontWheelSpinAngle);
        ApplyWheelVisual(frontRightWheel, frontRightBaseLocalRotation, currentSteerAngle, frontWheelSpinAngle);
        ApplyWheelVisual(rearLeftWheel, rearLeftBaseLocalRotation, 0f, rearWheelSpinAngle);
        ApplyWheelVisual(rearRightWheel, rearRightBaseLocalRotation, 0f, rearWheelSpinAngle);
    }

    private void ApplyWheelVisual(Transform wheel, Quaternion baseRotation, float steerAngle, float spinAngle)
    {
        if (wheel == null)
        {
            return;
        }

        Quaternion steerRotation = Quaternion.Euler(0f, steerAngle, 0f);
        Quaternion spinRotation = Quaternion.Euler(spinAngle, 0f, 0f);
        wheel.localRotation = baseRotation * steerRotation * spinRotation;
    }

    private void AutoAssignWheelTransforms()
    {
        if (frontLeftWheel == null)
        {
            frontLeftWheel = transform.Find("Wheel_fl");
        }

        if (frontRightWheel == null)
        {
            frontRightWheel = transform.Find("Wheel_fr");
        }

        if (rearLeftWheel == null)
        {
            rearLeftWheel = transform.Find("Wheel_rl");
        }

        if (rearRightWheel == null)
        {
            rearRightWheel = transform.Find("Wheel_rr");
        }
    }

    private void CacheWheelBase()
    {
        if (frontLeftWheel == null || frontRightWheel == null || rearLeftWheel == null || rearRightWheel == null)
        {
            return;
        }

        Vector3 frontAxle = (frontLeftWheel.localPosition + frontRightWheel.localPosition) * 0.5f;
        Vector3 rearAxle = (rearLeftWheel.localPosition + rearRightWheel.localPosition) * 0.5f;
        wheelBase = Mathf.Abs(frontAxle.z - rearAxle.z);
        frontAxleLocalPosition = frontAxle;
        rearAxleLocalPosition = rearAxle;
    }

    private void CacheWheelLocalRotations()
    {
        frontLeftBaseLocalRotation = frontLeftWheel != null ? frontLeftWheel.localRotation : Quaternion.identity;
        frontRightBaseLocalRotation = frontRightWheel != null ? frontRightWheel.localRotation : Quaternion.identity;
        rearLeftBaseLocalRotation = rearLeftWheel != null ? rearLeftWheel.localRotation : Quaternion.identity;
        rearRightBaseLocalRotation = rearRightWheel != null ? rearRightWheel.localRotation : Quaternion.identity;
    }
}

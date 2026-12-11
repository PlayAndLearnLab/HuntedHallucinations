using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCamera : MonoBehaviour
{
    [Header("Look")]
    [Tooltip("Degrees the camera turns per pixel of mouse movement. Frame-rate independent.")]
    [SerializeField] private float _lookSensitivity = 0.4f;
    [Tooltip("Extra multiplier for web builds only (browsers can report mouse movement at a different scale). Tune after testing in the browser.")]
    [SerializeField] private float _webSensitivityMultiplier = 1f;
    [Tooltip("How quickly the camera catches up with the mouse. Lower = smoother/floatier, higher = snappier. 0 = no smoothing.")]
    [SerializeField] private float _lookSmoothing = 18f;
    [Tooltip("How fast the camera glides back out after being pushed in by a wall (it always moves in instantly, so it never clips).")]
    [SerializeField] private float _distanceReturnSpeed = 6f;

    [Header("Framing")]
    [SerializeField] private float _defaultDistance = 2f;
    [SerializeField] private float _minDistance = 0.2f;
    [SerializeField] private float _heightOffset = 1f;
    [SerializeField] private LayerMask _collisionMask;

    private float _xRotation = 0f;   // smoothed pitch actually used by the camera
    private float _yRotation = 0f;   // smoothed yaw actually used by the camera
    private float _targetPitch = 0f; // where the mouse says the camera should look
    private float _targetYaw = 0f;
    private float _currentDistance = -1f;
    private readonly Vector3[] _clipCorners = new Vector3[4]; // reused every frame (no garbage)
    private Transform _playerBody;
    private Camera _camera;

    private Vector3 PivotPosition => _playerBody.position + Vector3.up * _heightOffset;

    void Awake()
    {
        _playerBody = transform.parent;
        _camera = GetComponent<Camera>();

        transform.SetParent(null);

        // Only one camera should draw the maze. The scene's "Main Camera" holds game scripts
        // (timer, UI, GDD...) so it stays active, but its Camera and AudioListener are switched
        // off here; before this, the whole maze was rendered twice every frame.
        // Retagging also makes Camera.main (used to turn text labels toward the player) point here.
        foreach (Camera other in FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (other == _camera || !other.CompareTag("MainCamera")) continue;
            other.enabled = false;
            AudioListener otherListener = other.GetComponent<AudioListener>();
            if (otherListener != null) otherListener.enabled = false;
        }
        gameObject.tag = "MainCamera";

        CursorWantedFree = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    /// <summary>The player's camera once it has spawned (null during the maze build).</summary>
    public static PlayerCamera Instance { get; private set; }
    void OnEnable() => Instance = this;
    void OnDisable() { if (Instance == this) Instance = null; }

    void Update()
    {
        if (Cursor.lockState != CursorLockMode.Locked || Mouse.current == null) return;

        // Mouse delta is already "pixels moved this frame", so it must NOT be multiplied by
        // Time.deltaTime (that made the turn speed jump around with every frame-time change).
        float sensitivity = _lookSensitivity;
#if UNITY_WEBGL && !UNITY_EDITOR
        sensitivity *= _webSensitivityMultiplier;
#endif
        Vector2 delta = Mouse.current.delta.ReadValue();

        _targetYaw += delta.x * sensitivity;
        _targetPitch = Mathf.Clamp(_targetPitch - delta.y * sensitivity, -80f, 80f);
    }

    void LateUpdate()
    {
        // Ease the camera toward where the mouse points (frame-rate independent).
        float t = _lookSmoothing <= 0f ? 1f : 1f - Mathf.Exp(-_lookSmoothing * Time.deltaTime);
        _yRotation = Mathf.Lerp(_yRotation, _targetYaw, t);
        _xRotation = Mathf.Lerp(_xRotation, _targetPitch, t);

        Quaternion rotation = Quaternion.Euler(_xRotation, _yRotation, 0f);
        Vector3 directionToCamera = rotation * Vector3.back;

        // Find the shortest safe distance by checking multiple rays
        float safeDistance = GetSafeDistance(directionToCamera, rotation);

        // Pull in instantly (never clip through a wall), glide back out smoothly (no snapping
        // when a maze wall stops blocking the view).
        if (_currentDistance < 0f || safeDistance < _currentDistance)
            _currentDistance = safeDistance;
        else
            _currentDistance = Mathf.Lerp(_currentDistance, safeDistance, 1f - Mathf.Exp(-_distanceReturnSpeed * Time.deltaTime));

        transform.position = PivotPosition + directionToCamera * _currentDistance;
        transform.rotation = rotation;
    }

    private float GetSafeDistance(Vector3 directionToCamera, Quaternion rotation)
    {
        float safeDistance = _defaultDistance;

        // Check 1: SphereCast down the center — handles the main case
        if (Physics.SphereCast(
            PivotPosition,
            0.2f,
            directionToCamera,
            out RaycastHit centerHit,
            _defaultDistance,
            _collisionMask))
        {
            safeDistance = Mathf.Min(safeDistance, Mathf.Max(centerHit.distance - 0.05f, _minDistance));
        }

        // Check 2: Raycast to each corner of the near clip plane
        // This catches walls that appear when rotating while against a surface
        Vector3[] clipCorners = GetNearClipCorners(rotation, safeDistance);
        foreach (Vector3 corner in clipCorners)
        {
            Vector3 directionToCorner = (corner - PivotPosition);
            float distanceToCorner = directionToCorner.magnitude;

            if (Physics.Raycast(
                PivotPosition,
                directionToCorner.normalized,
                out RaycastHit cornerHit,
                distanceToCorner,
                _collisionMask))
            {
                // Pull in so this corner no longer clips
                float pulledDistance = cornerHit.distance / (distanceToCorner / safeDistance);
                safeDistance = Mathf.Min(safeDistance, Mathf.Max(pulledDistance - 0.05f, _minDistance));
            }
        }

        return safeDistance;
    }

    /// <summary>
    /// True while the game itself has freed the cursor (book, controls, restart panel, end of run...).
    /// ClickToPlay uses it to tell that apart from the browser releasing the mouse (Esc / tab switch).
    /// </summary>
    public static bool CursorWantedFree { get; private set; }

    public static void SetCursorFree(bool free)
    {
        CursorWantedFree = free;
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;
    }

    // Returns the 4 corners of the camera's near clip plane at the candidate position
    private Vector3[] GetNearClipCorners(Quaternion rotation, float candidateDistance)
    {
        float nearClip = _camera.nearClipPlane;
        float halfFOV = _camera.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float halfH = Mathf.Tan(halfFOV) * nearClip;
        float halfW = halfH * _camera.aspect;

        // Camera position at the candidate distance
        Vector3 camPos = PivotPosition + rotation * Vector3.back * candidateDistance;

        // Four corners offset in camera-local space
        Vector3 forward = rotation * Vector3.forward;
        Vector3 up = rotation * Vector3.up;
        Vector3 right = rotation * Vector3.right;

        Vector3 nearCenter = camPos + forward * nearClip;

        _clipCorners[0] = nearCenter + up * halfH + right * halfW;   // top right
        _clipCorners[1] = nearCenter + up * halfH - right * halfW;   // top left
        _clipCorners[2] = nearCenter - up * halfH + right * halfW;   // bottom right
        _clipCorners[3] = nearCenter - up * halfH - right * halfW;   // bottom left
        return _clipCorners;
    }
}

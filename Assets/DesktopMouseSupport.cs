using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR;

/// <summary>
/// Mouse/keyboard (and touch, via mouse emulation) support for running the
/// experience on Desktop and WebGL without a VR headset.
///
/// When no XR device is active this component:
///  - swaps the Oculus laser-pointer UI input (OVRInputModule / OVRRaycaster)
///    for regular mouse input (StandaloneInputModule / GraphicRaycaster), so
///    the world-space canvas buttons can be clicked with the mouse;
///  - hides the VR laser pointer;
///  - lets the user click-and-drag (or use the arrow keys) to look around,
///    and use the scroll wheel to zoom.
///
/// When a headset IS active it removes itself and the VR setup is untouched.
///
/// It bootstraps itself into every scene automatically, so nothing needs to be
/// added to the scene. Add it to a GameObject manually to tweak the settings.
/// </summary>
public class DesktopMouseSupport : MonoBehaviour
{
    [Header("Mode")]
    [Tooltip("Use desktop controls even if an XR headset is active (useful for testing).")]
    public bool forceDesktopMode = false;

    [Header("Look")]
    [Tooltip("Mouse button used to drag the view: 0 = left, 1 = right, 2 = middle.")]
    public int dragButton = 0;
    [Tooltip("Multiplier on drag speed. 1 = the scene follows the cursor exactly.")]
    public float dragSensitivity = 1f;
    [Tooltip("Drag the scene like Street View / YouTube 360 (on), or drag the camera like an FPS (off).")]
    public bool grabTheWorld = true;
    [Tooltip("Degrees per second when using the arrow keys.")]
    public float keyboardLookSpeed = 60f;
    public float minPitch = -85f;
    public float maxPitch = 85f;

    [Header("Zoom")]
    public bool enableZoom = true;
    public float minFov = 30f;
    public float maxFov = 90f;
    public float zoomSpeed = 10f;

    private Transform _lookTarget;
    private Camera _camera;
    private float _yaw;
    private float _pitch;
    private bool _dragging;
    private Vector3 _lastMousePosition;
    private bool _active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<DesktopMouseSupport>() != null)
            return;

        var go = new GameObject(nameof(DesktopMouseSupport));
        go.AddComponent<DesktopMouseSupport>();
    }

    private IEnumerator Start()
    {
        // Give XR management a frame to finish initialising before deciding.
        yield return null;

        if (!forceDesktopMode && XRSettings.isDeviceActive)
        {
            Destroy(this);
            yield break;
        }

        SetupCamera();
        SetupUIInput();
        HideVRPointers();
        _active = true;
    }

    private void SetupCamera()
    {
        var rig = FindAnyObjectByType<OVRCameraRig>();
        _camera = rig != null && rig.centerEyeAnchor != null
            ? rig.centerEyeAnchor.GetComponent<Camera>()
            : Camera.main;

        // Rotate the rig root rather than the eye anchor: OVRCameraRig rewrites the
        // anchor's local rotation every frame.
        if (rig != null)
            _lookTarget = rig.transform;
        else if (_camera != null)
            _lookTarget = _camera.transform;

        if (_lookTarget != null)
        {
            Vector3 euler = _lookTarget.eulerAngles;
            _yaw = euler.y;
            _pitch = Mathf.Clamp(NormalizeAngle(euler.x), minPitch, maxPitch);
        }
    }

    private void SetupUIInput()
    {
        var eventSystem = EventSystem.current != null
            ? EventSystem.current
            : FindAnyObjectByType<EventSystem>();

        if (eventSystem == null)
            eventSystem = new GameObject("EventSystem").AddComponent<EventSystem>();

        // Disable VR input modules (e.g. OVRInputModule) and use standard mouse input.
        foreach (var module in eventSystem.GetComponents<BaseInputModule>())
        {
            if (!(module is StandaloneInputModule))
                module.enabled = false;
        }

        var standalone = eventSystem.GetComponent<StandaloneInputModule>();
        if (standalone == null)
            standalone = eventSystem.gameObject.AddComponent<StandaloneInputModule>();
        standalone.enabled = true;

        // Make every canvas respond to the mouse. OVRRaycaster only handles VR rays,
        // so swap it for a plain GraphicRaycaster.
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
        {
            if (!canvas.isRootCanvas)
                continue;

            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.worldCamera == null)
                canvas.worldCamera = _camera;

            GraphicRaycaster plainRaycaster = null;
            foreach (var raycaster in canvas.GetComponents<GraphicRaycaster>())
            {
                if (raycaster.GetType() == typeof(GraphicRaycaster))
                    plainRaycaster = raycaster;
                else
                    raycaster.enabled = false;
            }

            if (plainRaycaster == null)
                plainRaycaster = canvas.gameObject.AddComponent<GraphicRaycaster>();
            plainRaycaster.enabled = true;
        }
    }

    private void HideVRPointers()
    {
        foreach (var pointer in FindObjectsByType<LaserPointer>(FindObjectsInactive.Include))
        {
            if (pointer.cursorVisual != null)
                pointer.cursorVisual.SetActive(false);
            pointer.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (!_active || _lookTarget == null)
            return;

        HandleDragLook();
        HandleKeyboardLook();
        HandleZoom();

        _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
        _lookTarget.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
    }

    private void HandleDragLook()
    {
        if (Input.GetMouseButtonDown(dragButton))
        {
            // Don't start a look-drag when the press lands on a UI element (e.g. a button).
            _dragging = !IsPointerOverUI();
            _lastMousePosition = Input.mousePosition;
        }

        if (Input.GetMouseButtonUp(dragButton))
            _dragging = false;

        if (!_dragging || !Input.GetMouseButton(dragButton))
            return;

        Vector3 mouse = Input.mousePosition;
        Vector3 delta = mouse - _lastMousePosition;
        _lastMousePosition = mouse;

        // Convert pixels to degrees using the camera's FOV so the scene tracks the cursor.
        float fov = _camera != null ? _camera.fieldOfView : 60f;
        float degreesPerPixel = fov / Mathf.Max(1, Screen.height) * dragSensitivity;
        float direction = grabTheWorld ? 1f : -1f;

        _yaw += delta.x * degreesPerPixel * direction;
        _pitch -= delta.y * degreesPerPixel * direction;
    }

    private void HandleKeyboardLook()
    {
        float h = 0f, v = 0f;
        if (Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
        if (Input.GetKey(KeyCode.RightArrow)) h += 1f;
        if (Input.GetKey(KeyCode.UpArrow)) v += 1f;
        if (Input.GetKey(KeyCode.DownArrow)) v -= 1f;

        _yaw += h * keyboardLookSpeed * Time.unscaledDeltaTime;
        _pitch -= v * keyboardLookSpeed * Time.unscaledDeltaTime;
    }

    private void HandleZoom()
    {
        if (!enableZoom || _camera == null)
            return;

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Approximately(scroll, 0f))
            return;

        _camera.fieldOfView = Mathf.Clamp(_camera.fieldOfView - scroll * zoomSpeed, minFov, maxFov);
    }

    private static bool IsPointerOverUI()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null)
            return false;

        if (Input.touchCount > 0)
            return eventSystem.IsPointerOverGameObject(Input.GetTouch(0).fingerId);

        return eventSystem.IsPointerOverGameObject();
    }

    private static float NormalizeAngle(float angle)
    {
        angle %= 360f;
        return angle > 180f ? angle - 360f : angle;
    }
}

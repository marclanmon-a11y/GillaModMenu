using UnityEngine;
using UnityEngine.XR;

namespace GillaModMenu.Input;

/// <summary>
/// Reads XR controller buttons and poses through the Unity XR input API.
/// Poses come back in tracking space and are converted to world space here.
/// </summary>
public static class VrInput
{
    private static InputDevice _leftDevice;
    private static InputDevice _rightDevice;
    private static Transform? _trackingSpace;
    private static bool _leftWasPrimary;
    private static bool _rightWasTrigger;

    public static bool IsReady { get; private set; }
    public static bool LeftPrimaryPressed { get; private set; }
    public static bool RightTriggerHeld { get; private set; }
    public static bool RightTriggerPressed { get; private set; }

    public static Vector3 LeftHandPosition { get; private set; }
    public static Vector3 RightHandPosition { get; private set; }
    public static Quaternion RightHandRotation { get; private set; } = Quaternion.identity;

    public static Vector3 LeftHandWorldPosition => ToWorldPosition(LeftHandPosition);
    public static Vector3 RightAimOrigin => ToWorldPosition(RightHandPosition);

    public static Vector3 RightAimDirection
    {
        get
        {
            Quaternion trackingRotation = _trackingSpace != null ? _trackingSpace.rotation : Quaternion.identity;
            return trackingRotation * RightHandRotation * Vector3.forward;
        }
    }

    /// <summary>
    /// Call once per frame before reading any input state.
    /// Pass null when no main camera exists yet.
    /// </summary>
    public static void Refresh(Camera? camera)
    {
        _trackingSpace = camera != null ? camera.transform.parent : null;

        if (!_leftDevice.isValid)
        {
            _leftDevice = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        }

        if (!_rightDevice.isValid)
        {
            _rightDevice = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }

        Vector3 leftPosition = default;
        Quaternion leftRotation = default;
        bool leftHasPose = _leftDevice.isValid
            && _leftDevice.TryGetFeatureValue(CommonUsages.devicePosition, out leftPosition)
            && _leftDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out leftRotation);

        Vector3 rightPosition = default;
        Quaternion rightRotation = default;
        bool rightHasPose = _rightDevice.isValid
            && _rightDevice.TryGetFeatureValue(CommonUsages.devicePosition, out rightPosition)
            && _rightDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out rightRotation);

        if (leftHasPose)
        {
            LeftHandPosition = leftPosition;
        }

        if (rightHasPose)
        {
            RightHandPosition = rightPosition;
            RightHandRotation = rightRotation;
        }

        IsReady = leftHasPose && rightHasPose;

        bool leftPrimary = false;
        if (_leftDevice.isValid)
        {
            _leftDevice.TryGetFeatureValue(CommonUsages.primaryButton, out leftPrimary);
        }

        LeftPrimaryPressed = leftPrimary && !_leftWasPrimary;
        _leftWasPrimary = leftPrimary;

        bool triggerButton = false;
        float triggerAxis = 0f;
        if (_rightDevice.isValid)
        {
            _rightDevice.TryGetFeatureValue(CommonUsages.triggerButton, out triggerButton);
            _rightDevice.TryGetFeatureValue(CommonUsages.trigger, out triggerAxis);
        }

        bool triggerHeld = triggerButton || triggerAxis >= 0.65f;
        RightTriggerHeld = triggerHeld;
        RightTriggerPressed = triggerHeld && !_rightWasTrigger;
        _rightWasTrigger = triggerHeld;
    }

    public static void PulseLeft(float amplitude, float duration)
    {
        Pulse(XRNode.LeftHand, amplitude, duration);
    }

    public static void PulseRight(float amplitude, float duration)
    {
        Pulse(XRNode.RightHand, amplitude, duration);
    }

    private static Vector3 ToWorldPosition(Vector3 trackingPosition)
    {
        return _trackingSpace != null ? _trackingSpace.TransformPoint(trackingPosition) : trackingPosition;
    }

    private static void Pulse(XRNode node, float amplitude, float duration)
    {
        InputDevice device = node == XRNode.LeftHand ? _leftDevice : _rightDevice;

        if (!device.isValid)
        {
            device = InputDevices.GetDeviceAtXRNode(node);
        }

        if (device.isValid
            && device.TryGetHapticCapabilities(out HapticCapabilities capabilities)
            && capabilities.supportsImpulse)
        {
            device.SendHapticImpulse(0u, amplitude, duration);
        }
    }
}

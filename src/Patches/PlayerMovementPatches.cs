using System;
using GillaModMenu.Input;
using UnityEngine;

namespace GillaModMenu.Patches;

/// <summary>
/// Runtime movement patches for the local player.
/// These do not bind to game classes, so they work across game updates:
/// gravity is changed through Physics, fly and speed use Rigidbody or
/// CharacterController when one exists, and size uses the player root scale.
/// </summary>
public sealed class PlayerMovementPatches
{
    private const float FlySpeed = 4.5f;
    private const float FlyAcceleration = 24f;
    private const float HoverBrake = 18f;
    private const float MinSpeedForBoost = 0.4f;
    private const float MaxBoostedSpeed = 12f;
    private const float BoostLatchFactor = 0.85f;
    private const float ResolveInterval = 0.5f;

    private readonly ModSettings _settings;
    private readonly Func<bool> _uiCapturesTrigger;

    private Transform? _playerRoot;
    private Vector3 _baseScale = Vector3.one;
    private bool _hasBaseScale;
    private float _nextResolveTime;

    private Rigidbody? _body;
    private CharacterController? _controller;

    private bool _lowGravityApplied;
    private Vector3 _gravityBeforeLow;

    private Rigidbody? _gravityBody;
    private bool _bodyGravityOverridden;
    private bool _savedBodyUseGravity;

    private Vector3 _flyVelocity;
    private bool _boostLatched;
    private float _latchedBoostSpeed;

    private Vector3 _lastRootPosition;
    private Vector3 _lastAssistDisplacement;
    private bool _hasLastRootPosition;

    public PlayerMovementPatches(ModSettings settings, Func<bool> uiCapturesTrigger)
    {
        _settings = settings;
        _uiCapturesTrigger = uiCapturesTrigger;
    }

    /// <summary>
    /// Per-frame work: gravity, player discovery, size, and movement that does
    /// not use a Rigidbody.
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f)
        {
            return;
        }

        ApplyLowGravity();
        ResolvePlayerIfNeeded();
        ApplySize();
        TickControllerOrTransformLocomotion(deltaTime);
    }

    /// <summary>
    /// Physics-step work: Rigidbody fly and speed boost.
    /// </summary>
    public void FixedTick(float fixedDeltaTime)
    {
        if (fixedDeltaTime <= 0f)
        {
            return;
        }

        if (_settings.FlyEnabled)
        {
            ApplyRigidbodyFly(fixedDeltaTime);
        }
        else
        {
            RestoreRigidbodyGravity();
            ApplyRigidbodySpeedBoost();
        }
    }

    /// <summary>
    /// Restores every value changed by the mod.
    /// </summary>
    public void Restore()
    {
        RestoreLowGravity();
        RestoreRigidbodyGravity();
        RestorePlayerScale();

        _flyVelocity = Vector3.zero;
        _boostLatched = false;
        _latchedBoostSpeed = 0f;
        _lastAssistDisplacement = Vector3.zero;
        _hasLastRootPosition = false;
    }

    private void ApplyLowGravity()
    {
        if (_settings.LowGravityEnabled && !_lowGravityApplied)
        {
            _gravityBeforeLow = Physics.gravity;
            float baseY = Mathf.Approximately(_gravityBeforeLow.y, 0f) ? -9.81f : _gravityBeforeLow.y;

            Physics.gravity = new Vector3(
                _gravityBeforeLow.x,
                baseY * ModSettings.LowGravityScale,
                _gravityBeforeLow.z);

            _lowGravityApplied = true;
        }
        else if (!_settings.LowGravityEnabled && _lowGravityApplied)
        {
            RestoreLowGravity();
        }
    }

    private void RestoreLowGravity()
    {
        if (_lowGravityApplied)
        {
            Physics.gravity = _gravityBeforeLow;
            _lowGravityApplied = false;
        }
    }

    private void ResolvePlayerIfNeeded()
    {
        if (_playerRoot != null
            && _playerRoot.gameObject.activeInHierarchy
            && Time.unscaledTime < _nextResolveTime)
        {
            return;
        }

        _nextResolveTime = Time.unscaledTime + ResolveInterval;

        Camera camera = Camera.main;
        if (camera == null)
        {
            ReleasePlayer();
            return;
        }

        Transform root = FindPlayerRoot(camera.transform);
        Rigidbody? newBody = FindRigidbody(root, camera.transform);
        CharacterController? newController = FindController(root, camera.transform);

        if (!ReferenceEquals(root, _playerRoot))
        {
            RestoreRigidbodyGravity();
            RestorePlayerScale();

            _playerRoot = root;
            _baseScale = root.localScale;
            _hasBaseScale = true;
            _hasLastRootPosition = false;
            _lastAssistDisplacement = Vector3.zero;
            _boostLatched = false;
        }

        if (!ReferenceEquals(newBody, _body))
        {
            RestoreRigidbodyGravity();
            _body = newBody;
            _boostLatched = false;
        }

        _controller = newController;
    }

    private void ReleasePlayer()
    {
        RestoreRigidbodyGravity();
        RestorePlayerScale();

        _playerRoot = null;
        _body = null;
        _controller = null;
        _hasBaseScale = false;
        _flyVelocity = Vector3.zero;
        _boostLatched = false;
        _lastAssistDisplacement = Vector3.zero;
        _hasLastRootPosition = false;
    }

    private void ApplySize()
    {
        if (_playerRoot == null || !_hasBaseScale)
        {
            return;
        }

        Vector3 target = _baseScale * _settings.SizeScale;
        if ((_playerRoot.localScale - target).sqrMagnitude > 0.0000001f)
        {
            _playerRoot.localScale = target;
        }
    }

    private void RestorePlayerScale()
    {
        if (_playerRoot != null && _hasBaseScale)
        {
            _playerRoot.localScale = _baseScale;
        }

        _hasBaseScale = false;
    }

    private void ApplyRigidbodyFly(float fixedDeltaTime)
    {
        if (_body == null || _body.isKinematic)
        {
            RestoreRigidbodyGravity();
            _boostLatched = false;
            return;
        }

        if (!_bodyGravityOverridden || !ReferenceEquals(_gravityBody, _body))
        {
            RestoreRigidbodyGravity();
            _gravityBody = _body;
            _savedBodyUseGravity = _body.useGravity;
            _body.useGravity = false;
            _bodyGravityOverridden = true;
        }

        bool moveRequested = VrInput.RightTriggerHeld && !_uiCapturesTrigger();
        Vector3 targetVelocity = moveRequested
            ? VrInput.RightAimDirection.normalized * FlySpeed
            : Vector3.zero;
        float changeRate = moveRequested ? FlyAcceleration : HoverBrake;

        _body.velocity = Vector3.MoveTowards(_body.velocity, targetVelocity, changeRate * fixedDeltaTime);
        _boostLatched = false;
    }

    private void RestoreRigidbodyGravity()
    {
        if (_bodyGravityOverridden && _gravityBody != null)
        {
            _gravityBody.useGravity = _savedBodyUseGravity;
        }

        _bodyGravityOverridden = false;
        _gravityBody = null;
    }

    private void ApplyRigidbodySpeedBoost()
    {
        if (!_settings.SpeedBoostEnabled || _body == null || _body.isKinematic)
        {
            _boostLatched = false;
            return;
        }

        Vector3 velocity = _body.velocity;
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
        float speed = horizontal.magnitude;

        if (speed < MinSpeedForBoost || speed > MaxBoostedSpeed)
        {
            _boostLatched = false;
            return;
        }

        // Do not multiply our own boosted velocity again while the game leaves it unchanged.
        if (_boostLatched && speed >= _latchedBoostSpeed * BoostLatchFactor)
        {
            return;
        }

        float boostedSpeed = Mathf.Min(speed * ModSettings.SpeedMultiplier, MaxBoostedSpeed);
        if (boostedSpeed <= speed + 0.01f)
        {
            _boostLatched = false;
            return;
        }

        Vector3 boosted = horizontal * (boostedSpeed / speed);
        _body.velocity = new Vector3(boosted.x, velocity.y, boosted.z);
        _latchedBoostSpeed = boostedSpeed;
        _boostLatched = true;
    }

    private void TickControllerOrTransformLocomotion(float deltaTime)
    {
        bool hasDynamicBody = _body != null && !_body.isKinematic;
        if (_playerRoot == null)
        {
            return;
        }

        if (_settings.FlyEnabled && !hasDynamicBody)
        {
            bool moveRequested = VrInput.RightTriggerHeld && !_uiCapturesTrigger();
            Vector3 targetVelocity = moveRequested
                ? VrInput.RightAimDirection.normalized * FlySpeed
                : Vector3.zero;
            float changeRate = moveRequested ? FlyAcceleration : HoverBrake;

            _flyVelocity = Vector3.MoveTowards(_flyVelocity, targetVelocity, changeRate * deltaTime);
            if (_flyVelocity.sqrMagnitude > 0.000001f)
            {
                MoveControllerOrRoot(_flyVelocity * deltaTime);
            }

            _boostLatched = false;
            _lastAssistDisplacement = Vector3.zero;
            _hasLastRootPosition = false;
            return;
        }

        _flyVelocity = Vector3.zero;

        if (_settings.FlyEnabled || _settings.SpeedBoostEnabled == false || hasDynamicBody)
        {
            _lastAssistDisplacement = Vector3.zero;
            _hasLastRootPosition = false;
            return;
        }

        Vector3 rootPosition = _playerRoot.position;
        if (!_hasLastRootPosition)
        {
            _lastRootPosition = rootPosition;
            _hasLastRootPosition = true;
            _lastAssistDisplacement = Vector3.zero;
            return;
        }

        // Remove the assist we added last frame so it is not boosted again.
        Vector3 movement = rootPosition - _lastRootPosition - _lastAssistDisplacement;
        _lastRootPosition = rootPosition;
        _lastAssistDisplacement = Vector3.zero;

        Vector3 horizontal = new Vector3(movement.x, 0f, movement.z);
        float speed = horizontal.magnitude / deltaTime;

        if (speed < MinSpeedForBoost || speed > MaxBoostedSpeed)
        {
            return;
        }

        Vector3 direction = horizontal.normalized;
        float extraDistance = speed * (ModSettings.SpeedMultiplier - 1f) * deltaTime;
        Vector3 assist = direction * extraDistance;
        MoveControllerOrRoot(assist);
        _lastAssistDisplacement = assist;
    }

    private void MoveControllerOrRoot(Vector3 displacement)
    {
        if (_playerRoot == null)
        {
            return;
        }

        if (_controller != null && _controller.enabled)
        {
            _controller.Move(displacement);
        }
        else
        {
            _playerRoot.position += displacement;
        }
    }

    private static Transform FindPlayerRoot(Transform cameraTransform)
    {
        Transform? movementRoot = null;
        Transform? namedRoot = null;

        for (Transform? current = cameraTransform; current != null; current = current.parent)
        {
            // The highest ancestor with a body or controller is normally the locomotion rig.
            if (current.GetComponent<Rigidbody>() != null
                || current.GetComponent<CharacterController>() != null)
            {
                movementRoot = current;
            }

            // Otherwise use the closest rig-like ancestor, not a far world container.
            if (namedRoot == null && HasPlayerName(current.name))
            {
                namedRoot = current;
            }
        }

        if (movementRoot != null)
        {
            return movementRoot;
        }

        if (namedRoot != null)
        {
            return namedRoot;
        }

        return cameraTransform.root;
    }

    private static Rigidbody? FindRigidbody(Transform root, Transform cameraTransform)
    {
        for (Transform? current = cameraTransform; current != null; current = current.parent)
        {
            Rigidbody? body = current.GetComponent<Rigidbody>();
            if (body != null)
            {
                return body;
            }

            if (ReferenceEquals(current, root))
            {
                break;
            }
        }

        Rigidbody? rootBody = root.GetComponent<Rigidbody>();
        return rootBody != null ? rootBody : root.GetComponentInParent<Rigidbody>();
    }

    private static CharacterController? FindController(Transform root, Transform cameraTransform)
    {
        for (Transform? current = cameraTransform; current != null; current = current.parent)
        {
            CharacterController? controller = current.GetComponent<CharacterController>();
            if (controller != null)
            {
                return controller;
            }

            if (ReferenceEquals(current, root))
            {
                break;
            }
        }

        CharacterController? rootController = root.GetComponent<CharacterController>();
        return rootController != null ? rootController : root.GetComponentInParent<CharacterController>();
    }

    private static bool HasPlayerName(string objectName)
    {
        string name = objectName.ToLowerInvariant();
        return name.Contains("player")
            || name.Contains("rig")
            || name.Contains("origin")
            || name.Contains("gorilla");
    }
}

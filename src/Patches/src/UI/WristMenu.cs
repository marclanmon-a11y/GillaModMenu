using System.Collections.Generic;
using System.Globalization;
using GillaModMenu.Input;
using UnityEngine;
using UnityEngine.Rendering;

namespace GillaModMenu.UI;

/// <summary>
/// A 3D panel that follows the left controller wrist. The left primary button
/// opens and closes it. A laser from the right controller selects buttons.
/// </summary>
internal sealed class WristMenu
{
    private const float PanelWidth = 0.28f;
    private const float PanelHeight = 0.36f;
    private const float ButtonWidth = 0.238f;
    private const float ButtonHeight = 0.048f;
    private const float PointerDistance = 3f;

    private static readonly Color BorderColor = new Color(0.36f, 0.62f, 1f, 1f);
    private static readonly Color PanelColor = new Color(0.045f, 0.06f, 0.095f, 0.97f);
    private static readonly Color DividerColor = new Color(0.25f, 0.36f, 0.55f, 1f);
    private static readonly Color TitleColor = new Color(1f, 1f, 1f, 1f);
    private static readonly Color HintColor = new Color(0.62f, 0.72f, 0.86f, 1f);
    private static readonly Color LaserIdleColor = new Color(0.65f, 0.82f, 1f, 0.55f);
    private static readonly Color LaserHoverColor = new Color(0.35f, 1f, 0.62f, 0.95f);

    private readonly ModSettings _settings;
    private readonly GameObject _root;
    private readonly List<MenuButton> _buttons = new List<MenuButton>();
    private readonly MenuButton _flyButton;
    private readonly MenuButton _lowGravityButton;
    private readonly MenuButton _speedBoostButton;
    private readonly MenuButton _sizeButton;
    private readonly LineRenderer _pointerLine;

    private bool _isOpen;
    private bool _pointerOverButton;
    private Vector3 _pointerHitPoint;

    public WristMenu(ModSettings settings)
    {
        _settings = settings;

        _root = new GameObject("GillaModMenu_WristRoot");
        _root.layer = UiFactory.UiLayer;
        UnityEngine.Object.DontDestroyOnLoad(_root);
        _root.SetActive(false);

        Transform panel = _root.transform;

        UiFactory.CreateVisualQuad(
            "Border",
            panel,
            new Vector3(0f, 0f, 0.002f),
            new Vector2(PanelWidth + 0.012f, PanelHeight + 0.012f),
            BorderColor);

        UiFactory.CreateVisualQuad(
            "Background",
            panel,
            new Vector3(0f, 0f, 0f),
            new Vector2(PanelWidth, PanelHeight),
            PanelColor);

        UiFactory.CreateVisualQuad(
            "TopAccent",
            panel,
            new Vector3(0f, 0.156f, -0.003f),
            new Vector2(ButtonWidth, 0.0035f),
            BorderColor);

        UiFactory.CreateLabel(
            panel,
            "Title",
            "GILLA MOD MENU",
            new Vector3(0f, 0.132f, -0.006f),
            0.026f,
            TitleColor);

        UiFactory.CreateLabel(
            panel,
            "Subtitle",
            "Left X: open / close",
            new Vector3(0f, 0.108f, -0.006f),
            0.0115f,
            HintColor);

        _flyButton = AddButton("FlyModeButton", 0.062f, ToggleFly);
        _lowGravityButton = AddButton("LowGravityButton", 0.006f, ToggleLowGravity);
        _speedBoostButton = AddButton("SpeedBoostButton", -0.050f, ToggleSpeedBoost);
        _sizeButton = AddButton("SizeChangerButton", -0.106f, CycleSize);

        UiFactory.CreateLabel(
            panel,
            "Footer1",
            "Point with your right hand. RT clicks.",
            new Vector3(0f, -0.145f, -0.006f),
            0.0095f,
            HintColor);

        UiFactory.CreateLabel(
            panel,
            "Footer2",
            "Hold RT off the menu to fly.",
            new Vector3(0f, -0.160f, -0.006f),
            0.0095f,
            HintColor);

        _pointerLine = BuildPointerLine();
        RefreshButtonLabels();
    }

    public bool IsOpen => _isOpen;
    public bool PointerOverButton => _isOpen && _pointerOverButton;

    public void Toggle()
    {
        SetOpen(!_isOpen);
    }

    public void Tick(Camera? camera)
    {
        if (!_isOpen)
        {
            return;
        }

        FollowLeftWrist(camera);
        UpdatePointer();

        float deltaTime = Time.unscaledDeltaTime;
        for (int i = 0; i < _buttons.Count; i++)
        {
            _buttons[i].Tick(deltaTime);
        }
    }

    public void FollowLeftWrist(Camera? camera)
    {
        if (!_isOpen || camera == null || !VrInput.IsReady)
        {
            return;
        }

        Transform head = camera.transform;
        Vector3 panelPosition = VrInput.LeftHandWorldPosition
            + head.up * 0.125f
            - head.forward * 0.015f;

        Vector3 toCamera = panelPosition - head.position;
        if (toCamera.sqrMagnitude < 0.0001f)
        {
            return;
        }

        _root.transform.position = panelPosition;
        _root.transform.rotation = Quaternion.LookRotation(toCamera.normalized, head.up);
    }

    public void Dispose()
    {
        if (_root != null)
        {
            UnityEngine.Object.Destroy(_root);
        }
    }

    private MenuButton AddButton(string name, float y, System.Action onClick)
    {
        MenuButton button = MenuButton.Create(
            name,
            _root.transform,
            new Vector3(0f, y, -0.006f),
            new Vector2(ButtonWidth, ButtonHeight),
            onClick);

        _buttons.Add(button);
        return button;
    }

    private LineRenderer BuildPointerLine()
    {
        GameObject lineObject = new GameObject("PointerLine");
        lineObject.layer = UiFactory.UiLayer;
        lineObject.transform.SetParent(_root.transform, false);

        LineRenderer line = lineObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.startWidth = 0.0035f;
        line.endWidth = 0.0018f;
        line.numCapVertices = 2;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.material = UiFactory.CreateMaterial(Color.white);
        line.startColor = LaserIdleColor;
        line.endColor = LaserIdleColor;
        line.enabled = false;
        return line;
    }

    private void SetOpen(bool open)
    {
        _isOpen = open;
        _root.SetActive(open);

        if (!open)
        {
            _pointerOverButton = false;
            _pointerLine.enabled = false;
            for (int i = 0; i < _buttons.Count; i++)
            {
                _buttons[i].SetHovered(false);
            }
        }
        else
        {
            RefreshButtonLabels();
        }

        VrInput.PulseLeft(0.35f, 0.04f);
    }

    private void UpdatePointer()
    {
        MenuButton? hoveredButton = null;
        _pointerOverButton = false;

        if (VrInput.IsReady)
        {
            Vector3 origin = VrInput.RightAimOrigin;
            Vector3 direction = VrInput.RightAimDirection.normalized;

            RaycastHit[] hits = Physics.RaycastAll(
                origin,
                direction,
                PointerDistance,
                UiFactory.UiLayerMask,
                QueryTriggerInteraction.Collide);

            float nearestDistance = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider hitCollider = hits[i].collider;
                if (hitCollider == null)
                {
                    continue;
                }

                MenuButton button = hitCollider.GetComponent<MenuButton>();
                if (button == null || hits[i].distance >= nearestDistance)
                {
                    continue;
                }

                nearestDistance = hits[i].distance;
                hoveredButton = button;
                _pointerOverButton = true;
                _pointerHitPoint = hits[i].point;
            }

            if (hoveredButton != null && VrInput.RightTriggerPressed)
            {
                hoveredButton.Click();
            }

            UpdatePointerLine(origin, direction);
        }
        else
        {
            _pointerLine.enabled = false;
        }

        for (int i = 0; i < _buttons.Count; i++)
        {
            _buttons[i].SetHovered(ReferenceEquals(_buttons[i], hoveredButton));
        }
    }

    private void UpdatePointerLine(Vector3 origin, Vector3 direction)
    {
        Vector3 end = _pointerOverButton ? _pointerHitPoint : origin + direction * 2f;
        Color color = _pointerOverButton ? LaserHoverColor : LaserIdleColor;

        _pointerLine.enabled = true;
        _pointerLine.SetPosition(0, origin);
        _pointerLine.SetPosition(1, end);
        _pointerLine.startColor = color;
        _pointerLine.endColor = color;
    }

    private void ToggleFly()
    {
        _settings.ToggleFly();
        RefreshButtonLabels();
    }

    private void ToggleLowGravity()
    {
        _settings.ToggleLowGravity();
        RefreshButtonLabels();
    }

    private void ToggleSpeedBoost()
    {
        _settings.ToggleSpeedBoost();
        RefreshButtonLabels();
    }

    private void CycleSize()
    {
        _settings.CycleSize();
        RefreshButtonLabels();
    }

    private void RefreshButtonLabels()
    {
        _flyButton.SetState(
            _settings.FlyEnabled,
            "Fly Mode [RT]: " + OnOff(_settings.FlyEnabled));

        _lowGravityButton.SetState(
            _settings.LowGravityEnabled,
            "Low Gravity: " + OnOff(_settings.LowGravityEnabled));

        _speedBoostButton.SetState(
            _settings.SpeedBoostEnabled,
            "Speed Boost: " + OnOff(_settings.SpeedBoostEnabled));

        string size = _settings.SizeScale.ToString("0.0#", CultureInfo.InvariantCulture);
        _sizeButton.SetState(
            _settings.SizePresetIndex != ModSettings.DefaultSizePreset,
            "Size Changer: " + size + "x");
    }

    private static string OnOff(bool value)
    {
        return value ? "ON" : "OFF";
    }
}

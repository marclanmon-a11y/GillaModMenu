using System;
using GillaModMenu.Input;
using UnityEngine;

namespace GillaModMenu.UI;

/// <summary>
/// A physical 3D button with a collider. The right-hand pointer ray clicks it.
/// </summary>
internal sealed class MenuButton : MonoBehaviour
{
    private static readonly Color IdleColor = new Color(0.105f, 0.13f, 0.19f, 0.96f);
    private static readonly Color IdleHoverColor = new Color(0.17f, 0.23f, 0.34f, 0.98f);
    private static readonly Color OnColor = new Color(0.08f, 0.42f, 0.30f, 0.97f);
    private static readonly Color OnHoverColor = new Color(0.12f, 0.58f, 0.41f, 0.98f);
    private static readonly Color LabelColor = new Color(0.90f, 0.93f, 0.98f, 1f);

    private Renderer? _background;
    private TextMesh? _label;
    private Action? _onClick;
    private Vector3 _backgroundSize;
    private bool _isOn;
    private bool _isHovered;
    private float _pressAnimation;

    public static MenuButton Create(
        string name,
        Transform parent,
        Vector3 localPosition,
        Vector2 size,
        Action onClick)
    {
        GameObject buttonObject = new GameObject(name);
        buttonObject.layer = UiFactory.UiLayer;
        buttonObject.transform.SetParent(parent, false);
        buttonObject.transform.localPosition = localPosition;
        buttonObject.transform.localRotation = Quaternion.identity;
        buttonObject.transform.localScale = Vector3.one;

        BoxCollider collider = buttonObject.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0f, -0.002f);
        collider.size = new Vector3(size.x, size.y, 0.02f);

        MenuButton button = buttonObject.AddComponent<MenuButton>();
        button.Build(size, onClick);
        return button;
    }

    public void SetState(bool isOn, string title)
    {
        _isOn = isOn;

        if (_label != null)
        {
            _label.text = title;
        }

        ApplyColors();
    }

    public void SetHovered(bool isHovered)
    {
        if (_isHovered == isHovered)
        {
            return;
        }

        _isHovered = isHovered;
        ApplyColors();
    }

    public void Click()
    {
        _onClick?.Invoke();
        _pressAnimation = 0.09f;
        VrInput.PulseRight(0.6f, 0.05f);
    }

    public void Tick(float deltaTime)
    {
        if (_background == null)
        {
            return;
        }

        if (_pressAnimation > 0f)
        {
            _pressAnimation = Mathf.Max(0f, _pressAnimation - deltaTime);
        }

        float scale = 1f + 0.035f * (_pressAnimation / 0.09f);
        _background.transform.localScale = _backgroundSize * scale;
    }

    private void Build(Vector2 size, Action onClick)
    {
        _onClick = onClick;
        _backgroundSize = new Vector3(size.x, size.y, 1f);

        GameObject background = UiFactory.CreateVisualQuad(
            "Background",
            transform,
            new Vector3(0f, 0f, -0.004f),
            size,
            IdleColor);
        _background = background.GetComponent<Renderer>();

        _label = UiFactory.CreateLabel(
            transform,
            "Label",
            string.Empty,
            new Vector3(0f, 0f, -0.009f),
            0.0185f,
            LabelColor);
    }

    private void ApplyColors()
    {
        if (_background != null)
        {
            Color color;
            if (_isOn)
            {
                color = _isHovered ? OnHoverColor : OnColor;
            }
            else
            {
                color = _isHovered ? IdleHoverColor : IdleColor;
            }

            _background.material.color = color;
        }

        if (_label != null)
        {
            _label.color = _isHovered
                ? Color.white
                : _isOn ? new Color(0.86f, 1f, 0.93f, 1f) : LabelColor;
        }
    }
}

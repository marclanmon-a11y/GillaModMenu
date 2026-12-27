using UnityEngine;

namespace GillaModMenu.UI;

/// <summary>
/// Builds mesh, material, and TextMesh objects for the world-space menu.
/// No Canvas or uGUI package is needed.
/// </summary>
internal static class UiFactory
{
    public const int UiLayer = 5;
    public const int UiLayerMask = 1 << UiLayer;

    private static Shader? _shader;
    private static Font? _font;

    public static GameObject CreateVisualQuad(
        string name,
        Transform parent,
        Vector3 localPosition,
        Vector2 size,
        Color color)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        quad.layer = UiLayer;

        Collider collider = quad.GetComponent<Collider>();
        if (collider != null)
        {
            UnityEngine.Object.Destroy(collider);
        }

        quad.transform.SetParent(parent, false);
        quad.transform.localPosition = localPosition;
        quad.transform.localRotation = Quaternion.identity;
        quad.transform.localScale = new Vector3(size.x, size.y, 1f);

        MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
        renderer.material = CreateMaterial(color);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        return quad;
    }

    public static TextMesh CreateLabel(
        Transform parent,
        string name,
        string text,
        Vector3 localPosition,
        float characterSize,
        Color color)
    {
        GameObject labelObject = new GameObject(name);
        labelObject.layer = UiLayer;
        labelObject.transform.SetParent(parent, false);
        labelObject.transform.localPosition = localPosition;
        labelObject.transform.localRotation = Quaternion.identity;
        labelObject.transform.localScale = Vector3.one;

        TextMesh label = labelObject.AddComponent<TextMesh>();
        Font? font = ResolveFont();
        if (font != null)
        {
            label.font = font;
        }

        label.fontSize = 64;
        label.characterSize = characterSize;
        label.lineSpacing = 1f;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.richText = false;
        label.color = color;
        label.text = text;

        return label;
    }

    public static Material CreateMaterial(Color color)
    {
        return new Material(ResolveShader())
        {
            color = color,
            renderQueue = 3000
        };
    }

    private static Shader ResolveShader()
    {
        if (_shader != null)
        {
            return _shader;
        }

        string[] candidates =
        {
            "Sprites/Default",
            "UI/Default",
            "Unlit/Transparent",
            "Unlit/Color",
            "Universal Render Pipeline/Unlit",
            "Standard"
        };

        for (int i = 0; i < candidates.Length && _shader == null; i++)
        {
            _shader = Shader.Find(candidates[i]);
        }

        if (_shader == null)
        {
            throw new System.InvalidOperationException("No usable shader was found for the wrist menu.");
        }

        return _shader;
    }

    private static Font? ResolveFont()
    {
        if (_font != null)
        {
            return _font;
        }

        // Unity 2022+ renamed the built-in Arial font asset to LegacyRuntime.ttf.
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null)
        {
            _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        if (_font == null)
        {
            _font = Font.CreateDynamicFontFromOSFont(
                new[] { "Arial", "Liberation Sans", "DejaVu Sans" },
                64);
        }

        return _font;
    }
}

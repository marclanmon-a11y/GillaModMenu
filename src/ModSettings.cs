namespace GillaModMenu;

/// <summary>
/// Shared feature state. The UI changes it and the movement code reads it.
/// </summary>
public sealed class ModSettings
{
    public static readonly float[] SizePresets = { 0.5f, 0.75f, 1.0f, 1.5f, 2.0f };

    public const int DefaultSizePreset = 2;
    public const float LowGravityScale = 0.25f;
    public const float SpeedMultiplier = 1.6f;

    public bool FlyEnabled { get; private set; }
    public bool LowGravityEnabled { get; private set; }
    public bool SpeedBoostEnabled { get; private set; }
    public int SizePresetIndex { get; private set; } = DefaultSizePreset;

    public float SizeScale => SizePresets[SizePresetIndex];

    public void ToggleFly()
    {
        FlyEnabled = !FlyEnabled;
    }

    public void ToggleLowGravity()
    {
        LowGravityEnabled = !LowGravityEnabled;
    }

    public void ToggleSpeedBoost()
    {
        SpeedBoostEnabled = !SpeedBoostEnabled;
    }

    public void CycleSize()
    {
        SizePresetIndex = (SizePresetIndex + 1) % SizePresets.Length;
    }
}

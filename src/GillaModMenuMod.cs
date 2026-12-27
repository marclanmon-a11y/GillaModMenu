using System;
using GillaModMenu.Input;
using GillaModMenu.Patches;
using GillaModMenu.UI;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(GillaModMenu.GillaModMenuMod), "Gilla Mod Menu", "1.0.0", "Buffy")]
[assembly: MelonGame(null, null)]

namespace GillaModMenu;

/// <summary>
/// MelonLoader entry point. Wires input, the wrist menu, and movement patches together.
/// </summary>
public sealed class GillaModMenuMod : MelonMod
{
    private readonly ModSettings _settings = new ModSettings();
    private WristMenu? _menu;
    private PlayerMovementPatches? _movement;
    private bool _uiFailed;

    public override void OnInitializeMelon()
    {
        MelonLogger.Msg("Gilla Mod Menu loaded. Press the left controller primary button (X) to open the wrist menu.");
    }

    public override void OnUpdate()
    {
        Camera? camera = Camera.main;
        VrInput.Refresh(camera);

        if (_menu == null && !_uiFailed)
        {
            if (camera == null || !VrInput.IsReady)
            {
                return;
            }

            try
            {
                _menu = new WristMenu(_settings);
                _movement = new PlayerMovementPatches(
                    _settings,
                    () => _menu != null && _menu.PointerOverButton);
            }
            catch (Exception exception)
            {
                _uiFailed = true;
                _menu = null;
                _movement = null;
                MelonLogger.Error("Gilla Mod Menu could not build the wrist menu: " + exception);
                return;
            }
        }

        if (_menu == null)
        {
            return;
        }

        if (VrInput.LeftPrimaryPressed)
        {
            _menu.Toggle();
        }

        if (_menu.IsOpen)
        {
            _menu.Tick(camera);
        }

        _movement?.Tick(Time.deltaTime);
    }

    public override void OnLateUpdate()
    {
        if (_menu != null && _menu.IsOpen)
        {
            _menu.FollowLeftWrist(Camera.main);
        }
    }

    public override void OnFixedUpdate()
    {
        _movement?.FixedTick(Time.fixedDeltaTime);
    }

    public override void OnApplicationQuit()
    {
        _movement?.Restore();
        _movement = null;
        _menu?.Dispose();
        _menu = null;
    }
}

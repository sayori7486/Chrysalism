using Godot;

public partial class MobileControls : CanvasLayer
{
    private VirtualJoystick _joystick = null!;
    private Button _pauseButton = null!;
    private TouchScreenButton _pauseTouchButton = null!;
    private TouchScreenButton _objectivesTouchButton = null!;
    private TouchScreenButton _ultimateTouchButton = null!;
    private Texture2D _ultimateReadyTexture = null!;
    private Texture2D _ultimateUnavailableTexture = null!;
    private Player _player = null!;

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
        Visible = IsAndroid();
    }

    public override void _Ready()
    {
        UpdateVisibility();

        _joystick = GetNode<VirtualJoystick>("VirtualJoystick");
        _pauseButton = GetNode<Button>("PauseButton");
        _pauseTouchButton = GetNode<TouchScreenButton>("PauseTouchButton");
        _objectivesTouchButton = GetNode<TouchScreenButton>("ObjectivesTouchButton");
        _ultimateTouchButton = GetNode<TouchScreenButton>("TouchScreenButton3");
        _ultimateReadyTexture = _ultimateTouchButton.TextureNormal;
        _ultimateUnavailableTexture = _ultimateTouchButton.TexturePressed;

        _player = GetTree().GetFirstNodeInGroup("player") as Player;
        if (_player == null)
        {
            GD.PushError("MobileControls could not find the player ultimate source.");
            return;
        }

        _pauseButton.Pressed += RequestPauseMenuOpen;
        _pauseTouchButton.Pressed += RequestPauseMenuOpen;
        _objectivesTouchButton.Pressed += RequestObjectiveOverlayToggle;
        _player.UltimateChargeChanged += OnUltimateChargeChanged;
        UpdateUltimateButton(_player.IsUltimateReady);
        UpdateVisibility();
    }

    public override void _Process(double delta)
    {
        UpdateVisibility();
    }

    private void RequestPauseMenuOpen()
    {
        CallDeferred(nameof(OpenPauseMenu));
    }

    private void OpenPauseMenu()
    {
        GetNode<PauseMenu>("/root/PauseMenu").OpenPauseMenuFromTouch();
    }

    private void RequestObjectiveOverlayToggle()
    {
        CallDeferred(nameof(ToggleObjectiveOverlay));
    }

    private void OnUltimateChargeChanged(int hits)
    {
        UpdateUltimateButton(_player.IsUltimateReady);
    }

    private void UpdateUltimateButton(bool isReady)
    {
        Texture2D texture = isReady ? _ultimateReadyTexture : _ultimateUnavailableTexture;
        _ultimateTouchButton.TextureNormal = texture;
        _ultimateTouchButton.TexturePressed = texture;
    }

    private void ToggleObjectiveOverlay()
    {
        InventoryHUD inventoryHud =
            GetTree().GetFirstNodeInGroup("inventory_hud") as InventoryHUD;
        if (inventoryHud == null)
        {
            GD.PushError("MobileControls could not find the inventory HUD.");
            return;
        }

        inventoryHud.ToggleObjectiveOverlay();
    }

    private void UpdateVisibility()
    {
        bool shouldBeVisible = IsAndroid() && !GetTree().Paused;
        bool wasVisible = Visible;
        Visible = shouldBeVisible;

        foreach (Node child in GetChildren())
        {
            if (child is CanvasItem canvasItem)
            {
                canvasItem.Visible = shouldBeVisible;
            }
        }

        if (wasVisible && !shouldBeVisible)
        {
            _joystick?.CancelInput();
        }
    }

    private static bool IsAndroid()
    {
        return OS.GetName() == "Android" || OS.HasFeature("android");
    }
}
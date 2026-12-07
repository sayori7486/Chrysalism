using Godot;

public partial class MobileControls : CanvasLayer
{
    private VirtualJoystick _joystick = null!;
    private Button _pauseButton = null!;
    private TouchScreenButton _pauseTouchButton = null!;
    private TouchScreenButton _objectivesTouchButton = null!;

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
        _pauseButton.Pressed += RequestPauseMenuOpen;
        _pauseTouchButton.Pressed += RequestPauseMenuOpen;
        _objectivesTouchButton.Pressed += RequestObjectiveOverlayToggle;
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
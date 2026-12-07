using Godot;

public partial class PauseMenu : CanvasLayer
{
	private const string MainMenuScenePath = "res://Scenes/menu.tscn";
	private const string SettingsPath = "user://settings.cfg";
	private const string MasterBusName = "Master";

	private Control _pauseButtons = null!;
	private Button _optionsButton = null!;
	private Button _mainMenuButton = null!;
	private Button _continueButton = null!;
	private PanelContainer _optionsPanel = null!;
	private Sprite2D _background = null!;
	private HSlider _masterVolumeSlider = null!;
	private Label _masterVolumeValue = null!;
	private CheckButton _fullscreenToggle = null!;
	private Button _optionsBackButton = null!;
	private readonly ConfigFile _settings = new();
	private Window.ModeEnum _windowedMode = Window.ModeEnum.Maximized;
	private int _masterBusIndex;
	private bool _isOpen;

	public override void _EnterTree()
	{
		ProcessMode = ProcessModeEnum.Always;
	}

	public override void _Ready()
	{
		Visible = false;
		_pauseButtons = GetNode<Control>("PauseButtons");
		_optionsButton = GetNode<Button>("PauseButtons/OptionsButton");
		_mainMenuButton = GetNode<Button>("PauseButtons/MainMenuButton");
		_continueButton = GetNode<Button>("PauseButtons/ContinueButton");
		_optionsPanel = GetNode<PanelContainer>("OptionsPanel");
		_background = GetNode<Sprite2D>("Background");
		_masterVolumeSlider = GetNode<HSlider>("OptionsPanel/Contents/VolumeRow/MasterVolume");
		_masterVolumeValue = GetNode<Label>("OptionsPanel/Contents/VolumeRow/VolumeValue");
		_fullscreenToggle = GetNode<CheckButton>("OptionsPanel/Contents/FullscreenToggle");
		_optionsBackButton = GetNode<Button>("OptionsPanel/Contents/BackButton");

		_masterBusIndex = AudioServer.GetBusIndex(MasterBusName);
		if (_masterBusIndex < 0)
		{
			GD.PushError($"PauseMenu could not find the '{MasterBusName}' audio bus.");
		}

		_windowedMode = GetWindow().Mode;
		if (_windowedMode == Window.ModeEnum.Fullscreen)
		{
			_windowedMode = Window.ModeEnum.Maximized;
		}

		LoadSettings();
		_optionsButton.Pressed += OpenOptions;
		_mainMenuButton.Pressed += ReturnToMainMenu;
		_continueButton.Pressed += ClosePauseMenu;
		_optionsBackButton.Pressed += CloseOptions;
		_masterVolumeSlider.ValueChanged += OnMasterVolumeChanged;
		_fullscreenToggle.Toggled += OnFullscreenToggled;
	}

	public override void _UnhandledKeyInput(InputEvent @event)
	{
		if (@event is not InputEventKey key
			|| key.Keycode != Key.Escape
			|| !key.Pressed
			|| key.Echo)
		{
			return;
		}

		if (_isOpen)
		{
			if (_optionsPanel.Visible)
			{
				CloseOptions();
			}
			else
			{
				ClosePauseMenu();
			}

			GetViewport().SetInputAsHandled();
			return;
		}

		if (GetTree().Paused || !CanPauseCurrentScene())
		{
			return;
		}

		OpenPauseMenu();
		GetViewport().SetInputAsHandled();
	}

	public override void _Input(InputEvent @event)
	{
		if (OS.GetName() != "Android"
			|| !_isOpen
			|| @event is not InputEventScreenTouch touch
			|| !touch.Pressed)
		{
			return;
		}

		if (!GetPausePanelBounds().HasPoint(touch.Position))
		{
			GetViewport().SetInputAsHandled();
			ClosePauseMenu();
		}
	}

	private bool CanPauseCurrentScene()
	{
		string scenePath = GetTree().CurrentScene?.SceneFilePath ?? string.Empty;
		return scenePath.Length > 0
			&& scenePath != MainMenuScenePath
			&& !scenePath.EndsWith("/game_over.tscn")
			&& !scenePath.EndsWith("/final_scene.tscn")
			&& !scenePath.EndsWith("/creditos.tscn")
			&& !scenePath.EndsWith("/cutscene1.tscn");
	}

	public void OpenPauseMenuFromTouch()
	{
		if (_isOpen || GetTree().Paused || !CanPauseCurrentScene())
		{
			return;
		}

		OpenPauseMenu();
	}

	private Rect2 GetPausePanelBounds()
	{
		Rect2 backgroundRect = _background.GetRect();
		Transform2D backgroundTransform = _background.GetGlobalTransformWithCanvas();
		Vector2 topLeft = backgroundTransform * backgroundRect.Position;
		Vector2 bottomRight = backgroundTransform * (backgroundRect.Position + backgroundRect.Size);
		Rect2 bounds = new(topLeft, bottomRight - topLeft);

		return bounds.Merge(
			_optionsPanel.Visible ? _optionsPanel.GetGlobalRect() : _pauseButtons.GetGlobalRect()
		);
	}

	private void OpenPauseMenu()
	{
		_isOpen = true;
		Visible = true;
		_pauseButtons.Visible = true;
		_optionsPanel.Visible = false;
		GetTree().Paused = true;
		_optionsButton.GrabFocus();
	}

	private void ClosePauseMenu()
	{
		_isOpen = false;
		Visible = false;
		GetTree().Paused = false;
	}

	public void CloseForDeveloperSceneChange()
	{
		if (!OS.IsDebugBuild())
		{
			return;
		}

		_isOpen = false;
		_optionsPanel.Visible = false;
		_pauseButtons.Visible = true;
		Visible = false;
		GetTree().Paused = false;
	}

	private void OpenOptions()
	{
		_pauseButtons.Visible = false;
		_optionsPanel.Visible = true;
		_masterVolumeSlider.GrabFocus();
	}

	private void CloseOptions()
	{
		_optionsPanel.Visible = false;
		_pauseButtons.Visible = true;
		_optionsButton.GrabFocus();
	}

	private void ReturnToMainMenu()
	{
		GetNode<SaveManager>("/root/SaveManager").SaveCurrentCheckpoint();
		ClosePauseMenu();
		Error error = GetTree().ChangeSceneToFile(MainMenuScenePath);
		if (error == Error.Ok)
		{
			return;
		}

		GD.PushError($"PauseMenu could not open the main menu '{MainMenuScenePath}': {error}");
		OpenPauseMenu();
	}

	private void LoadSettings()
	{
		Error loadError = _settings.Load(SettingsPath);
		if (loadError != Error.Ok && loadError != Error.FileNotFound)
		{
			GD.PushWarning($"Could not load menu settings '{SettingsPath}': {loadError}");
		}

		double savedVolume = _settings.GetValue("audio", "master_volume", 100.0).AsDouble();
		double volume = Mathf.Clamp((float)savedVolume, 0.0f, 100.0f);
		_masterVolumeSlider.Value = volume;
		_masterVolumeValue.Text = $"{Mathf.RoundToInt((float)volume)}%";
		ApplyMasterVolume((float)volume);

		bool fullscreen = _settings.GetValue("display", "fullscreen", false).AsBool();
		_fullscreenToggle.ButtonPressed = fullscreen;
		if (fullscreen)
		{
			GetWindow().Mode = Window.ModeEnum.Fullscreen;
		}
	}

	private void OnMasterVolumeChanged(double value)
	{
		float volume = Mathf.Clamp((float)value, 0.0f, 100.0f);
		_masterVolumeValue.Text = $"{Mathf.RoundToInt(volume)}%";
		ApplyMasterVolume(volume);
		_settings.SetValue("audio", "master_volume", volume);
		SaveSettings();
	}

	private void ApplyMasterVolume(float volumePercent)
	{
		if (_masterBusIndex < 0)
		{
			return;
		}

		float linearVolume = volumePercent / 100.0f;
		float volumeDb = linearVolume <= 0.0001f ? -80.0f : Mathf.LinearToDb(linearVolume);
		AudioServer.SetBusVolumeDb(_masterBusIndex, volumeDb);
	}

	private void OnFullscreenToggled(bool fullscreen)
	{
		if (fullscreen)
		{
			if (GetWindow().Mode != Window.ModeEnum.Fullscreen)
			{
				_windowedMode = GetWindow().Mode;
			}

			GetWindow().Mode = Window.ModeEnum.Fullscreen;
		}
		else if (GetWindow().Mode == Window.ModeEnum.Fullscreen)
		{
			GetWindow().Mode = _windowedMode;
		}

		_settings.SetValue("display", "fullscreen", fullscreen);
		SaveSettings();
	}

	private void SaveSettings()
	{
		Error saveError = _settings.Save(SettingsPath);
		if (saveError != Error.Ok)
		{
			GD.PushError($"Could not save menu settings '{SettingsPath}': {saveError}");
		}
	}
}

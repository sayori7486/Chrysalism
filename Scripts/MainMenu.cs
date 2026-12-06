using Godot;

public partial class MainMenu : Control
{
	private const string MenuMusicPath = "res://Music/Evans Full.wav";
	private const string SettingsPath = "user://settings.cfg";
	private const int SaveSlotCount = 3;
	private const float MusicFadeDuration = 1.0f;
	private const float SelectionPadding = 1.0f;
	private const string MasterBusName = "Master";

	private TextureButton _playButton = null!;
	private TextureButton _optionsButton = null!;
	private TextureButton _quitButton = null!;
	private Button _creditsButton = null!;
	private Button[] _saveSlotButtons = null!;
	private Button[] _deleteSlotButtons = null!;
	private Button _saveSlotsBackButton = null!;
	private Panel _selectionOutline = null!;
	private VBoxContainer _menuButtons = null!;
	private PanelContainer _optionsPanel = null!;
	private PanelContainer _creditsPanel = null!;
	private PanelContainer _saveSlotsPanel = null!;
	private Label _saveSlotStatus = null!;
	private HSlider _masterVolumeSlider = null!;
	private Label _masterVolumeValue = null!;
	private CheckButton _fullscreenToggle = null!;
	private Button _backButton = null!;
	private Button _creditsBackButton = null!;
	private ColorRect _transitionFade = null!;
	private readonly ConfigFile _settings = new();
	private Window.ModeEnum _windowedMode = Window.ModeEnum.Maximized;
	private int _masterBusIndex;
	private bool _startTransitioning;
	private bool _suppressSelectionOutline;

	public override void _Ready()
	{
		_playButton = GetNode<TextureButton>("MenuButtons/PlayButton");
		_optionsButton = GetNode<TextureButton>("MenuButtons/OptionsButton");
		_quitButton = GetNode<TextureButton>("MenuButtons/QuitButton");
		_creditsButton = GetNode<Button>("OptionsPanel/Contents/CreditsButton");
		_saveSlotButtons =
		[
			GetNode<Button>("SaveSlotsPanel/Contents/Slots/Slot1/SlotControl/SlotButton"),
			GetNode<Button>("SaveSlotsPanel/Contents/Slots/Slot2/SlotControl/SlotButton"),
			GetNode<Button>("SaveSlotsPanel/Contents/Slots/Slot3/SlotControl/SlotButton"),
		];
		_deleteSlotButtons =
		[
			GetNode<Button>("SaveSlotsPanel/Contents/Slots/Slot1/SlotControl/DeleteButton"),
			GetNode<Button>("SaveSlotsPanel/Contents/Slots/Slot2/SlotControl/DeleteButton"),
			GetNode<Button>("SaveSlotsPanel/Contents/Slots/Slot3/SlotControl/DeleteButton"),
		];
		_saveSlotsBackButton = GetNode<Button>("SaveSlotsPanel/Contents/Actions/BackButton");
		_selectionOutline = GetNode<Panel>("SelectionOutline");
		_menuButtons = GetNode<VBoxContainer>("MenuButtons");
		_optionsPanel = GetNode<PanelContainer>("OptionsPanel");
		_creditsPanel = GetNode<PanelContainer>("CreditsPanel");
		_saveSlotsPanel = GetNode<PanelContainer>("SaveSlotsPanel");
		_saveSlotStatus = GetNode<Label>("SaveSlotsPanel/Contents/Status");
		_masterVolumeSlider = GetNode<HSlider>("OptionsPanel/Contents/VolumeRow/MasterVolume");
		_masterVolumeValue = GetNode<Label>("OptionsPanel/Contents/VolumeRow/VolumeValue");
		_fullscreenToggle = GetNode<CheckButton>("OptionsPanel/Contents/FullscreenToggle");
		_backButton = GetNode<Button>("OptionsPanel/Contents/BackButton");
		_creditsBackButton = GetNode<Button>("CreditsPanel/Contents/BackButton");
		_transitionFade = GetNode<ColorRect>("TransitionFade");

		_masterBusIndex = AudioServer.GetBusIndex(MasterBusName);
		if (_masterBusIndex < 0)
		{
			GD.PushError($"MainMenu could not find the '{MasterBusName}' audio bus.");
		}

		_windowedMode = GetWindow().Mode;
		if (_windowedMode == Window.ModeEnum.Fullscreen)
		{
			_windowedMode = Window.ModeEnum.Maximized;
		}

		LoadSettings();
		_ = GetNode<MusicManager>("/root/MusicManager")
			.TransitionToTrack(MenuMusicPath, MusicFadeDuration);
		ConnectSignals();
		CallDeferred(nameof(FocusPlayButton));
	}

	public override void _UnhandledKeyInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("ui_cancel"))
		{
			return;
		}

		if (_creditsPanel.Visible)
		{
			CloseCredits();
		}
		else if (_saveSlotsPanel.Visible)
		{
			CloseSaveSlots();
		}
		else if (_optionsPanel.Visible)
		{
			CloseOptions();
		}
		else
		{
			return;
		}

		GetViewport().SetInputAsHandled();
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

	private void ConnectSignals()
	{
		_playButton.Pressed += OpenSaveSlots;
		_optionsButton.Pressed += OpenOptions;
		_quitButton.Pressed += QuitGame;
		_creditsButton.Pressed += OpenCredits;
		_backButton.Pressed += CloseOptions;
		_creditsBackButton.Pressed += CloseCredits;
		_saveSlotsBackButton.Pressed += CloseSaveSlots;
		_masterVolumeSlider.ValueChanged += OnMasterVolumeChanged;
		_fullscreenToggle.Toggled += OnFullscreenToggled;

		for (int slot = 0; slot < SaveSlotCount; slot++)
		{
			int slotIndex = slot;
			_saveSlotButtons[slot].Pressed += () => OnSaveSlotPressed(slotIndex);
			_deleteSlotButtons[slot].Pressed += () => DeleteSaveSlot(slotIndex);
		}

		_playButton.FocusEntered += () => OnMenuButtonFocused(_playButton);
		_optionsButton.FocusEntered += () => OnMenuButtonFocused(_optionsButton);
		_quitButton.FocusEntered += () => OnMenuButtonFocused(_quitButton);
		_playButton.MouseEntered += () => SelectMenuButton(_playButton);
		_optionsButton.MouseEntered += () => SelectMenuButton(_optionsButton);
		_quitButton.MouseEntered += () => SelectMenuButton(_quitButton);
	}

	private void FocusPlayButton()
	{
		_suppressSelectionOutline = true;
		_playButton.GrabFocus();
		_suppressSelectionOutline = false;
		_selectionOutline.Visible = false;
	}

	private void OnMenuButtonFocused(Control selectedButton)
	{
		if (!_suppressSelectionOutline)
		{
			UpdateSelectionOutline(selectedButton);
		}
	}

	private void SelectMenuButton(Control selectedButton)
	{
		selectedButton.GrabFocus();
		UpdateSelectionOutline(selectedButton);
	}

	private void UpdateSelectionOutline(Control selectedButton)
	{
		Rect2 buttonRect = selectedButton.GetGlobalRect();
		_selectionOutline.GlobalPosition = buttonRect.Position - new Vector2(SelectionPadding, SelectionPadding);
		_selectionOutline.Size = buttonRect.Size + new Vector2(SelectionPadding * 2.0f, SelectionPadding * 2.0f);
		_selectionOutline.Visible = true;
	}

	private void OpenSaveSlots()
	{
		_menuButtons.Visible = false;
		_selectionOutline.Visible = false;
		_optionsPanel.Visible = false;
		_creditsPanel.Visible = false;
		_saveSlotsPanel.Visible = true;
		_saveSlotStatus.Text = "Selecione um slot para continuar ou criar um save.";
		RefreshSaveSlots();

		_saveSlotButtons[0].GrabFocus();
	}

	private void RefreshSaveSlots()
	{
		SaveManager saveManager = GetNode<SaveManager>("/root/SaveManager");
		for (int slot = 0; slot < SaveSlotCount; slot++)
		{
			bool hasSave = saveManager.HasSave(slot);
			_saveSlotButtons[slot].Text = hasSave
				? $"Slot {slot + 1}\nContinuar"
				: "+";
			_deleteSlotButtons[slot].Visible = hasSave;
			_deleteSlotButtons[slot].Disabled = !hasSave;
		}
	}

	private void OnSaveSlotPressed(int slot)
	{
		SaveManager saveManager = GetNode<SaveManager>("/root/SaveManager");
		StartSelectedGame(slot, continueExisting: saveManager.HasSave(slot));
	}

	private void DeleteSaveSlot(int slot)
	{
		SaveManager saveManager = GetNode<SaveManager>("/root/SaveManager");
		if (!saveManager.DeleteSave(slot))
		{
			_saveSlotStatus.Text = $"Não foi possível apagar o Slot {slot + 1}.";
			return;
		}

		RefreshSaveSlots();
		_saveSlotStatus.Text = $"Slot {slot + 1} apagado.";
	}

	private async void StartSelectedGame(int slot, bool continueExisting)
	{
		if (_startTransitioning || slot < 0 || slot >= SaveSlotCount)
		{
			return;
		}

		_startTransitioning = true;
		SaveSettings();
		_menuButtons.Visible = false;
		_selectionOutline.Visible = false;
		SetSaveSelectionEnabled(false);
		_transitionFade.Visible = true;

		Tween fadeOut = CreateTween();
		fadeOut.TweenProperty(_transitionFade, "color:a", 1.0f, 0.8f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
		await ToSignal(fadeOut, Tween.SignalName.Finished);

		SaveManager saveManager = GetNode<SaveManager>("/root/SaveManager");
		bool success = continueExisting
			? saveManager.ContinueGame(slot)
			: saveManager.StartNewGame(slot);
		if (success)
		{
			return;
		}

		_startTransitioning = false;
		SetSaveSelectionEnabled(true);
		RefreshSaveSlots();
		Tween fadeIn = CreateTween();
		fadeIn.TweenProperty(_transitionFade, "color:a", 0.0f, 0.3f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
		await ToSignal(fadeIn, Tween.SignalName.Finished);
		_transitionFade.Visible = false;
	}

	private void SetSaveSelectionEnabled(bool enabled)
	{
		foreach (Button slotButton in _saveSlotButtons)
		{
			slotButton.Disabled = !enabled;
		}

		foreach (Button deleteButton in _deleteSlotButtons)
		{
			deleteButton.Disabled = !enabled || !deleteButton.Visible;
		}

		_saveSlotsBackButton.Disabled = !enabled;
	}

	private void CloseSaveSlots()
	{
		_saveSlotsPanel.Visible = false;
		_menuButtons.Visible = true;
		_suppressSelectionOutline = true;
		_playButton.GrabFocus();
		_suppressSelectionOutline = false;
		_selectionOutline.Visible = false;
	}

	private void OpenOptions()
	{
		_menuButtons.Visible = false;
		_selectionOutline.Visible = false;
		_optionsPanel.Visible = true;
		_masterVolumeSlider.GrabFocus();
	}

	private void OpenCredits()
	{
		_optionsPanel.Visible = false;
		_creditsPanel.Visible = true;
		_creditsBackButton.GrabFocus();
	}

	private void CloseCredits()
	{
		_creditsPanel.Visible = false;
		_optionsPanel.Visible = true;
		_creditsButton.GrabFocus();
	}

	private void CloseOptions()
	{
		SaveSettings();
		_creditsPanel.Visible = false;
		_optionsPanel.Visible = false;
		_menuButtons.Visible = true;
		_optionsButton.GrabFocus();
	}

	private void QuitGame()
	{
		SaveSettings();
		GetTree().Quit();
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

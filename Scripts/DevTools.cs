using System;
using Godot;

public partial class DevTools : CanvasLayer
{
	private const string BossArenaScenePath = "res://Scenes/outside_dark.tscn";

	private static readonly (string Label, string Path)[] TestScenes =
	[
		("Menu principal", "res://Scenes/menu.tscn"),
		("Prólogo", "res://Scenes/prologue.tscn"),
		("Quarto da Penny", "res://Scenes/penny's_room.tscn"),
		("Fase externa", "res://Scenes/outside.tscn"),
		("Castelo", "res://Scenes/castle.tscn"),
		("Fase escura", "res://Scenes/outside_dark.tscn"),
		("Cutscene", "res://Scenes/cutscene1.tscn"),
		("Final", "res://Scenes/final_scene.tscn"),
		("Game over", "res://Scenes/game_over.tscn"),
	];

	private PanelContainer _panel = null!;
	private VBoxContainer _actions = null!;
	private Label _status = null!;
	private OptionButton _sceneSelector = null!;
	private SpinBox _xCoordinate = null!;
	private SpinBox _yCoordinate = null!;
	private CheckButton _godModeToggle = null!;
	private CheckButton _infiniteStaminaToggle = null!;
	private bool _godModeEnabled;
	private bool _infiniteStaminaEnabled;
	private bool _pauseBeforeOpen;
	private ulong _lastAppliedPlayerId;

	public override void _EnterTree()
	{
		if (!OS.IsDebugBuild())
		{
			ProcessMode = ProcessModeEnum.Disabled;
			Visible = false;
			return;
		}

		ProcessMode = ProcessModeEnum.Always;
		Layer = 200;
	}

	public override void _Ready()
	{
		if (!OS.IsDebugBuild())
		{
			Visible = false;
			return;
		}

		BuildInterface();
	}

	public override void _Input(InputEvent @event)
	{
		if (!OS.IsDebugBuild() || @event is not InputEventKey key || !key.Pressed || key.Echo)
		{
			return;
		}

		if (key.Keycode == Key.F3)
		{
			if (_panel.Visible)
			{
				ClosePanel();
			}
			else
			{
				OpenPanel();
			}

			GetViewport().SetInputAsHandled();
			return;
		}

		if (_panel.Visible && key.Keycode == Key.Escape)
		{
			ClosePanel();
			GetViewport().SetInputAsHandled();
		}
	}

	public override void _Process(double delta)
	{
		if (OS.IsDebugBuild())
		{
			ApplyDebugPlayerState();
		}
	}

	private void BuildInterface()
	{
		_panel = new PanelContainer
		{
			Position = new Vector2(4.0f, 4.0f),
			Size = new Vector2(312.0f, 172.0f),
			CustomMinimumSize = new Vector2(312.0f, 172.0f),
			Visible = false,
		};
		_panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
		AddChild(_panel);

		var layout = new VBoxContainer();
		_panel.AddChild(layout);

		var header = new HBoxContainer();
		layout.AddChild(header);
		var title = new Label
		{
			Text = "FERRAMENTAS DE DESENVOLVEDOR",
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		SetFontSize(title, 8);
		header.AddChild(title);
		Button closeButton = CreateButton("X", ClosePanel);
		header.AddChild(closeButton);

		var scroll = new ScrollContainer
		{
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		layout.AddChild(scroll);
		_actions = new VBoxContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		scroll.AddChild(_actions);

		AddSection("JOGADOR");
		_godModeToggle = new CheckButton
		{
			Text = "Invencibilidade",
			ButtonPressed = false,
		};
		SetFontSize(_godModeToggle, 8);
		_godModeToggle.Toggled += OnGodModeToggled;
		_actions.AddChild(_godModeToggle);

		_infiniteStaminaToggle = new CheckButton
		{
			Text = "Stamina infinita",
			ButtonPressed = false,
		};
		SetFontSize(_infiniteStaminaToggle, 8);
		_infiniteStaminaToggle.Toggled += OnInfiniteStaminaToggled;
		_actions.AddChild(_infiniteStaminaToggle);
		AddButton(_actions, "Restaurar vida e stamina", RefillPlayer);
		AddButton(_actions, "Carregar ultimate", ChargeUltimate);

		AddSection("SPAWN DE TESTE");
		var spawnRow = new HBoxContainer();
		_actions.AddChild(spawnRow);
		AddButton(spawnRow, "Slime", SpawnSlime);
		AddButton(spawnRow, "Kenopsia", SpawnBoss);
		AddSection("ITENS DE TESTE");
		var itemRow = new HBoxContainer();
		_actions.AddChild(itemRow);
		AddButton(itemRow, "Dano", () => SpawnCollectible(Collectible.EffectType.DamageBoost));
		AddButton(itemRow, "Veloc.", () => SpawnCollectible(Collectible.EffectType.SpeedBoost));
		AddButton(itemRow, "Vida", () => SpawnCollectible(Collectible.EffectType.HealthIncrease));
		var secondItemRow = new HBoxContainer();
		_actions.AddChild(secondItemRow);
		AddButton(secondItemRow, "Lento", () => SpawnCollectible(Collectible.EffectType.Slowdown));
		AddButton(secondItemRow, "Rainbow", () => SpawnCollectible(Collectible.EffectType.Rainbow));

		AddSection("ONDAS");
		var waveRow = new HBoxContainer();
		_actions.AddChild(waveRow);
		AddButton(waveRow, "Onda 1", () => RestartAtWave(1));
		AddButton(waveRow, "Onda 2", () => RestartAtWave(2));
		AddButton(waveRow, "Onda 3", () => RestartAtWave(3));
		AddButton(_actions, "Ir direto ao chefe", GoDirectlyToBoss);

		AddSection("CENAS E TELEPORTE");
		var sceneRow = new HBoxContainer();
		_actions.AddChild(sceneRow);
		_sceneSelector = new OptionButton
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		foreach ((string label, string _) in TestScenes)
		{
			_sceneSelector.AddItem(label);
		}

		SetFontSize(_sceneSelector, 8);
		sceneRow.AddChild(_sceneSelector);
		AddButton(sceneRow, "Ir", ChangeToSelectedScene);

		var coordinatesRow = new HBoxContainer();
		_actions.AddChild(coordinatesRow);
		_xCoordinate = CreateCoordinateInput();
		_yCoordinate = CreateCoordinateInput();
		coordinatesRow.AddChild(CreateSmallLabel("X"));
		coordinatesRow.AddChild(_xCoordinate);
		coordinatesRow.AddChild(CreateSmallLabel("Y"));
		coordinatesRow.AddChild(_yCoordinate);
		AddButton(coordinatesRow, "Teleportar", TeleportPlayer);

		AddSection("DIÁLOGOS E CUTSCENES");
		var sequenceRow = new HBoxContainer();
		_actions.AddChild(sequenceRow);
		AddButton(sequenceRow, "Iniciar diálogo", StartDialogue);
		AddButton(sequenceRow, "Pular diálogo", SkipDialogue);
		AddButton(_actions, "Pular prólogo/cutscene", SkipSequence);

		_status = new Label
		{
			Text = "F3 abre/fecha; Esc fecha o painel.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			CustomMinimumSize = new Vector2(0.0f, 12.0f),
		};
		SetFontSize(_status, 7);
		layout.AddChild(_status);
	}

	private void AddSection(string text)
	{
		var label = new Label { Text = text };
		SetFontSize(label, 8);
		_actions.AddChild(label);
	}

	private void AddButton(Node parent, string text, Action action)
	{
		parent.AddChild(CreateButton(text, action));
	}

	private Button CreateButton(string text, Action action)
	{
		var button = new Button
		{
			Text = text,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		SetFontSize(button, 8);
		button.Pressed += action;
		return button;
	}

	private static Label CreateSmallLabel(string text)
	{
		var label = new Label { Text = text };
		SetFontSize(label, 8);
		return label;
	}

	private static SpinBox CreateCoordinateInput()
	{
		var spinBox = new SpinBox
		{
			MinValue = -10000.0,
			MaxValue = 10000.0,
			Step = 16.0,
			CustomMinimumSize = new Vector2(58.0f, 0.0f),
		};
		SetFontSize(spinBox, 8);
		return spinBox;
	}

	private static void SetFontSize(Control control, int size)
	{
		control.AddThemeFontSizeOverride("font_size", size);
	}

	private void OpenPanel()
	{
		_pauseBeforeOpen = GetTree().Paused;
		_panel.Visible = true;
		GetTree().Paused = true;
	}

	private void ClosePanel()
	{
		if (_panel == null || !_panel.Visible)
		{
			return;
		}

		_panel.Visible = false;
		GetTree().Paused = _pauseBeforeOpen;
	}

	private void PrepareForSceneChange()
	{
		ClosePanelWithoutRestoringPause();
		GetNode<PauseMenu>("/root/PauseMenu").CloseForDeveloperSceneChange();
		GetTree().Paused = false;
	}

	private void ClosePanelWithoutRestoringPause()
	{
		if (_panel != null)
		{
			_panel.Visible = false;
		}
	}

	private void SetStatus(string message)
	{
		_status.Text = message;
	}

	private void ApplyDebugPlayerState()
	{
		if (GetTree().GetFirstNodeInGroup("player") is not Player player)
		{
			_lastAppliedPlayerId = 0;
			return;
		}

		ulong playerId = player.GetInstanceId();
		if (_lastAppliedPlayerId == playerId)
		{
			return;
		}

		_lastAppliedPlayerId = playerId;
		player.SetDebugInfiniteStamina(_infiniteStaminaEnabled);
		if (GetTree().GetFirstNodeInGroup("player_health") is PlayerHealth health)
		{
			health.SetDebugInvulnerable(_godModeEnabled);
		}
	}

	private void OnGodModeToggled(bool enabled)
	{
		_godModeEnabled = enabled;
		_lastAppliedPlayerId = 0;
		ApplyDebugPlayerState();
	}

	private void OnInfiniteStaminaToggled(bool enabled)
	{
		_infiniteStaminaEnabled = enabled;
		_lastAppliedPlayerId = 0;
		ApplyDebugPlayerState();
	}

	private void RefillPlayer()
	{
		if (GetTree().GetFirstNodeInGroup("player") is not Player player
			|| GetTree().GetFirstNodeInGroup("player_health") is not PlayerHealth health)
		{
			SetStatus("Jogador ou vida não encontrados nesta cena.");
			return;
		}

		health.DebugRefillHealth();
		player.DebugRefillStamina();
		SetStatus("Vida e stamina restauradas.");
	}

	private void ChargeUltimate()
	{
		if (GetTree().GetFirstNodeInGroup("player") is not Player player)
		{
			SetStatus("Jogador não encontrado nesta cena.");
			return;
		}

		player.DebugChargeUltimate();
		SetStatus("Ultimate carregada.");
	}

	private void SpawnSlime()
	{
		if (GetTree().CurrentScene is WaveController controller)
		{
			controller.DebugSpawnSlime();
			SetStatus("Slime de teste gerado.");
			return;
		}

		SetStatus("Esta cena não possui um controlador de ondas.");
	}

	private void SpawnBoss()
	{
		if (GetTree().CurrentScene is WaveController controller)
		{
			SetStatus(
				controller.DebugSpawnBoss()
					? "Chefe de teste gerado."
					: "Não foi possível gerar o chefe de teste."
			);
			return;
		}

		SetStatus("Esta cena não possui um controlador de ondas.");
	}

	private void SpawnCollectible(Collectible.EffectType effect)
	{
		if (GetTree().CurrentScene is WaveController controller)
		{
			controller.DebugSpawnCollectible(effect);
			SetStatus("Item de teste gerado sem alterar o objetivo.");
			return;
		}

		SetStatus("Esta cena não possui um controlador de ondas.");
	}

	private void RestartAtWave(int wave)
	{
		if (GetTree().CurrentScene is not WaveController controller)
		{
			SetStatus("Esta cena não possui ondas.");
			return;
		}

		PrepareForSceneChange();
		controller.DebugRestartAtWave(wave);
	}

	private void GoDirectlyToBoss()
	{
		PrepareForSceneChange();
		WaveController.DebugRequestBossOnNextLoad();
		bool changed = GetNode<SaveManager>("/root/SaveManager")
			.DebugChangeScene(BossArenaScenePath);
		if (changed)
		{
			return;
		}

		WaveController.DebugCancelBossOnNextLoad();
		OpenPanel();
		SetStatus("Não foi possível iniciar a fase do chefe.");
	}

	private void ChangeToSelectedScene()
	{
		int selectedIndex = _sceneSelector.Selected;
		if (selectedIndex < 0 || selectedIndex >= TestScenes.Length)
		{
			SetStatus("Selecione uma cena válida.");
			return;
		}

		PrepareForSceneChange();
		GetNode<SaveManager>("/root/SaveManager")
			.DebugChangeScene(TestScenes[selectedIndex].Path);
	}

	private void TeleportPlayer()
	{
		if (GetTree().GetFirstNodeInGroup("player") is not Player player)
		{
			SetStatus("Jogador não encontrado nesta cena.");
			return;
		}

		player.DebugTeleport(new Vector2(
			(float)_xCoordinate.Value,
			(float)_yCoordinate.Value
		));
		SetStatus("Jogador teleportado.");
	}

	private void StartDialogue()
	{
		if (GetTree().GetFirstNodeInGroup("dialogue_controller")
			is not DialogueController dialogue)
		{
			SetStatus("Esta cena não possui diálogo configurado.");
			return;
		}

		if (dialogue.IsOpen)
		{
			SetStatus("Já existe um diálogo aberto.");
			return;
		}

		ClosePanelWithoutRestoringPause();
		GetTree().Paused = false;
		if (dialogue.StartConfiguredDialogue())
		{
			return;
		}

		OpenPanel();
		SetStatus("Não há diálogo configurado para iniciar.");
	}

	private void SkipDialogue()
	{
		if (GetTree().GetFirstNodeInGroup("dialogue_controller")
			is not DialogueController dialogue
			|| !dialogue.IsOpen)
		{
			SetStatus("Não há diálogo aberto.");
			return;
		}

		dialogue.DebugSkipDialogue();
		_pauseBeforeOpen = false;
		SetStatus("Diálogo encerrado.");
	}

	private void SkipSequence()
	{
		if (GetTree().CurrentScene is Prologue prologue)
		{
			PrepareForSceneChange();
			prologue.DebugSkipToFirstLevel();
			return;
		}

		if (GetTree().CurrentScene is Cutscene1 cutscene)
		{
			PrepareForSceneChange();
			cutscene.DebugSkipToOutside();
			return;
		}

		SetStatus("A cena atual não é um prólogo ou uma cutscene.");
	}
}

using System.Collections.Generic;
using Godot;

public partial class SaveManager : Node
{
	private const int SaveSlotCount = 3;
	private const string PrologueScenePath = "res://Scenes/prologue.tscn";
	private const string MainMenuScenePath = "res://Scenes/menu.tscn";
	private const string CreditsScenePath = "res://Scenes/creditos.tscn";
	private const float AutosaveIntervalSeconds = 2.0f;
	private const string BossRestartPositionXKey = "boss_restart_position_x";
	private const string BossRestartPositionYKey = "boss_restart_position_y";
	private int _activeSlot = -1;
	private string _lastObservedScenePath = string.Empty;
	private string _pendingRestoreScenePath = string.Empty;
	private string _sessionBossCheckpointScenePath = string.Empty;
	private string _phaseRestartScenePath = string.Empty;
	private Vector2 _sessionBossRestartPosition;
	private float _autosaveRemaining;
	private bool _restorePending;
	private bool _restoreFullHealthAfterReload;
	private bool _phaseRestartPending;
	private bool _hasSessionBossRestartPosition;

	public override void _EnterTree()
	{
		ProcessMode = ProcessModeEnum.Always;
		AddToGroup("save_manager");
		GetTree().SceneChanged += OnSceneChanged;
	}

	public override void _ExitTree()
	{
		GetTree().SceneChanged -= OnSceneChanged;
	}

	public override void _Process(double delta)
	{
		if (_activeSlot < 0)
		{
			return;
		}

		_autosaveRemaining -= (float)delta;
		if (_autosaveRemaining > 0.0f)
		{
			return;
		}

		_autosaveRemaining = AutosaveIntervalSeconds;
		SaveCurrentCheckpoint();
	}

	public override void _Notification(int what)
	{
		if (what == NotificationWMCloseRequest)
		{
			SaveCurrentCheckpoint();
		}
	}

	private void OnSceneChanged()
	{
		Node scene = GetTree().CurrentScene;
		if (scene == null)
		{
			return;
		}

		string scenePath = scene.SceneFilePath;
		if (!string.IsNullOrWhiteSpace(_sessionBossCheckpointScenePath)
			&& scenePath != _sessionBossCheckpointScenePath
			&& scenePath != MainMenuScenePath
			&& scenePath != CreditsScenePath
			&& !scenePath.EndsWith("/game_over.tscn"))
		{
			_sessionBossCheckpointScenePath = string.Empty;
			_hasSessionBossRestartPosition = false;
		}

		bool restartAtPhaseStart = _phaseRestartPending
			&& scenePath == _phaseRestartScenePath;
		if (_phaseRestartPending && !restartAtPhaseStart)
		{
			ClearPhaseRestart();
		}

		if (_activeSlot < 0)
		{
			if (restartAtPhaseStart)
			{
				RestartPlayerAtPhaseStart(scenePath);
				ClearPhaseRestart();
			}

			return;
		}

		if (scenePath == _lastObservedScenePath
			&& !_restorePending
			&& !restartAtPhaseStart)
		{
			return;
		}

		_lastObservedScenePath = scenePath;
		_autosaveRemaining = AutosaveIntervalSeconds;
		if (!string.IsNullOrWhiteSpace(scenePath)
			&& scenePath != MainMenuScenePath
			&& scenePath != CreditsScenePath
			&& !scenePath.EndsWith("/game_over.tscn"))
		{
			ClearStageCheckpointsForOtherScene(scenePath);
		}

		if (scenePath.Length == 0
			|| scenePath == MainMenuScenePath
			|| scenePath == CreditsScenePath
			|| scenePath.EndsWith("/game_over.tscn")
			|| scenePath.EndsWith("/final_scene.tscn"))
		{
			if (restartAtPhaseStart)
			{
				ClearPhaseRestart();
			}

			return;
		}

		bool shouldRestore = _restorePending && scenePath == _pendingRestoreScenePath;
		bool restoreFullHealth = shouldRestore && _restoreFullHealthAfterReload;
		_restorePending = false;
		_pendingRestoreScenePath = string.Empty;
		_restoreFullHealthAfterReload = false;
		if (shouldRestore)
		{
			if (!RestoreCheckpoint(
				_activeSlot,
				restoreFullHealth,
				restorePlayerPosition: !restartAtPhaseStart
			))
			{
				return;
			}
		}

		if (restartAtPhaseStart)
		{
			RestartPlayerAtPhaseStart(scenePath);
			ClearPhaseRestart();
		}

		SaveCheckpoint(_activeSlot, scenePath);
	}

	public void SaveCurrentCheckpoint()
	{
		if (_activeSlot < 0)
		{
			return;
		}

		Node scene = GetTree().CurrentScene;
		if (scene == null)
		{
			return;
		}

		string scenePath = scene.SceneFilePath;
		if (string.IsNullOrWhiteSpace(scenePath)
			|| scenePath == MainMenuScenePath
			|| scenePath == CreditsScenePath
			|| scenePath.EndsWith("/game_over.tscn")
			|| scenePath.EndsWith("/final_scene.tscn"))
		{
			return;
		}

		_lastObservedScenePath = scenePath;
		SaveCheckpoint(_activeSlot, scenePath);
	}

	public void SaveBossCheckpoint()
	{
		Node scene = GetTree().CurrentScene;
		string scenePath = scene?.SceneFilePath ?? string.Empty;
		if (string.IsNullOrWhiteSpace(scenePath))
		{
			GD.PushError("SaveManager cannot create a boss checkpoint without a current scene.");
			return;
		}

		if (GetTree().GetFirstNodeInGroup("player") is not Player player)
		{
			GD.PushError("SaveManager cannot create a boss checkpoint without a player.");
			return;
		}

		Vector2 bossRestartPosition = player.GlobalPosition;
		if (!float.IsFinite(bossRestartPosition.X)
			|| !float.IsFinite(bossRestartPosition.Y))
		{
			GD.PushError("SaveManager cannot save an invalid boss restart position.");
			return;
		}

		_sessionBossCheckpointScenePath = scenePath;
		_sessionBossRestartPosition = bossRestartPosition;
		_hasSessionBossRestartPosition = true;
		if (_activeSlot < 0)
		{
			return;
		}

		SaveCurrentCheckpoint();

		var config = new ConfigFile();
		Error loadError = config.Load(GetSlotPath(_activeSlot));
		if (loadError != Error.Ok)
		{
			GD.PushError($"Could not mark the boss checkpoint for slot {_activeSlot + 1}: {loadError}");
			return;
		}

		if (config.GetValue("save", "scene_path", "").AsString() != scenePath)
		{
			GD.PushError("SaveManager could not mark a boss checkpoint that was not saved.");
			return;
		}

		config.SetValue("save", "boss_checkpoint_scene_path", scenePath);
		config.SetValue("save", BossRestartPositionXKey, bossRestartPosition.X);
		config.SetValue("save", BossRestartPositionYKey, bossRestartPosition.Y);
		Error saveError = config.Save(GetSlotPath(_activeSlot));
		if (saveError != Error.Ok)
		{
			GD.PushError($"Could not save the boss checkpoint for slot {_activeSlot + 1}: {saveError}");
			return;
		}
	}

	public bool SavePostBossCheckpoint(Vector2 emmiPosition)
	{
		if (_activeSlot < 0)
		{
			_sessionBossCheckpointScenePath = string.Empty;
			_hasSessionBossRestartPosition = false;
			return false;
		}

		if (!float.IsFinite(emmiPosition.X) || !float.IsFinite(emmiPosition.Y))
		{
			GD.PushError("SaveManager cannot save an invalid post-boss position.");
			return false;
		}

		Node scene = GetTree().CurrentScene;
		string scenePath = scene?.SceneFilePath ?? string.Empty;
		if (string.IsNullOrWhiteSpace(scenePath))
		{
			GD.PushError("SaveManager cannot create a post-boss checkpoint without a current scene.");
			return false;
		}

		SaveCurrentCheckpoint();

		var config = new ConfigFile();
		Error loadError = config.Load(GetSlotPath(_activeSlot));
		if (loadError != Error.Ok)
		{
			GD.PushError($"Could not mark the post-boss checkpoint for slot {_activeSlot + 1}: {loadError}");
			return false;
		}

		if (config.GetValue("save", "scene_path", "").AsString() != scenePath)
		{
			GD.PushError("SaveManager could not mark a post-boss checkpoint that was not saved.");
			return false;
		}

		config.SetValue("save", "boss_checkpoint_scene_path", "");
		config.SetValue("save", BossRestartPositionXKey, 0.0);
		config.SetValue("save", BossRestartPositionYKey, 0.0);
		config.SetValue("save", "post_boss_checkpoint_scene_path", scenePath);
		config.SetValue("save", "post_boss_emmi_position_x", emmiPosition.X);
		config.SetValue("save", "post_boss_emmi_position_y", emmiPosition.Y);
		Error saveError = config.Save(GetSlotPath(_activeSlot));
		if (saveError != Error.Ok)
		{
			GD.PushError($"Could not save the post-boss checkpoint for slot {_activeSlot + 1}: {saveError}");
			return false;
		}

		_sessionBossCheckpointScenePath = string.Empty;
		_hasSessionBossRestartPosition = false;
		return true;
	}

	public bool TryGetPostBossCheckpoint(string scenePath, out Vector2 emmiPosition)
	{
		emmiPosition = Vector2.Zero;
		if (_activeSlot < 0 || string.IsNullOrWhiteSpace(scenePath))
		{
			return false;
		}

		var config = new ConfigFile();
		Error loadError = config.Load(GetSlotPath(_activeSlot));
		if (loadError != Error.Ok)
		{
			if (loadError != Error.FileNotFound)
			{
				GD.PushError($"Could not check the post-boss checkpoint for slot {_activeSlot + 1}: {loadError}");
			}

			return false;
		}

		if (config.GetValue("save", "post_boss_checkpoint_scene_path", "").AsString() != scenePath)
		{
			return false;
		}

		float x = (float)config.GetValue("save", "post_boss_emmi_position_x", 0.0).AsDouble();
		float y = (float)config.GetValue("save", "post_boss_emmi_position_y", 0.0).AsDouble();
		if (!float.IsFinite(x) || !float.IsFinite(y))
		{
			GD.PushError($"Save slot {_activeSlot + 1} contains an invalid post-boss position.");
			return false;
		}

		emmiPosition = new Vector2(x, y);
		return true;
	}

	public bool ShouldResumeBossCheckpoint(string scenePath)
	{
		if (string.IsNullOrWhiteSpace(scenePath))
		{
			return false;
		}

		if (_sessionBossCheckpointScenePath == scenePath)
		{
			return true;
		}

		if (_activeSlot < 0)
		{
			return false;
		}

		var config = new ConfigFile();
		Error loadError = config.Load(GetSlotPath(_activeSlot));
		if (loadError != Error.Ok)
		{
			if (loadError != Error.FileNotFound)
			{
				GD.PushError($"Could not check the boss checkpoint for slot {_activeSlot + 1}: {loadError}");
			}

			return false;
		}

		return config.GetValue("save", "boss_checkpoint_scene_path", "").AsString() == scenePath;
	}

	public void PrepareCheckpointRestore()
	{
		PrepareCheckpointRestore(false);
	}

	public void PrepareCheckpointRestore(bool restoreFullHealth)
	{
		if (_activeSlot < 0)
		{
			return;
		}

		Node scene = GetTree().CurrentScene;
		string scenePath = scene?.SceneFilePath ?? string.Empty;
		if (string.IsNullOrWhiteSpace(scenePath))
		{
			return;
		}

		var config = new ConfigFile();
		Error loadError = config.Load(GetSlotPath(_activeSlot));
		if (loadError != Error.Ok)
		{
			GD.PushError($"Could not prepare checkpoint restore for slot {_activeSlot + 1}: {loadError}");
			return;
		}

		if (config.GetValue("save", "scene_path", "").AsString() != scenePath)
		{
			return;
		}

		_restorePending = true;
		_pendingRestoreScenePath = scenePath;
		_restoreFullHealthAfterReload = restoreFullHealth;
	}

	public void PreparePhaseRestart(bool restoreFullHealth)
	{
		Node scene = GetTree().CurrentScene;
		string scenePath = scene?.SceneFilePath ?? string.Empty;
		if (string.IsNullOrWhiteSpace(scenePath))
		{
			GD.PushError("SaveManager cannot restart a phase without a current scene.");
			return;
		}

		CancelCheckpointRestore();
		_phaseRestartPending = true;
		_phaseRestartScenePath = scenePath;
		PrepareCheckpointRestore(restoreFullHealth);
	}

	public void CancelCheckpointRestore()
	{
		_restorePending = false;
		_pendingRestoreScenePath = string.Empty;
		_restoreFullHealthAfterReload = false;
		ClearPhaseRestart();
	}

	public void ClearBossCheckpoint()
	{
		_sessionBossCheckpointScenePath = string.Empty;
		_hasSessionBossRestartPosition = false;
		if (_activeSlot < 0)
		{
			return;
		}

		var config = new ConfigFile();
		Error loadError = config.Load(GetSlotPath(_activeSlot));
		if (loadError != Error.Ok)
		{
			GD.PushError($"Could not clear the boss checkpoint for slot {_activeSlot + 1}: {loadError}");
			return;
		}

		config.SetValue("save", "boss_checkpoint_scene_path", "");
		config.SetValue("save", BossRestartPositionXKey, 0.0);
		config.SetValue("save", BossRestartPositionYKey, 0.0);
		Error saveError = config.Save(GetSlotPath(_activeSlot));
		if (saveError != Error.Ok)
		{
			GD.PushError($"Could not clear the boss checkpoint for slot {_activeSlot + 1}: {saveError}");
		}
	}

	public bool HasSave(int slot)
	{
		if (!IsValidSlot(slot))
		{
			GD.PushError($"SaveManager received invalid slot index {slot}.");
			return false;
		}

		var config = new ConfigFile();
		Error error = config.Load(GetSlotPath(slot));
		if (error == Error.FileNotFound)
		{
			return false;
		}

		if (error != Error.Ok)
		{
			GD.PushError($"Could not read save slot {slot + 1}: {error}");
			return false;
		}

		return !string.IsNullOrWhiteSpace(config.GetValue("save", "scene_path", "").AsString());
	}

	public bool StartNewGame(int slot)
	{
		if (!IsValidSlot(slot))
		{
			GD.PushError($"SaveManager received invalid slot index {slot}.");
			return false;
		}

		var config = new ConfigFile();
		config.SetValue("save", "scene_path", PrologueScenePath);
		Error saveError = config.Save(GetSlotPath(slot));
		if (saveError != Error.Ok)
		{
			GD.PushError($"Could not create save slot {slot + 1}: {saveError}");
			return false;
		}

		_activeSlot = slot;
		_sessionBossCheckpointScenePath = string.Empty;
		_hasSessionBossRestartPosition = false;
		_lastObservedScenePath = PrologueScenePath;
		_restorePending = false;
		_pendingRestoreScenePath = string.Empty;
		_restoreFullHealthAfterReload = false;
		ClearPhaseRestart();
		return ChangeToScene(PrologueScenePath);
	}

	public bool ContinueGame(int slot)
	{
		if (!IsValidSlot(slot))
		{
			GD.PushError($"SaveManager received invalid slot index {slot}.");
			return false;
		}

		var config = new ConfigFile();
		Error loadError = config.Load(GetSlotPath(slot));
		if (loadError != Error.Ok)
		{
			GD.PushError($"Could not load save slot {slot + 1}: {loadError}");
			return false;
		}

		string scenePath = config.GetValue("save", "scene_path", "").AsString();
		if (string.IsNullOrWhiteSpace(scenePath) || !ResourceLoader.Exists(scenePath))
		{
			GD.PushError($"Save slot {slot + 1} has an invalid checkpoint scene '{scenePath}'.");
			return false;
		}

		_activeSlot = slot;
		_sessionBossCheckpointScenePath = string.Empty;
		_hasSessionBossRestartPosition = false;
		_restorePending = true;
		_pendingRestoreScenePath = scenePath;
		_restoreFullHealthAfterReload = false;
		ClearPhaseRestart();
		bool changed = ChangeToScene(scenePath);
		if (!changed)
		{
			_restorePending = false;
			_pendingRestoreScenePath = string.Empty;
		}

		return changed;
	}

	public bool DeleteSave(int slot)
	{
		if (!IsValidSlot(slot))
		{
			GD.PushError($"SaveManager received invalid slot index {slot}.");
			return false;
		}

		Error error = DirAccess.RemoveAbsolute(
			ProjectSettings.GlobalizePath(GetSlotPath(slot))
		);
		if (error != Error.Ok)
		{
			GD.PushError($"Could not delete save slot {slot + 1}: {error}");
			return false;
		}

		if (_activeSlot == slot)
		{
			_activeSlot = -1;
			_sessionBossCheckpointScenePath = string.Empty;
			_hasSessionBossRestartPosition = false;
			ClearPhaseRestart();
		}

		return true;
	}

	public bool DebugChangeScene(string scenePath)
	{
		if (!OS.IsDebugBuild())
		{
			GD.PushError("Debug scene changes are available only in debug builds.");
			return false;
		}

		if (string.IsNullOrWhiteSpace(scenePath) || !ResourceLoader.Exists(scenePath))
		{
			GD.PushError($"Debug scene path does not exist: '{scenePath}'.");
			return false;
		}

		string previousPath = _lastObservedScenePath;
		_lastObservedScenePath = scenePath;
		Error error = GetTree().ChangeSceneToFile(scenePath);
		if (error == Error.Ok)
		{
			return true;
		}

		_lastObservedScenePath = previousPath;
		GD.PushError($"Could not open debug scene '{scenePath}': {error}");
		return false;
	}

	private void SaveCheckpoint(int slot, string scenePath)
	{
		var config = new ConfigFile();
		Error loadError = config.Load(GetSlotPath(slot));
		if (loadError != Error.Ok && loadError != Error.FileNotFound)
		{
			GD.PushError($"Could not update save slot {slot + 1}: {loadError}");
			return;
		}

		string previousScenePath = config.GetValue("save", "scene_path", "").AsString();
		if (previousScenePath != scenePath)
		{
			config.SetValue("save", "boss_checkpoint_scene_path", "");
			config.SetValue("save", "post_boss_checkpoint_scene_path", "");
			config.SetValue("save", BossRestartPositionXKey, 0.0);
			config.SetValue("save", BossRestartPositionYKey, 0.0);
		}

		config.SetValue("save", "scene_path", scenePath);
		Player player = GetTree().GetFirstNodeInGroup("player") as Player;
		PlayerHealth health = player?.GetNodeOrNull<PlayerHealth>("Health")!;
		if (player != null && health == null)
		{
			GD.PushError("SaveManager found a player without a PlayerHealth component.");
			return;
		}

		if (health != null && health.CurrentHealth <= 0)
		{
			return;
		}

		config.SetValue("save", "has_player_state", player != null && health != null);
		if (player != null && health != null)
		{
			Vector2 position = player.GlobalPosition;
			if (!float.IsFinite(position.X) || !float.IsFinite(position.Y))
			{
				GD.PushError("SaveManager cannot save an invalid player position.");
				return;
			}

			config.SetValue("save", "player_position_x", position.X);
			config.SetValue("save", "player_position_y", position.Y);
			config.SetValue(
				"save",
				"player_current_health",
				Mathf.Min(health.CurrentHealth, health.PersistentMaxHealth)
			);
			config.SetValue("save", "player_max_health", health.PersistentMaxHealth);
		}

		CollectibleTracker tracker =
			GetTree().GetFirstNodeInGroup("collectible_tracker") as CollectibleTracker;
		string[] collectedPaths = tracker?.GetCollectedSceneItemPaths() ?? [];
		config.SetValue("save", "collected_item_count", collectedPaths.Length);
		for (int index = 0; index < collectedPaths.Length; index++)
		{
			config.SetValue("save", $"collected_item_{index}", collectedPaths[index]);
		}

		Error saveError = config.Save(GetSlotPath(slot));
		if (saveError != Error.Ok)
		{
			GD.PushError($"Could not save checkpoint for slot {slot + 1}: {saveError}");
		}
	}

	private void ClearStageCheckpointsForOtherScene(string scenePath)
	{
		var config = new ConfigFile();
		Error loadError = config.Load(GetSlotPath(_activeSlot));
		if (loadError != Error.Ok)
		{
			if (loadError != Error.FileNotFound)
			{
				GD.PushError($"Could not update stage checkpoints for slot {_activeSlot + 1}: {loadError}");
			}

			return;
		}

		bool changed = false;
		string bossScenePath = config.GetValue("save", "boss_checkpoint_scene_path", "").AsString();
		if (!string.IsNullOrWhiteSpace(bossScenePath) && bossScenePath != scenePath)
		{
			config.SetValue("save", "boss_checkpoint_scene_path", "");
			config.SetValue("save", BossRestartPositionXKey, 0.0);
			config.SetValue("save", BossRestartPositionYKey, 0.0);
			changed = true;
		}

		string postBossScenePath = config.GetValue("save", "post_boss_checkpoint_scene_path", "").AsString();
		if (!string.IsNullOrWhiteSpace(postBossScenePath) && postBossScenePath != scenePath)
		{
			config.SetValue("save", "post_boss_checkpoint_scene_path", "");
			changed = true;
		}

		if (!changed)
		{
			return;
		}

		Error saveError = config.Save(GetSlotPath(_activeSlot));
		if (saveError != Error.Ok)
		{
			GD.PushError($"Could not clear stale stage checkpoints for slot {_activeSlot + 1}: {saveError}");
		}
	}

	private bool RestoreCheckpoint(int slot)
	{
		return RestoreCheckpoint(slot, false);
	}

	private bool RestoreCheckpoint(
		int slot,
		bool restoreFullHealth,
		bool restorePlayerPosition = true
	)
	{
		var config = new ConfigFile();
		Error loadError = config.Load(GetSlotPath(slot));
		if (loadError != Error.Ok)
		{
			GD.PushError($"Could not load checkpoint for slot {slot + 1}: {loadError}");
			return false;
		}

		bool hasPlayerState = config.GetValue("save", "has_player_state", false).AsBool();
		Player player = null!;
		PlayerHealth health = null!;
		float x = 0.0f;
		float y = 0.0f;
		int currentHealth = 0;
		int maxHealth = 0;
		if (hasPlayerState)
		{
			if (GetTree().GetFirstNodeInGroup("player") is not Player foundPlayer)
			{
				GD.PushError("Save checkpoint contains player state, but the scene has no player.");
				return false;
			}

			player = foundPlayer;
			health = player.GetNodeOrNull<PlayerHealth>("Health")!;
			if (health == null)
			{
				GD.PushError("Save checkpoint contains player state, but the player has no health component.");
				return false;
			}

			x = (float)config.GetValue("save", "player_position_x", 0.0).AsDouble();
			y = (float)config.GetValue("save", "player_position_y", 0.0).AsDouble();
			currentHealth = config.GetValue("save", "player_current_health", 0).AsInt32();
			maxHealth = config.GetValue("save", "player_max_health", 0).AsInt32();
			if (!float.IsFinite(x) || !float.IsFinite(y))
			{
				GD.PushError($"Save slot {slot + 1} contains an invalid player position.");
				return false;
			}

			if (!health.RestoreHealth(currentHealth, maxHealth))
			{
				return false;
			}

			if (restoreFullHealth)
			{
				health.RestoreHealth(health.MaxHealth, health.MaxHealth);
			}

			if (restorePlayerPosition)
			{
				player.GlobalPosition = new Vector2(x, y);
			}

			player.Velocity = Vector2.Zero;
		}

		int collectedCount = config.GetValue("save", "collected_item_count", 0).AsInt32();
		if (collectedCount < 0 || collectedCount > 256)
		{
			GD.PushError($"Save slot {slot + 1} contains an invalid collected-item count.");
			return false;
		}

		var collectedPaths = new List<string>(collectedCount);
		for (int index = 0; index < collectedCount; index++)
		{
			string path = config.GetValue(
				"save",
				$"collected_item_{index}",
				""
			).AsString();
			if (!string.IsNullOrWhiteSpace(path))
			{
				collectedPaths.Add(path);
			}
		}

		if (GetTree().GetFirstNodeInGroup("collectible_tracker") is CollectibleTracker tracker)
		{
			tracker.RestoreCollectedSceneItems(collectedPaths);
		}

		return true;
	}

	private void RestartPlayerAtPhaseStart(string scenePath)
	{
		if (GetTree().GetFirstNodeInGroup("player") is not Player player)
		{
			GD.PushError("SaveManager cannot restart a phase without a player.");
			return;
		}

		if (TryGetBossRestartPosition(scenePath, out Vector2 bossRestartPosition))
		{
			player.GlobalPosition = bossRestartPosition;
		}

		player.Velocity = Vector2.Zero;
	}

	private bool TryGetBossRestartPosition(string scenePath, out Vector2 position)
	{
		position = Vector2.Zero;
		if (_sessionBossCheckpointScenePath == scenePath
			&& _hasSessionBossRestartPosition)
		{
			position = _sessionBossRestartPosition;
			return true;
		}

		if (_activeSlot < 0)
		{
			return false;
		}

		var config = new ConfigFile();
		Error loadError = config.Load(GetSlotPath(_activeSlot));
		if (loadError == Error.FileNotFound)
		{
			return false;
		}

		if (loadError != Error.Ok)
		{
			GD.PushError($"Could not load the boss restart position for slot {_activeSlot + 1}: {loadError}");
			return false;
		}

		if (config.GetValue("save", "boss_checkpoint_scene_path", "").AsString() != scenePath)
		{
			return false;
		}

		if (!config.HasSectionKey("save", BossRestartPositionXKey)
			|| !config.HasSectionKey("save", BossRestartPositionYKey))
		{
			return false;
		}

		float x = (float)config.GetValue("save", BossRestartPositionXKey, 0.0).AsDouble();
		float y = (float)config.GetValue("save", BossRestartPositionYKey, 0.0).AsDouble();
		if (!float.IsFinite(x) || !float.IsFinite(y))
		{
			GD.PushError($"Save slot {_activeSlot + 1} contains an invalid boss restart position.");
			return false;
		}

		position = new Vector2(x, y);
		return true;
	}

	private void ClearPhaseRestart()
	{
		_phaseRestartPending = false;
		_phaseRestartScenePath = string.Empty;
	}

	private bool ChangeToScene(string scenePath)
	{
		Error error = GetTree().ChangeSceneToFile(scenePath);
		if (error == Error.Ok)
		{
			return true;
		}

		GD.PushError($"Could not open save checkpoint '{scenePath}': {error}");
		return false;
	}

	private static bool IsValidSlot(int slot)
	{
		return slot >= 0 && slot < SaveSlotCount;
	}

	private static string GetSlotPath(int slot)
	{
		return $"user://save_slot_{slot + 1}.cfg";
	}
}

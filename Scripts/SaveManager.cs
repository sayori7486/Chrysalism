using Godot;

public partial class SaveManager : Node
{
	private const int SaveSlotCount = 3;
	private const string PrologueScenePath = "res://Scenes/prologue.tscn";
	private const string MainMenuScenePath = "res://Scenes/menu.tscn";
	private int _activeSlot = -1;
	private string _lastObservedScenePath = string.Empty;

	public override void _EnterTree()
	{
		ProcessMode = ProcessModeEnum.Always;
	}

	public override void _Process(double delta)
	{
		if (_activeSlot < 0 || GetTree().CurrentScene == null)
		{
			return;
		}

		string scenePath = GetTree().CurrentScene.SceneFilePath;
		if (scenePath == _lastObservedScenePath)
		{
			return;
		}

		_lastObservedScenePath = scenePath;
		if (scenePath.Length == 0
			|| scenePath == MainMenuScenePath
			|| scenePath.EndsWith("/game_over.tscn")
			|| scenePath.EndsWith("/final_scene.tscn"))
		{
			return;
		}

		SaveCheckpoint(_activeSlot, scenePath);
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
		_lastObservedScenePath = PrologueScenePath;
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
		_lastObservedScenePath = scenePath;
		return ChangeToScene(scenePath);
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

		config.SetValue("save", "scene_path", scenePath);
		Error saveError = config.Save(GetSlotPath(slot));
		if (saveError != Error.Ok)
		{
			GD.PushError($"Could not save checkpoint for slot {slot + 1}: {saveError}");
		}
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

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

public partial class WaveController : Node2D
{
	private const string DefaultOutsideMusicPath = "res://Music/Splatters.wav";
	private const string FinalBossMusicPath = "res://Music/Lurking.wav";
	private const string DeathPath = "res://Music/Death.wav";
	private const string CastleScenePath = "res://Scenes/castle.tscn";
	private const string OutsideDarkScenePath = "res://Scenes/outside_dark.tscn";
	private const string FinalScenePath = "res://Scenes/final_scene.tscn";
	private const float FinalBossMusicVolumeDb = -8.0f;
	private const float MusicFadeDuration = 1.0f;
	private const float FinalBossKnockbackSpeed = 60.0f;
	private const float FinalBossKnockbackDurationSeconds = 0.1f;
	private const float CastleDoorDistance = 48.0f;
	private const float CastleExitDistance = 48.0f;
	private const float RainbowSpawnChance = 0.1f;
	private const float MinimumSpawnDistance = 56.0f;
	private const float PlayerSpawnClearance = 110.0f;
	private const float SpawnRetryDelay = 0.5f;
	private const int SpawnAttemptsPerEntity = 100;
	private static readonly int[] SlimesPerWave = [3, 5, 7];
	private static readonly int[] ItemsPerWave = [3, 3, 2];
	private static readonly Vector2 CastleDoorPosition = new(0.0f, -300.0f);
	private static readonly Vector2 CastleExitPosition = new(0.0f, 403.0f);
	private static int _debugRequestedWave;
	private static bool _debugStartBossOnNextLoad;

	[Export]
	public PackedScene SlimeScene { get; set; } = null!;

	[Export]
	public PackedScene CollectibleScene { get; set; } = null!;

	[Export]
	public Godot.Collections.Array<AtlasTexture> CollectibleTexturesByEffect { get; set; } = new();

	[Export]
	public Rect2 SpawnBounds { get; set; } = new(-520.0f, -405.0f, 1040.0f, 810.0f);

	[Export]
	public Godot.Collections.Array<Rect2> SpawnRegions { get; set; } = new();

	[Export(PropertyHint.Range, "0.5,10,0.5")]
	public float WaveIntervalSeconds { get; set; } = 2.0f;

	[Export]
	public bool PlayOutsideMusic { get; set; } = true;

	[Export]
	public string OutsideMusicPath { get; set; } = DefaultOutsideMusicPath;

	[Export]
	public bool TransitionToCastleOnCompletion { get; set; } = true;

	[Export]
	public string WavesCompleteObjectiveText { get; set; } = "Vá para o castelo.";

	[Export]
	public string WaveCollectibleLabel { get; set; } = "os itens";

	[Export]
	public bool InteractWithEmmiAfterBoss { get; set; }

	[Export]
	public PackedScene EmmiScene { get; set; } = null!;

	[Export(PropertyHint.Range, "1,200,1")]
	public float EmmiInteractionRange { get; set; } = 48.0f;

	[Export]
	public bool InteractWithSayoriAfterWaves { get; set; }

	[Export(PropertyHint.Range, "1,200,1")]
	public float SayoriInteractionRange { get; set; } = 48.0f;

	[Export(PropertyHint.Range, "0,7,1")]
	public int EnhancedSlimeCountPerWave { get; set; }

	[Export(PropertyHint.Range, "0,20,1")]
	public int EnhancedSlimeHealthBonus { get; set; } = 1;

	[Export(PropertyHint.Range, "1.0,2.0,0.05")]
	public float EnhancedSlimeScale { get; set; } = 1.15f;

	[Export]
	public bool SpawnFinalWaveBoss { get; set; }

	[Export(PropertyHint.Range, "1,20,1")]
	public int FinalBossHealth { get; set; } = 20;

	[Export(PropertyHint.Range, "1.0,3.0,0.1")]
	public float FinalBossScale { get; set; } = 2.0f;

	[Export(PropertyHint.Range, "1,100,1")]
	public float FinalBossMoveSpeed { get; set; } = 32.0f;

	[Export(PropertyHint.Range, "0,100,1")]
	public float FinalBossWanderSpeed { get; set; } = 8.0f;

	[Export(PropertyHint.Range, "1,1000,1")]
	public float FinalBossDetectionRange { get; set; } = 500.0f;

	[Export(PropertyHint.Range, "1,1200,1")]
	public float FinalBossLoseRange { get; set; } = 650.0f;

	[Export(PropertyHint.Range, "0.1,10,0.1")]
	public float FinalBossAttackCooldownSeconds { get; set; } = 1.2f;

	private CollectibleTracker _collectibleTracker = null!;
	private InventoryHUD _inventoryHud = null!;
	private Player _player = null!;
	private CatFollower _sayoriCat = null!;
	private DialogueController _dialogueController = null!;
	private Node2D _actors = null!;
	private CircleShape2D _spawnProbeShape = null!;
	private readonly RandomNumberGenerator _random = new();
	private readonly List<Collectible.EffectType> _effectBag = new();
	private readonly List<Sprite2D> _treeCanopies = new();
	private int _remainingSlimes;
	private int _remainingItems;
	private int _waveNumber;
	private float _waveDelayRemaining;
	private float _spawnRetryRemaining;
	private Collectible.EffectType _lastCommonEffect;
	private bool _rainbowSpawnedThisWave;
	private bool _waveStartPending;
	private bool _finalBossWaitingForWaveClear;
	private bool _finalBossSpawnPending;
	private bool _spawnFailureReported;
	private bool _waveActive;
	private bool _betweenWaves;
	private bool _wavesComplete;
	private bool _transitioningScene;
	private bool _sayoriDialogueStarted;
	private bool _sayoriDialogueCompleted;
	private Node2D _emmi = null!;
	private bool _emmiDialogueStarted;

	public int CurrentWave => Mathf.Max(1, _waveNumber);

	public override void _Ready()
	{
		bool debugStartBoss = _debugStartBossOnNextLoad;
		_debugStartBossOnNextLoad = false;

		if (SlimeScene == null
			|| CollectibleScene == null
			|| CollectibleTexturesByEffect.Count != 5)
		{
			GD.PushError("WaveController requires slime/collectible scenes and five effect-mapped item textures.");
			return;
		}

		if (SpawnBounds.Size.X <= 0.0f
			|| SpawnBounds.Size.Y <= 0.0f
			|| WaveIntervalSeconds <= 0.0f
			|| (PlayOutsideMusic && string.IsNullOrWhiteSpace(OutsideMusicPath))
			|| string.IsNullOrWhiteSpace(WaveCollectibleLabel)
			|| EnhancedSlimeCountPerWave < 0
			|| EnhancedSlimeHealthBonus < 0
			|| !float.IsFinite(EnhancedSlimeScale)
			|| EnhancedSlimeScale <= 0.0f
			|| (SpawnFinalWaveBoss
				&& (FinalBossHealth < 1
					|| !float.IsFinite(FinalBossScale)
					|| FinalBossScale <= 0.0f
					|| !float.IsFinite(FinalBossMoveSpeed)
					|| FinalBossMoveSpeed <= 0.0f
					|| !float.IsFinite(FinalBossWanderSpeed)
					|| FinalBossWanderSpeed < 0.0f
					|| !float.IsFinite(FinalBossDetectionRange)
					|| FinalBossDetectionRange <= 0.0f
					|| !float.IsFinite(FinalBossLoseRange)
					|| FinalBossLoseRange <= FinalBossDetectionRange
					|| !float.IsFinite(FinalBossAttackCooldownSeconds)
					|| FinalBossAttackCooldownSeconds <= 0.0f))
			|| (InteractWithSayoriAfterWaves && SayoriInteractionRange <= 0.0f))
		{
			GD.PushError("WaveController has invalid wave, spawn, or enhanced slime settings.");
			return;
		}

		if (InteractWithEmmiAfterBoss
			&& (!SpawnFinalWaveBoss
				|| EmmiScene == null
				|| !float.IsFinite(EmmiInteractionRange)
				|| EmmiInteractionRange <= 0.0f))
		{
			GD.PushError("WaveController requires a final boss, Emmi scene, and valid interaction range.");
			return;
		}

		foreach (Rect2 region in SpawnRegions)
		{
			if (region.Size.X <= 0.0f
				|| region.Size.Y <= 0.0f
				|| region.Position.X < SpawnBounds.Position.X
				|| region.Position.Y < SpawnBounds.Position.Y
				|| region.End.X > SpawnBounds.End.X
				|| region.End.Y > SpawnBounds.End.Y)
			{
				GD.PushError("WaveController has an invalid spawn region outside SpawnBounds.");
				return;
			}
		}

		_collectibleTracker = GetNode<CollectibleTracker>("CollectibleTracker");
		_collectibleTracker.CollectibleCollected += OnCollectibleCollected;
		int totalCollectibles = 0;
		foreach (int itemCount in ItemsPerWave)
		{
			totalCollectibles += itemCount;
		}

		_collectibleTracker.SetExpectedTotal(totalCollectibles);
		_inventoryHud = GetTree().GetFirstNodeInGroup("inventory_hud") as InventoryHUD;
		_player = GetTree().GetFirstNodeInGroup("player") as Player;
		_actors = GetNode<Node2D>("Actors");
		foreach (Node actor in _actors.GetChildren())
		{
			Sprite2D canopy = actor.GetNodeOrNull<Sprite2D>("LeavesOverlay")!;
			if (canopy != null)
			{
				_treeCanopies.Add(canopy);
			}
		}

		if (InteractWithSayoriAfterWaves)
		{
			_sayoriCat = GetNodeOrNull<CatFollower>("Actors/cat_sayori")!;
			_dialogueController =
				GetTree().GetFirstNodeInGroup("dialogue_controller") as DialogueController;
			if (_sayoriCat == null
				|| _dialogueController == null
				|| _dialogueController.Dialogue == null
				|| _dialogueController.Dialogue.Lines.Count == 0)
			{
				GD.PushError(
					"WaveController requires Sayori and a configured dialogue for post-wave interaction."
				);
				return;
			}

			_dialogueController.DialogueFinished += OnSayoriDialogueFinished;
		}

		if (InteractWithEmmiAfterBoss)
		{
			if (_dialogueController == null)
			{
				_dialogueController =
					GetTree().GetFirstNodeInGroup("dialogue_controller") as DialogueController;
			}

			if (_dialogueController == null
				|| _dialogueController.Dialogue == null
				|| _dialogueController.Dialogue.Lines.Count == 0)
			{
				GD.PushError(
					"WaveController requires a configured dialogue for the post-boss Emmi interaction."
				);
				return;
			}

			_dialogueController.DialogueFinished += OnEmmiDialogueFinished;
		}

		_spawnProbeShape = new CircleShape2D
		{
			Radius = 14.0f,
		};
		_random.Randomize();

		if (_inventoryHud == null)
		{
			GD.PushError("WaveController could not find the game HUD.");
		}

		if (_player == null)
		{
			GD.PushError("WaveController could not find the player.");
			return;
		}

		if (debugStartBoss)
		{
			if (!SpawnFinalWaveBoss)
			{
				GD.PushError("The current scene is not configured for a final boss.");
				return;
			}

			if (!TryGetFinalBossSpawnPosition(out Vector2 bossPosition))
			{
				GD.PushError("Could not find a safe position for the debug boss.");
				return;
			}

			_waveNumber = SlimesPerWave.Length;
			_remainingSlimes = 1;
			_remainingItems = 0;
			_waveActive = true;
			_inventoryHud?.SetObjectiveText("Chefe final de teste. Derrote-o.", showOverlay: false);
			SpawnFinalBoss(bossPosition);
			return;
		}

		if (PlayOutsideMusic)
		{
			_ = GetNode<MusicManager>("/root/MusicManager")
				.PlayTrackWithFadeIn(OutsideMusicPath, MusicFadeDuration);
		}

		if (_debugRequestedWave > 0)
		{
			_waveNumber = _debugRequestedWave - 1;
			_debugRequestedWave = 0;
		}

		_waveStartPending = true;
	}

	public static void DebugRequestBossOnNextLoad()
	{
		if (OS.IsDebugBuild())
		{
			_debugStartBossOnNextLoad = true;
		}
	}

	public static void DebugCancelBossOnNextLoad()
	{
		_debugStartBossOnNextLoad = false;
	}

	public void DebugRestartAtWave(int waveNumber)
	{
		if (!OS.IsDebugBuild())
		{
			return;
		}

		if (waveNumber < 1 || waveNumber > SlimesPerWave.Length)
		{
			GD.PushError($"Invalid debug wave number: {waveNumber}.");
			return;
		}

		string scenePath = GetTree().CurrentScene?.SceneFilePath ?? string.Empty;
		if (string.IsNullOrWhiteSpace(scenePath))
		{
			GD.PushError("Could not determine the current scene for a debug wave restart.");
			return;
		}

		_debugRequestedWave = waveNumber;
		if (!GetNode<SaveManager>("/root/SaveManager").DebugChangeScene(scenePath))
		{
			_debugRequestedWave = 0;
		}
	}

	public void DebugSpawnSlime()
	{
		if (!TryGetDebugSpawnPosition(out Vector2 position))
		{
			return;
		}

		SlimeEnemy slime = SlimeScene.Instantiate<SlimeEnemy>();
		slime.Position = position;
		_actors.AddChild(slime);
	}

	public void DebugSpawnBoss()
	{
		if (!TryGetDebugSpawnPosition(out Vector2 position))
		{
			return;
		}

		SlimeEnemy slime = SlimeScene.Instantiate<SlimeEnemy>();
		slime.Position = position;
		slime.MaxHealth = FinalBossHealth;
		slime.MoveSpeed = FinalBossMoveSpeed;
		slime.WanderSpeed = FinalBossWanderSpeed;
		slime.DetectionRange = FinalBossDetectionRange;
		slime.LoseRange = FinalBossLoseRange;
		slime.AttackCooldownSeconds = FinalBossAttackCooldownSeconds;
		slime.KnockbackSpeed = FinalBossKnockbackSpeed;
		slime.KnockbackDurationSeconds = FinalBossKnockbackDurationSeconds;
		slime.Scale = Vector2.One * FinalBossScale;
		_actors.AddChild(slime);
	}

	public void DebugSpawnCollectible(Collectible.EffectType effect)
	{
		if (!TryGetDebugSpawnPosition(out Vector2 position))
		{
			return;
		}

		if ((int)effect < (int)Collectible.EffectType.DamageBoost
			|| (int)effect > (int)Collectible.EffectType.Rainbow)
		{
			GD.PushError($"Invalid debug collectible effect: {effect}.");
			return;
		}

		SpawnCollectible(position, effect, countsTowardObjective: false);
	}

	private bool TryGetDebugSpawnPosition(out Vector2 position)
	{
		position = Vector2.Zero;
		if (!OS.IsDebugBuild())
		{
			return false;
		}

		if (_player == null || _actors == null)
		{
			GD.PushError("Debug spawning requires a ready player and Actors node.");
			return false;
		}

		position = _actors.ToLocal(_player.GlobalPosition + new Vector2(48.0f, 0.0f));
		return true;
	}

	public override void _Process(double delta)
	{
		if (_transitioningScene || _player == null)
		{
			return;
		}

		if (InteractWithEmmiAfterBoss && _emmi != null)
		{
			if (!_emmiDialogueStarted
				&& Input.IsActionJustPressed("interact")
				&& _player.GlobalPosition.DistanceTo(_emmi.GlobalPosition)
					<= EmmiInteractionRange)
			{
				_emmiDialogueStarted = _dialogueController.StartConfiguredDialogue();
			}

			return;
		}

		if (!_wavesComplete)
		{
			return;
		}

		if (InteractWithSayoriAfterWaves)
		{
			if (!_sayoriDialogueCompleted)
			{
				if (!_sayoriDialogueStarted
					&& Input.IsActionJustPressed("interact")
					&& _player.GlobalPosition.DistanceTo(_sayoriCat.GlobalPosition)
						<= SayoriInteractionRange)
				{
					_sayoriDialogueStarted = _dialogueController.StartConfiguredDialogue();
				}

				return;
			}

			if (Input.IsActionJustPressed("interact")
				&& _player.GlobalPosition.DistanceTo(CastleExitPosition) <= CastleExitDistance)
			{
				_transitioningScene = true;
				_ = TransitionToScene(OutsideDarkScenePath);
			}

			return;
		}

		if (!TransitionToCastleOnCompletion || !Input.IsActionJustPressed("interact"))
		{
			return;
		}

		if (_player.GlobalPosition.DistanceTo(CastleDoorPosition) <= CastleDoorDistance)
		{
			_transitioningScene = true;
			_ = TransitionToScene(CastleScenePath);
		}
	}

	private void OnSayoriDialogueFinished()
	{
		if (!_sayoriDialogueStarted || _sayoriDialogueCompleted)
		{
			return;
		}

		_sayoriDialogueCompleted = true;
		_inventoryHud?.SetObjectiveText(
			"Vá até a parte de baixo do castelo e aperte E para sair.",
			showOverlay: true
		);
	}

	private void OnEmmiDialogueFinished()
	{
		if (!_emmiDialogueStarted || _transitioningScene)
		{
			return;
		}

		_transitioningScene = true;
		_ = TransitionToScene(FinalScenePath);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_finalBossSpawnPending)
		{
			_spawnRetryRemaining -= (float)delta;
			if (_spawnRetryRemaining > 0.0f)
			{
				return;
			}

			SpawnPendingFinalBoss();
			return;
		}

		if (_waveStartPending)
		{
			_spawnRetryRemaining -= (float)delta;
			if (_spawnRetryRemaining > 0.0f)
			{
				return;
			}

			_waveStartPending = false;
			StartNextWave();
			return;
		}

		if (!_betweenWaves)
		{
			return;
		}

		_waveDelayRemaining -= (float)delta;
		if (_waveDelayRemaining <= 0.0f)
		{
			_betweenWaves = false;
			StartNextWave();
		}
	}

	private void OnSlimeDefeated()
	{
		if (!_waveActive || _remainingSlimes <= 0)
		{
			return;
		}

		_remainingSlimes--;
		CheckWaveCompletion();
	}

	private void OnCollectibleCollected(Collectible collectible)
	{
		if (!_waveActive || _remainingItems <= 0)
		{
			return;
		}

		_remainingItems--;
		CheckWaveCompletion();
	}

	private void StartNextWave()
	{
		if (_waveNumber >= SlimesPerWave.Length)
		{
			GD.PushError("WaveController attempted to start a wave past the final wave.");
			return;
		}

		int slimeCount = SlimesPerWave[_waveNumber];
		int itemCount = ItemsPerWave[_waveNumber];
		int nextWaveNumber = _waveNumber + 1;
		bool finalBossWave = SpawnFinalWaveBoss
			&& nextWaveNumber == SlimesPerWave.Length;
		int regularSlimeCount = slimeCount - (finalBossWave ? 1 : 0);
		int spawnPositionCount = regularSlimeCount + itemCount;
		if (!TryGetSpawnPositions(
			spawnPositionCount,
			out List<Vector2> positions,
			regularSlimeCount
		))
		{
			if (!_spawnFailureReported)
			{
				GD.PushError($"Could not find enough safe positions for wave {nextWaveNumber}; retrying.");
				_spawnFailureReported = true;
			}

			_waveStartPending = true;
			_spawnRetryRemaining = SpawnRetryDelay;
			return;
		}

		_spawnFailureReported = false;
		_waveNumber = nextWaveNumber;
		_remainingSlimes = regularSlimeCount;
		_remainingItems = itemCount;
		_finalBossWaitingForWaveClear = finalBossWave;
		_finalBossSpawnPending = false;
		_rainbowSpawnedThisWave = false;
		_waveActive = true;
		string objectiveText = finalBossWave
			? $"Onda {_waveNumber}/3: derrote os slimes e colete {WaveCollectibleLabel} para revelar o chefe."
			: $"Onda {_waveNumber}/3: derrote os slimes e colete {WaveCollectibleLabel}.";
		_inventoryHud?.SetObjectiveText(objectiveText, showOverlay: false);

		for (int i = 0; i < regularSlimeCount; i++)
		{
			SpawnSlime(positions[i], i < EnhancedSlimeCountPerWave);
		}

		for (int i = 0; i < itemCount; i++)
		{
			Collectible.EffectType effect = GetNextEffect();
			SpawnCollectible(
				positions[regularSlimeCount + i],
				effect
			);
		}
	}

	private void SpawnSlime(Vector2 position, bool enhanced)
	{
		SlimeEnemy slime = SlimeScene.Instantiate<SlimeEnemy>();
		slime.Position = position;
		if (enhanced)
		{
			slime.MaxHealth += EnhancedSlimeHealthBonus;
			slime.Scale = Vector2.One * EnhancedSlimeScale;
		}

		slime.Defeated += OnSlimeDefeated;
		_actors.AddChild(slime);
	}

	private void SpawnFinalBoss(Vector2 position)
	{
		SlimeEnemy slime = SlimeScene.Instantiate<SlimeEnemy>();
		slime.Position = position;
		slime.MaxHealth = FinalBossHealth;
		slime.MoveSpeed = FinalBossMoveSpeed;
		slime.WanderSpeed = FinalBossWanderSpeed;
		slime.DetectionRange = FinalBossDetectionRange;
		slime.LoseRange = FinalBossLoseRange;
		slime.AttackCooldownSeconds = FinalBossAttackCooldownSeconds;
		slime.KnockbackSpeed = FinalBossKnockbackSpeed;
		slime.KnockbackDurationSeconds = FinalBossKnockbackDurationSeconds;
		slime.Scale = Vector2.One * FinalBossScale;
		slime.Defeated += OnSlimeDefeated;
		Vector2 bossDefeatPosition = position;
		if (InteractWithEmmiAfterBoss)
		{
			slime.Defeated += () => bossDefeatPosition = slime.GlobalPosition;
			slime.TreeExiting += () => SpawnEmmiAt(bossDefeatPosition);
		}

		_actors.AddChild(slime);
		if (PlayOutsideMusic)
		{
			_ = GetNode<MusicManager>("/root/MusicManager")
				.TransitionToTrack(
					FinalBossMusicPath,
					MusicFadeDuration,
					FinalBossMusicVolumeDb
				);
		}
	}

	private void SpawnPendingFinalBoss()
	{
		if (!TryGetFinalBossSpawnPosition(out Vector2 position))
		{
			if (!_spawnFailureReported)
			{
				GD.PushError("Could not find a safe position for the final boss; retrying.");
				_spawnFailureReported = true;
			}

			_spawnRetryRemaining = SpawnRetryDelay;
			return;
		}

		_spawnFailureReported = false;
		_finalBossSpawnPending = false;
		_remainingSlimes = 1;
		_inventoryHud?.SetObjectiveText("O chefe final apareceu! Derrote-o.", showOverlay: false);
		SpawnFinalBoss(position);
	}

	private bool TryGetFinalBossSpawnPosition(out Vector2 position)
	{
		Vector2 mapCenter = SpawnBounds.Position + SpawnBounds.Size * 0.5f;
		for (int attempt = 0; attempt < SpawnAttemptsPerEntity; attempt++)
		{
			Vector2 candidate = attempt == 0
				? mapCenter
				: mapCenter + new Vector2(
					_random.RandfRange(-160.0f, 160.0f),
					_random.RandfRange(-160.0f, 160.0f)
				);

			if (!SpawnBounds.HasPoint(candidate)
				|| !IsInsideSpawnRegions(candidate)
				|| _player.GlobalPosition.DistanceTo(candidate) < PlayerSpawnClearance
				|| IsSpawnBlocked(candidate))
			{
				continue;
			}

			position = candidate;
			return true;
		}

		position = Vector2.Zero;
		return false;
	}

	private void SpawnEmmiAt(Vector2 position)
	{
		if (_emmi != null || EmmiScene == null)
		{
			return;
		}

		_emmi = EmmiScene.Instantiate<Node2D>();
		_emmi.Visible = true;
		_actors.AddChild(_emmi);
		_emmi.GlobalPosition = FindVisibleEmmiPosition(position);
		Sprite2D emmiSprite = _emmi.GetNode<Sprite2D>("Sprite2D");
		emmiSprite.Visible = true;
		emmiSprite.ZAsRelative = false;
		emmiSprite.ZIndex = 4096;
		_inventoryHud?.SetObjectiveText(
			"Aproxime-se da Biscuit e aperte E para conversar.",
			showOverlay: true
		);
	}

	private Vector2 FindVisibleEmmiPosition(Vector2 origin)
	{
		Vector2[] offsets =
		[
			new(0.0f, 24.0f),
			new(16.0f, 16.0f),
			new(-16.0f, 16.0f),
			new(24.0f, 0.0f),
			new(-24.0f, 0.0f),
			new(0.0f, 40.0f),
			new(32.0f, 24.0f),
			new(-32.0f, 24.0f),
			new(0.0f, -24.0f),
		];

		foreach (Vector2 offset in offsets)
		{
			Vector2 candidate = origin + offset;
			if (!SpawnBounds.HasPoint(candidate)
				|| !IsInsideSpawnRegions(candidate)
				|| IsUnderTreeCanopy(candidate)
				|| IsSpawnBlocked(candidate)
				|| _player.GlobalPosition.DistanceTo(candidate) < 16.0f)
			{
				continue;
			}

			return candidate;
		}

		return origin + new Vector2(0.0f, 24.0f);
	}

	private void SpawnCollectible(
		Vector2 position,
		Collectible.EffectType effect,
		bool countsTowardObjective = true
	)
	{
		int textureIndex = (int)effect - (int)Collectible.EffectType.DamageBoost;
		AtlasTexture itemTexture = CollectibleTexturesByEffect[textureIndex];
		AtlasTexture slowdownTexture = CollectibleTexturesByEffect[
			(int)Collectible.EffectType.Slowdown - (int)Collectible.EffectType.DamageBoost
		];

		Collectible collectible = CollectibleScene.Instantiate<Collectible>();
		collectible.Position = position;
		collectible.ItemTexture = itemTexture;
		collectible.SlowdownTexture = slowdownTexture;
		collectible.Effect = effect;
		collectible.CountsTowardObjective = countsTowardObjective;
		_actors.AddChild(collectible);
	}

	private bool TryGetSpawnPositions(
		int count,
		out List<Vector2> positions,
		int firstCollectibleIndex = int.MaxValue
	)
	{
		positions = new List<Vector2>(count);
		for (int entity = 0; entity < count; entity++)
		{
			bool positionFound = false;
			for (int attempt = 0; attempt < SpawnAttemptsPerEntity; attempt++)
			{
				Vector2 candidate = new(
					_random.RandfRange(SpawnBounds.Position.X, SpawnBounds.End.X),
					_random.RandfRange(SpawnBounds.Position.Y, SpawnBounds.End.Y)
				);

				if (!IsInsideSpawnRegions(candidate)
					|| _player.GlobalPosition.DistanceTo(candidate) < PlayerSpawnClearance
					|| IsTooCloseToReservedPosition(candidate, positions)
					|| (entity >= firstCollectibleIndex && IsUnderTreeCanopy(candidate))
					|| IsSpawnBlocked(candidate))
				{
					continue;
				}

				positions.Add(candidate);
				positionFound = true;
				break;
			}

			if (!positionFound)
			{
				return false;
			}
		}

		return true;
	}

	private bool IsUnderTreeCanopy(Vector2 candidate)
	{
		foreach (Sprite2D canopy in _treeCanopies)
		{
			Rect2 canopyRect = canopy.GetRect();
			Transform2D transform = canopy.GlobalTransform;
			Vector2 topLeft = transform * canopyRect.Position;
			Vector2 bottomRight = transform * canopyRect.End;
			Rect2 worldBounds = new(topLeft, bottomRight - topLeft);
			if (worldBounds.Grow(8.0f).HasPoint(candidate))
			{
				return true;
			}
		}

		return false;
	}

	private bool IsInsideSpawnRegions(Vector2 candidate)
	{
		foreach (Rect2 region in SpawnRegions)
		{
			if (region.HasPoint(candidate))
			{
				return true;
			}
		}

		return SpawnRegions.Count == 0;
	}

	private bool IsTooCloseToReservedPosition(Vector2 candidate, List<Vector2> positions)
	{
		foreach (Vector2 position in positions)
		{
			if (candidate.DistanceTo(position) < MinimumSpawnDistance)
			{
				return true;
			}
		}

		return false;
	}

	private bool IsSpawnBlocked(Vector2 candidate)
	{
		var query = new PhysicsShapeQueryParameters2D
		{
			Shape = _spawnProbeShape,
			Transform = new Transform2D(0.0f, candidate),
			CollisionMask = 1,
			CollideWithAreas = false,
			CollideWithBodies = true,
		};

		return GetWorld2D().DirectSpaceState.IntersectShape(query, 1).Count > 0;
	}

	private Collectible.EffectType GetNextEffect()
	{
		if (!_rainbowSpawnedThisWave && _random.Randf() < RainbowSpawnChance)
		{
			_rainbowSpawnedThisWave = true;
			return Collectible.EffectType.Rainbow;
		}

		if (_effectBag.Count == 0)
		{
			RefillEffectBag();
		}

		Collectible.EffectType effect = _effectBag[^1];
		_effectBag.RemoveAt(_effectBag.Count - 1);
		_lastCommonEffect = effect;
		return effect;
	}

	private void RefillEffectBag()
	{
		_effectBag.AddRange(
		[
			Collectible.EffectType.DamageBoost,
			Collectible.EffectType.SpeedBoost,
			Collectible.EffectType.HealthIncrease,
			Collectible.EffectType.Slowdown
		]);

		for (int i = _effectBag.Count - 1; i > 0; i--)
		{
			int swapIndex = _random.RandiRange(0, i);
			(_effectBag[i], _effectBag[swapIndex]) = (_effectBag[swapIndex], _effectBag[i]);
		}

		if (_effectBag.Count > 1 && _effectBag[^1] == _lastCommonEffect)
		{
			(_effectBag[^1], _effectBag[0]) = (_effectBag[0], _effectBag[^1]);
		}
	}

	private void CheckWaveCompletion()
	{
		if (!_waveActive || _remainingSlimes > 0 || _remainingItems > 0)
		{
			return;
		}

		if (_finalBossWaitingForWaveClear)
		{
			_finalBossWaitingForWaveClear = false;
			_finalBossSpawnPending = true;
			_spawnRetryRemaining = 0.0f;
			return;
		}

		_waveActive = false;
		if (_waveNumber == SlimesPerWave.Length)
		{
			_wavesComplete = true;
			_inventoryHud?.SetObjectiveText(WavesCompleteObjectiveText, showOverlay: true);
			if (PlayOutsideMusic)
			{
				_ = GetNode<MusicManager>("/root/MusicManager")
					.TransitionToTrack(DeathPath, MusicFadeDuration);
			}

			return;
		}

		_betweenWaves = true;
		_waveDelayRemaining = WaveIntervalSeconds;
		_inventoryHud?.SetObjectiveText(
			$"Onda {_waveNumber} concluída. Próxima onda em breve.",
			showOverlay: false
		);
	}

	private async Task TransitionToScene(string scenePath)
	{
		var fadeLayer = new CanvasLayer
		{
			Layer = 100,
		};
		var fade = new ColorRect
		{
			Color = new Color(0.0f, 0.0f, 0.0f, 0.0f),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		fadeLayer.AddChild(fade);
		AddChild(fadeLayer);

		Tween tween = CreateTween();
		tween.TweenProperty(fade, "color:a", 1.0f, 0.8f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
		await ToSignal(tween, Tween.SignalName.Finished);

		Error error = GetTree().ChangeSceneToFile(scenePath);
		if (error != Error.Ok)
		{
			_transitioningScene = false;
			GD.PushError($"Could not open scene '{scenePath}': {error}");
		}
	}
}

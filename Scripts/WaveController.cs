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
	private const string BossRoarPath = "res://Music/dragon-studio-dragon-roar-2-364479.mp3";
	private const float FinalBossMusicVolumeDb = -3.0f;
	private const float MusicFadeDuration = 1.0f;
	private const float BossArenaCameraZoom = 0.35f;
	private const float FinalBossKnockbackSpeed = 60.0f;
	private const float FinalBossKnockbackDurationSeconds = 0.1f;
	private const float CastleDoorDistance = 48.0f;
	private const float CastleExitDistance = 48.0f;
	private const float RainbowSpawnChance = 0.1f;
	private const float MinimumSpawnDistance = 56.0f;
	private const float PlayerSpawnClearance = 110.0f;
	private const float SpawnRetryDelay = 0.5f;
	private const int SpawnAttemptsPerEntity = 100;
	private static readonly int[] EnemiesPerWave = [3, 5, 7];
	private static readonly int[] SlimesPerWaveWithBats = [3, 3, 4];
	private static readonly int[] BatsPerWave = [0, 2, 4];
	private static readonly int[] WormsPerWave = [0, 4, 4];
	private static readonly int[] OutsideDarkSlimesPerWave = [3, 3, 4];
	private static readonly int[] OutsideDarkBatsPerWave = [2, 3, 5];
	private static readonly int[] OutsideDarkWormsPerWave = [1, 2, 3];
	private static readonly int[] ItemsPerWave = [3, 3, 2];
	private static readonly Vector2 CastleDoorPosition = new(0.0f, -300.0f);
	private static readonly Vector2 CastleExitPosition = new(0.0f, 403.0f);
	private static readonly Vector2 SayoriFollowStartPosition = new(0.0f, -310.0f);
	private static int _debugRequestedWave;
	private static bool _debugStartBossOnNextLoad;

	[Export]
	public PackedScene SlimeScene { get; set; } = null!;

	[Export]
	public PackedScene BatScene { get; set; } = null!;

	[Export]
	public PackedScene WormScene { get; set; } = null!;

	[Export]
	public PackedScene KenopsiaScene { get; set; } = null!;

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

	[Export(PropertyHint.Range, "1,200,1")]
	public float EmmiInteractionRange { get; set; } = 48.0f;

	[Export]
	public bool InteractWithSayoriAfterWaves { get; set; }

	[Export(PropertyHint.Range, "1,200,1")]
	public float SayoriInteractionRange { get; set; } = 48.0f;

	[Export(PropertyHint.Range, "0,7,1")]
	public int EnhancedSlimeCountPerWave { get; set; }

	[Export(PropertyHint.Range, "0,7,1")]
	public int EnhancedBatCountPerWave { get; set; }

	[Export(PropertyHint.Range, "0,20,1")]
	public int EnhancedBatHealthBonus { get; set; } = 1;

	[Export(PropertyHint.Range, "1.0,2.0,0.05")]
	public float EnhancedBatScale { get; set; } = 1.15f;

	[Export(PropertyHint.Range, "0,20,1")]
	public int EnhancedSlimeHealthBonus { get; set; } = 1;

	[Export(PropertyHint.Range, "0,20,1")]
	public int EnhancedEnemyDamageBonus { get; set; } = 1;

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
	private KenopsiaBoss _kenopsiaBoss = null!;
	private Vector2 _kenopsiaBossScale = Vector2.One;
	private Vector2 _kenopsiaBossPosition;
	private readonly RandomNumberGenerator _random = new();
	private readonly List<Collectible.EffectType> _effectBag = new();
	private readonly List<Sprite2D> _treeCanopies = new();
	private int _remainingEnemies;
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
	private bool _emmiAvailable;
	private bool _emmiDialogueStarted;
	private bool _debugBossSpawn;
	private bool _resumeBossCheckpoint;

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
			|| EnhancedBatCountPerWave < 0
			|| EnhancedBatHealthBonus < 0
			|| !float.IsFinite(EnhancedBatScale)
			|| EnhancedBatScale <= 0.0f
			|| EnhancedSlimeHealthBonus < 0
			|| EnhancedEnemyDamageBonus < 0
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
				|| !float.IsFinite(EmmiInteractionRange)
				|| EmmiInteractionRange <= 0.0f))
		{
			GD.PushError("WaveController requires a final boss and valid Emmi interaction range.");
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
		// Garante que a anima��o da fonte toque nas cenas outside e outside_dark
		var fonte = _actors.GetNodeOrNull<AnimatedSprite2D>("Fonte");
		if (fonte != null)
		{
			fonte.Animation = "default";
			fonte.Visible = true;
			fonte.Play("default");
		}
	
		var fonteDark = _actors.GetNodeOrNull<AnimatedSprite2D>("FonteDark");
		if (fonteDark != null)
		{
			fonteDark.Animation = "default";
			fonteDark.Visible = true;
			fonteDark.Play("default");
		}

		_kenopsiaBoss = GetNodeOrNull<KenopsiaBoss>("Actors/Kenopsia");
		if (_kenopsiaBoss != null)
		{
			_kenopsiaBossScale = _kenopsiaBoss.Scale;
			_kenopsiaBossPosition = _kenopsiaBoss.Position;
		}

		if (InteractWithEmmiAfterBoss)
		{
			_emmi = GetNodeOrNull<Node2D>("Actors/Biscuit")!;
			if (_emmi == null)
			{
				GD.PushError("WaveController requires a preplaced Biscuit node under Actors.");
				return;
			}

			_emmi.Visible = false;
			_emmi.GetNode<CollisionShape2D>("CollisionShape2D").Disabled = true;
		}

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

		SaveManager saveManager = GetNode<SaveManager>("/root/SaveManager");
		string currentScenePath = GetTree().CurrentScene?.SceneFilePath ?? string.Empty;
		if (InteractWithEmmiAfterBoss
			&& saveManager.TryGetPostBossCheckpoint(currentScenePath, out Vector2 emmiPosition))
		{
			_waveNumber = EnemiesPerWave.Length;
			_wavesComplete = true;
			_emmiAvailable = false;
			_emmi.GlobalPosition = emmiPosition;
			RevealEmmi();
			_inventoryHud?.SetObjectiveText(
				"Aproxime-se da Biscuit.",
				showOverlay: true
			);
			if (PlayOutsideMusic)
			{
				_ = GetNode<MusicManager>("/root/MusicManager")
					.TransitionToTrack(DeathPath, MusicFadeDuration);
			}

			return;
		}

		bool resumeBossCheckpoint = saveManager.ShouldResumeBossCheckpoint(currentScenePath);
		if (debugStartBoss || resumeBossCheckpoint)
		{
			if (!SpawnFinalWaveBoss)
			{
				GD.PushError("The current scene is not configured for a final boss checkpoint.");
				return;
			}

			_debugBossSpawn = debugStartBoss;
			_resumeBossCheckpoint = resumeBossCheckpoint;
			Vector2 bossPosition = Vector2.Zero;
			if (_kenopsiaBoss == null
				&& !TryGetFinalBossSpawnPosition(out bossPosition))
			{
				GD.PushError("Could not find a safe position for the final boss.");
				return;
			}

			_waveNumber = EnemiesPerWave.Length;
			_remainingEnemies = 1;
			_remainingItems = 0;
			_waveActive = true;
			string objectiveText = debugStartBoss
				? "Chefe final de teste. Derrote-o."
				: "Chefe final. Derrote-o.";
			_inventoryHud?.SetObjectiveText(objectiveText, showOverlay: false);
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

		if (waveNumber < 1 || waveNumber > EnemiesPerWave.Length)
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

	public bool DebugSpawnBoss()
	{
		if (_kenopsiaBoss != null)
		{
			if (KenopsiaScene == null)
			{
				GD.PushError("WaveController has no KenopsiaScene for debug spawning.");
				return false;
			}

			KenopsiaBoss debugBoss = KenopsiaScene.Instantiate<KenopsiaBoss>();
			debugBoss.Position = _kenopsiaBossPosition;
			debugBoss.Scale = _kenopsiaBossScale;
			_actors.AddChild(debugBoss);
			if (!ActivateKenopsiaBoss(
				debugBoss,
				trackForWave: false,
				transitionMusic: false
			))
			{
				debugBoss.QueueFree();
				return false;
			}

			return true;
		}

		if (!TryGetDebugSpawnPosition(out Vector2 position))
		{
			return false;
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
		return true;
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

		if (InteractWithEmmiAfterBoss && _emmiAvailable)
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
		_sayoriCat.GlobalPosition = SayoriFollowStartPosition;
		_sayoriCat.Velocity = Vector2.Zero;
		_inventoryHud?.SetObjectiveText(
			"Vá até a parte de baixo do castelo.",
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

	private void OnEnemyDefeated()
	{
		if (!_waveActive || _remainingEnemies <= 0)
		{
			return;
		}

		_remainingEnemies--;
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
		if (_waveNumber >= EnemiesPerWave.Length)
		{
			GD.PushError("WaveController attempted to start a wave past the final wave.");
			return;
		}

		bool spawnBats = BatScene != null;
		bool spawnWorms = WormScene != null;
		bool useOutsideDarkComposition = spawnBats && spawnWorms;
		int batCount = spawnBats
			? (useOutsideDarkComposition
				? OutsideDarkBatsPerWave[_waveNumber]
				: BatsPerWave[_waveNumber])
			: 0;
		int wormCount = spawnWorms
			? (useOutsideDarkComposition
				? OutsideDarkWormsPerWave[_waveNumber]
				: WormsPerWave[_waveNumber])
			: 0;
		int slimeCount = spawnBats
			? (useOutsideDarkComposition
				? OutsideDarkSlimesPerWave[_waveNumber]
				: SlimesPerWaveWithBats[_waveNumber])
			: EnemiesPerWave[_waveNumber];
		int baseEnemyCount = slimeCount + batCount;
		int enemyCount = baseEnemyCount + wormCount;
		int itemCount = ItemsPerWave[_waveNumber];
		int nextWaveNumber = _waveNumber + 1;
		bool finalBossWave = SpawnFinalWaveBoss
			&& nextWaveNumber == EnemiesPerWave.Length;
		int regularEnemyCount = enemyCount - (finalBossWave ? 1 : 0);
		int regularBatCount = batCount < regularEnemyCount
			? batCount
			: regularEnemyCount;
		int remainingAfterBats = regularEnemyCount - regularBatCount;
		int regularWormCount = wormCount;
		int regularSlimeCount = remainingAfterBats - regularWormCount;
		int spawnPositionCount = regularEnemyCount + itemCount;
		if (!TryGetSpawnPositions(
			spawnPositionCount,
			out List<Vector2> positions,
			regularEnemyCount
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
		_remainingEnemies = regularEnemyCount;
		_remainingItems = itemCount;
		_finalBossWaitingForWaveClear = finalBossWave;
		_finalBossSpawnPending = false;
		_rainbowSpawnedThisWave = false;
		_waveActive = true;
		string objectiveText = finalBossWave
			? $"Onda {_waveNumber}/3: derrote os inimigos e colete {WaveCollectibleLabel} para revelar o chefe."
			: $"Onda {_waveNumber}/3: derrote os inimigos e colete {WaveCollectibleLabel}.";
		_inventoryHud?.SetObjectiveText(objectiveText, showOverlay: false);

		for (int i = 0; i < regularSlimeCount; i++)
		{
			SpawnSlime(positions[i], i < EnhancedSlimeCountPerWave);
		}

		for (int i = 0; i < regularBatCount; i++)
		{
			SpawnBat(
				positions[regularSlimeCount + i],
				i < EnhancedBatCountPerWave
			);
		}

		for (int i = 0; i < regularWormCount; i++)
		{
			SpawnWorm(positions[regularSlimeCount + regularBatCount + i]);
		}

		for (int i = 0; i < itemCount; i++)
		{
			Collectible.EffectType effect = GetNextEffect();
			SpawnCollectible(
				positions[regularEnemyCount + i],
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
			slime.AttackDamage += EnhancedEnemyDamageBonus;
			slime.Scale = Vector2.One * EnhancedSlimeScale;
		}

		slime.Defeated += OnEnemyDefeated;
		_actors.AddChild(slime);
	}

	private void SpawnBat(Vector2 position, bool enhanced)
	{
		BatEnemy bat = BatScene.Instantiate<BatEnemy>();
		bat.Position = position;
		if (enhanced)
		{
			bat.MaxHealth += EnhancedBatHealthBonus;
			bat.AttackDamage += EnhancedEnemyDamageBonus;
			bat.Scale = Vector2.One * EnhancedBatScale;
		}

		bat.Defeated += OnEnemyDefeated;
		_actors.AddChild(bat);
	}

	private void SpawnWorm(Vector2 position)
	{
		WormEnemy worm = WormScene.Instantiate<WormEnemy>();
		worm.Position = position;
		worm.Defeated += OnEnemyDefeated;
		_actors.AddChild(worm);
	}

	private void SpawnFinalBoss(Vector2 position)
	{
		if (_kenopsiaBoss != null)
		{
			if (!ActivateKenopsiaBoss(trackForWave: true))
			{
				GD.PushError("Could not activate the preplaced Kenopsia boss.");
			}
			else
			{
				SaveBossCheckpointIfNeeded();
			}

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
		slime.Defeated += OnEnemyDefeated;
		slime.Defeated += OnFinalBossDefeated;

		_actors.AddChild(slime);
		PlayBossRoar();
		SaveBossCheckpointIfNeeded();
		TransitionToFinalBossMusic();
	}

	private void SaveBossCheckpointIfNeeded()
	{
		if (!_resumeBossCheckpoint)
		{
			GetNode<SaveManager>("/root/SaveManager").SaveBossCheckpoint();
		}
	}

	private void SpawnPendingFinalBoss()
	{
		Vector2 position = Vector2.Zero;
		if (_kenopsiaBoss == null && !TryGetFinalBossSpawnPosition(out position))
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
		_remainingEnemies = 1;
		_inventoryHud?.SetObjectiveText("O chefe final apareceu! Derrote-o.", showOverlay: false);
		SpawnFinalBoss(position);
	}

	private bool ActivateKenopsiaBoss(bool trackForWave)
	{
		return _kenopsiaBoss != null
			&& ActivateKenopsiaBoss(
				_kenopsiaBoss,
				trackForWave,
				transitionMusic: true
			);
	}

	private bool ActivateKenopsiaBoss(
		KenopsiaBoss boss,
		bool trackForWave,
		bool transitionMusic
	)
	{
		if (!boss.Activate(FinalBossHealth))
		{
			return false;
		}

		PlayBossRoar();
		boss.Defeated += OnBossDefeated;
		if (trackForWave)
		{
			boss.Defeated += OnEnemyDefeated;
		}

		_player.EnterBossArena(BossArenaCameraZoom);
		if (transitionMusic)
		{
			TransitionToFinalBossMusic();
		}

		return true;
	}

	private void PlayBossRoar()
	{
		AudioStreamMP3 roar = GD.Load<AudioStreamMP3>(BossRoarPath);
		if (roar == null)
		{
			GD.PushError($"WaveController could not load boss roar '{BossRoarPath}'.");
			return;
		}

		roar.Loop = false;
		var player = new AudioStreamPlayer
		{
			Stream = roar,
		};
		player.Finished += () => player.QueueFree();
		AddChild(player);
		player.Play();
	}

	private void OnBossDefeated()
	{
		_player.SetBossArenaActive(false);
		OnFinalBossDefeated();
	}

	private void OnFinalBossDefeated()
	{
		SaveManager saveManager = GetNode<SaveManager>("/root/SaveManager");
		if (InteractWithEmmiAfterBoss)
		{
			saveManager.SavePostBossCheckpoint(_emmi.GlobalPosition);
			RevealEmmi();
		}
		else
		{
			saveManager.ClearBossCheckpoint();
		}
	}

	private void TransitionToFinalBossMusic()
	{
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

	private void RevealEmmi()
	{
		if (_emmiAvailable)
		{
			return;
		}

		_emmi.Visible = true;
		Sprite2D emmiSprite = _emmi.GetNode<Sprite2D>("Sprite2D");
		emmiSprite.Visible = true;
		emmiSprite.ZAsRelative = true;
		emmiSprite.ZIndex = 0;
		_emmi.GetNode<CollisionShape2D>("CollisionShape2D")
			.SetDeferred("disabled", false);
		_emmiAvailable = true;
		_inventoryHud?.SetObjectiveText(
			"Aproxime-se da Biscuit.",
			showOverlay: true
		);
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
		if (!_waveActive || _remainingEnemies > 0 || _remainingItems > 0)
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
		if (_waveNumber == EnemiesPerWave.Length)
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








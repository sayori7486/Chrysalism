using Godot;

public partial class PlayerHealth : Node
{
	private const string GameOverScenePath = "res://Scenes/game_over.tscn";

	[Signal]
	public delegate void HealthChangedEventHandler(int currentHealth, int maxHealth);

	[Export(PropertyHint.Range, "1,10,1")]
	public int MaxHealth { get; set; } = 3;

	[Export(PropertyHint.Range, "0,5,0.1")]
	public float DamageInvulnerabilitySeconds { get; set; } = 1.0f;

	public int CurrentHealth { get; private set; } = 3;

	private AnimatedSprite2D _sprite = null!;
	private float _originalSpriteAlpha;
	private Color _originalSpriteSelfModulate;
	private Tween _hitFlashTween = null!;
	private Tween _hitTintTween = null!;
	private float _invulnerabilityRemaining;
	private bool _gameOverStarted;
	private bool _debugInvulnerable;
	private int _temporaryMaxHealth;

	public int PersistentMaxHealth => Mathf.Max(1, MaxHealth - _temporaryMaxHealth);

	public override void _EnterTree()
	{
		AddToGroup("player_health");
	}

	public override void _Ready()
	{
		if (MaxHealth < 1)
		{
			GD.PushError("PlayerHealth MaxHealth must be at least one.");
			return;
		}

		CurrentHealth = MaxHealth;
		_sprite = GetParent().GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
		if (_sprite == null)
		{
			GD.PushError("PlayerHealth could not find the player's AnimatedSprite2D.");
			return;
		}

		_originalSpriteAlpha = _sprite.Modulate.A;
		_originalSpriteSelfModulate = _sprite.SelfModulate;
		EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
	}

	public override void _Process(double delta)
	{
		_invulnerabilityRemaining = Mathf.Max(
			0.0f,
			_invulnerabilityRemaining - (float)delta
		);
	}

	public void TakeDamage(int amount = 1)
	{
		if (_debugInvulnerable || CurrentHealth <= 0 || _invulnerabilityRemaining > 0.0f)
		{
			return;
		}

		CurrentHealth = Mathf.Max(0, CurrentHealth - Mathf.Max(1, amount));
		_invulnerabilityRemaining = Mathf.Max(0.0f, DamageInvulnerabilitySeconds);
		EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);

		bool isFatalHit = CurrentHealth == 0;
		if (isFatalHit)
		{
			ProcessMode = ProcessModeEnum.Always;
		}

		FlashAfterHit(isFatalHit);
		if (isFatalHit)
		{
			GetTree().Paused = true;
		}
	}

	public bool RestoreHealth(int currentHealth, int maxHealth)
	{
		if (maxHealth < 1 || currentHealth < 1 || currentHealth > maxHealth)
		{
			GD.PushError(
				$"Cannot restore invalid health values: {currentHealth}/{maxHealth}."
			);
			return false;
		}

		MaxHealth = maxHealth;
		_temporaryMaxHealth = 0;
		CurrentHealth = currentHealth;
		_invulnerabilityRemaining = 0.0f;
		_gameOverStarted = false;
		EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
		return true;
	}

	public void SetDebugInvulnerable(bool enabled)
	{
		if (!OS.IsDebugBuild())
		{
			return;
		}

		_debugInvulnerable = enabled;
		if (enabled)
		{
			DebugRefillHealth();
		}
	}

	public void DebugRefillHealth()
	{
		if (!OS.IsDebugBuild())
		{
			return;
		}

		bool wasDead = CurrentHealth <= 0;
		if (_hitFlashTween != null && _hitFlashTween.IsRunning())
		{
			_hitFlashTween.Kill();
		}
		if (_hitTintTween != null && _hitTintTween.IsRunning())
		{
			_hitTintTween.Kill();
		}

		CurrentHealth = MaxHealth;
		_invulnerabilityRemaining = 0.0f;
		if (_sprite != null)
		{
			Color modulation = _sprite.Modulate;
			modulation.A = _originalSpriteAlpha;
			_sprite.Modulate = modulation;
			_sprite.SelfModulate = _originalSpriteSelfModulate;
		}

		EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
		if (!wasDead)
		{
			return;
		}

		_gameOverStarted = false;
		ProcessMode = ProcessModeEnum.Inherit;
		Node currentScene = GetTree().CurrentScene;
		if (currentScene != null)
		{
			foreach (Node child in currentScene.GetChildren())
			{
				if (child is GameOverScreen)
				{
					child.QueueFree();
				}
			}
		}

		GetTree().Paused = false;
	}

	public void IncreaseMaxHealth(int amount = 1)
	{
		if (amount < 1)
		{
			GD.PushError("PlayerHealth max-health increase must be at least one.");
			return;
		}

		MaxHealth += amount;
		CurrentHealth = MaxHealth;
		EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
	}

	public void AddTemporaryMaxHealth(int amount = 1)
	{
		if (amount < 1)
		{
			GD.PushError("PlayerHealth temporary max-health bonus must be at least one.");
			return;
		}

		MaxHealth += amount;
		_temporaryMaxHealth += amount;
		CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
		EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
	}

	public void RemoveTemporaryMaxHealth(int amount = 1)
	{
		if (amount < 1)
		{
			GD.PushError("PlayerHealth temporary max-health removal must be at least one.");
			return;
		}

		MaxHealth = Mathf.Max(1, MaxHealth - amount);
		_temporaryMaxHealth = Mathf.Max(0, _temporaryMaxHealth - amount);
		CurrentHealth = Mathf.Min(CurrentHealth, MaxHealth);
		EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
	}

	private void FlashAfterHit(bool showGameOverAfterFlash)
	{
		if (_hitFlashTween != null && _hitFlashTween.IsRunning())
		{
			_hitFlashTween.Kill();
		}
		if (_hitTintTween != null && _hitTintTween.IsRunning())
		{
			_hitTintTween.Kill();
		}

		Color modulation = _sprite.Modulate;
		modulation.A = _originalSpriteAlpha;
		_sprite.Modulate = modulation;
		_sprite.SelfModulate = _originalSpriteSelfModulate;

		Tween tween = CreateTween();
		_hitFlashTween = tween;
		int pulseCount = showGameOverAfterFlash ? 6 : 3;
		double pulseDuration = showGameOverAfterFlash ? 0.12 : 0.07;
		Color hitFlashColor = new(1.0f, 0.05f, 0.05f, _originalSpriteSelfModulate.A);
		Tween tintTween = CreateTween();
		_hitTintTween = tintTween;
		for (int pulse = 0; pulse < pulseCount; pulse++)
		{
			tintTween.TweenProperty(
				_sprite,
				"self_modulate",
				hitFlashColor,
				pulseDuration
			);
			tintTween.TweenProperty(
				_sprite,
				"self_modulate",
				_originalSpriteSelfModulate,
				pulseDuration
			);
			tween.TweenProperty(
				_sprite,
				"modulate:a",
				_originalSpriteAlpha * 0.25f,
				pulseDuration
			);
			tween.TweenProperty(
				_sprite,
				"modulate:a",
				_originalSpriteAlpha,
				pulseDuration
			);
		}

		if (showGameOverAfterFlash)
		{
			tween.TweenCallback(Callable.From(ShowGameOver));
		}
	}

	private void ShowGameOver()
	{
		if (_gameOverStarted)
		{
			return;
		}

		_gameOverStarted = true;
		PackedScene gameOverScene = GD.Load<PackedScene>(GameOverScenePath);
		if (gameOverScene == null)
		{
			GD.PushError($"PlayerHealth could not load game-over scene '{GameOverScenePath}'.");
			ProcessMode = ProcessModeEnum.Inherit;
			GetTree().Paused = false;
			return;
		}

		Node currentScene = GetTree().CurrentScene;
		if (currentScene == null)
		{
			GD.PushError("PlayerHealth could not open game over without a current scene.");
			ProcessMode = ProcessModeEnum.Inherit;
			GetTree().Paused = false;
			return;
		}

		GameOverScreen gameOver = gameOverScene.Instantiate<GameOverScreen>();
		currentScene.AddChild(gameOver);
		ProcessMode = ProcessModeEnum.Inherit;
		GetTree().Paused = true;
	}
}

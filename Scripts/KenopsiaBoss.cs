using Godot;

public partial class KenopsiaBoss : CharacterBody2D
{
	private const int AttackStartFrame = 19;
	private const int AttackEndFrame = 31;
	private const float InitialAttackDelaySeconds = 1.0f;
	private const int OrbCountPerAttack = 5;
	private const float OrbSpreadDegrees = 30.0f;
	private const float OrbScale = 2.5f;

	[Signal]
	public delegate void DefeatedEventHandler();

	[Signal]
	public delegate void HealthChangedEventHandler(float currentHealth, float maxHealth);

	[Export]
	public PackedScene BossOrbScene { get; set; } = null!;

	[Export(PropertyHint.Range, "0.5,20,0.5")]
	public float AttackCooldownSeconds { get; set; } = 1.5f;

	private AnimatedSprite2D _sprite = null!;
	private AnimatedSprite2D _sprite2 = null!;
	private Player _player = null!;
	private readonly RandomNumberGenerator _random = new();
	private StringName _nextOrbAnimation = "normal";
	private float _currentHealth;
	private float _attackCooldownRemaining;
	private bool _isActive;
	private bool _isAttacking;
	private bool _orbSpawnedForAttack;
	private bool _isDefeated;

	public bool IsActive => _isActive;
	public bool IsDefeated => _isDefeated;
	public float CurrentHealth => _currentHealth;
	public float MaxHealth { get; private set; }

	public override void _Ready()
	{
		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		_sprite2 = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D2");
		_player = GetTree().GetFirstNodeInGroup("player") as Player;
		_random.Randomize();
		_sprite.SpriteFrames.SetAnimationLoopMode(
			"attack",
			SpriteFrames.LoopMode.None
		);
		if (_sprite2 != null && _sprite.SpriteFrames != null)
		{
			_sprite2.SpriteFrames = (SpriteFrames)_sprite.SpriteFrames.Duplicate();
			_sprite2.SpriteFrames.SetAnimationLoopMode(
				"attack",
				SpriteFrames.LoopMode.None
			);
		}
		_sprite.FrameChanged += OnFrameChanged;
		_sprite.AnimationFinished += OnAnimationFinished;
		_sprite.Play("default");
		if (_sprite2 != null)
		{
			_sprite2.Play("default");
		}
		Visible = false;
		CollisionLayer = 0;
		CollisionMask = 0;
		SetCollisionShapesDisabled(true);

		if (!float.IsFinite(AttackCooldownSeconds) || AttackCooldownSeconds <= 0.0f)
		{
			GD.PushError("KenopsiaBoss has an invalid attack cooldown.");
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!_isActive || _isDefeated || _isAttacking)
		{
			return;
		}

		_attackCooldownRemaining = Mathf.Max(
			0.0f,
			_attackCooldownRemaining - (float)delta
		);
		if (_attackCooldownRemaining <= 0.0f)
		{
			StartAttack();
		}
	}

	public bool Activate(int health)
	{
		if (_isActive || _isDefeated)
		{
			return false;
		}

		if (health < 1)
		{
			GD.PushError("KenopsiaBoss requires at least one health point.");
			return false;
		}

		if (BossOrbScene == null)
		{
			GD.PushError("KenopsiaBoss has no BossOrbScene assigned.");
			return false;
		}

		if (_player == null)
		{
			GD.PushError("KenopsiaBoss could not find the player.");
			return false;
		}

		_currentHealth = health;
		MaxHealth = health;
		_isActive = true;

		PlayerHealth playerHealth = GetTree().GetFirstNodeInGroup("player_health") as PlayerHealth;
		if (playerHealth != null)
		{
			playerHealth.RestoreHealth(playerHealth.MaxHealth, playerHealth.MaxHealth);
		}
		Visible = true;
		CollisionLayer = 4;
		SetCollisionShapesDisabled(false);
		AddToGroup("enemies");
		_attackCooldownRemaining = InitialAttackDelaySeconds;
		_sprite.Play("default");
		if (_sprite2 != null)
		{
			_sprite2.Play("default");
		}
		EmitSignal(SignalName.HealthChanged, _currentHealth, MaxHealth);
		return true;
	}

	public void TakeDamage(float damage, Vector2 knockbackDirection = default)
	{
		if (!_isActive || _isDefeated)
		{
			return;
		}

		if (!float.IsFinite(damage) || damage <= 0.0f)
		{
			GD.PushError("KenopsiaBoss received invalid damage.");
			return;
		}

		_currentHealth = Mathf.Max(0.0f, _currentHealth - damage);
		EmitSignal(SignalName.HealthChanged, _currentHealth, MaxHealth);
		if (_currentHealth > 0.0f)
		{
			return;
		}

		_isDefeated = true;
		_isActive = false;
		_isAttacking = false;
		if (_sprite2 != null)
		{
			_sprite2.Stop();
		}
		RemoveFromGroup("enemies");
		CollisionLayer = 0;
		SetCollisionShapesDisabled(true);
		EmitSignal(SignalName.Defeated);
		QueueFree();
	}

	private void StartAttack()
	{
		if (_player == null || BossOrbScene == null)
		{
			GD.PushError("KenopsiaBoss cannot attack without its player and orb scene.");
			_attackCooldownRemaining = AttackCooldownSeconds;
			return;
		}

		_nextOrbAnimation = GetRandomOrbAnimation();
		_orbSpawnedForAttack = false;
		_isAttacking = true;
		_sprite.Play("attack");
		_sprite.Frame = 0;
		if (_sprite2 != null)
		{
			_sprite2.Play("attack");
			_sprite2.Frame = 0;
		}
	}

	private StringName GetRandomOrbAnimation()
	{
		return _random.RandiRange(0, 2) switch
		{
			0 => "normal",
			1 => "explosao_horizontal",
			_ => "explosao_vertical",
		};
	}

	private void OnFrameChanged()
	{
		if (!_isActive
			|| !_isAttacking
			|| _orbSpawnedForAttack
			|| _sprite.Frame < AttackStartFrame
			|| _sprite.Frame > AttackEndFrame)
		{
			return;
		}

		_orbSpawnedForAttack = true;
		SpawnOrb();
	}

	private void OnAnimationFinished()
	{
		if (!_isAttacking || _sprite.Animation != "attack")
		{
			return;
		}

		_isAttacking = false;
		_attackCooldownRemaining = AttackCooldownSeconds;
		_sprite.Play("default");
		_sprite.Visible = true;
		Visible = true;
		if (_sprite2 != null)
		{
			_sprite2.Play("default");
			_sprite2.Visible = true;
		}
	}

	private void SpawnOrb()
	{
		if (_player == null
			|| BossOrbScene == null
			|| GetParent() is not Node2D actorParent)
		{
			GD.PushError("KenopsiaBoss could not spawn attack orbs.");
			return;
		}

		Vector2 spawnGlobalPosition = new Vector2(0.0f, -320.0f);
		Vector2 spawnLocalPosition = actorParent.ToLocal(spawnGlobalPosition);
		Vector2 toPlayer = (_player.GlobalPosition - spawnGlobalPosition).Normalized();

		for (int i = 0; i < OrbCountPerAttack; i++)
		{
			float step = OrbCountPerAttack > 1 ? OrbSpreadDegrees / (OrbCountPerAttack - 1) : 0.0f;
			float angleDeg = (i - (OrbCountPerAttack - 1) / 2.0f) * step;
			Vector2 direction = toPlayer.Rotated(Mathf.DegToRad(angleDeg));
			Vector2 target = spawnGlobalPosition + direction * 500.0f;

			BossOrb orb = BossOrbScene.Instantiate<BossOrb>();
			orb.AttackAnimation = _nextOrbAnimation;
			orb.TargetPosition = target;
			orb.Position = spawnLocalPosition;
			orb.Scale = new Vector2(OrbScale, OrbScale);
			actorParent.AddChild(orb);
		}
	}

	private void SetCollisionShapesDisabled(bool disabled)
	{
		foreach (Node child in GetChildren())
		{
			if (child is CollisionShape2D collisionShape)
			{
				collisionShape.Disabled = disabled;
			}
		}
	}
}

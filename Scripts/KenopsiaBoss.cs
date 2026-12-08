using Godot;

public partial class KenopsiaBoss : CharacterBody2D
{
	private const int FirstOrbVolleyFrame = 19;
	private const int SecondOrbVolleyFrame = 25;
	private const float InitialAttackDelaySeconds = 1.0f;
	private const int OrbCountPerVolley = 7;
	private const float OrbSpreadDegrees = 30.0f;
	private const float OrbTravelDistance = 500.0f;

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
	private Marker2D _orbSpawnPoint = null!;
	private Player _player = null!;
	private readonly RandomNumberGenerator _random = new();
	private StringName _nextOrbAnimation = "normal";
	private float _currentHealth;
	private float _attackCooldownRemaining;
	private bool _isActive;
	private bool _isAttacking;
	private int _orbVolleysSpawned;
	private bool _isDefeated;

	public bool IsActive => _isActive;
	public bool IsDefeated => _isDefeated;
	public float CurrentHealth => _currentHealth;
	public float MaxHealth { get; private set; }

	public override void _Ready()
	{
		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		_sprite2 = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D2");
		_orbSpawnPoint = GetNodeOrNull<Marker2D>("OrbSpawnPoint")!;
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
		if (_orbSpawnPoint == null)
		{
			GD.PushError("KenopsiaBoss requires an OrbSpawnPoint marker.");
		}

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

		if (_orbSpawnPoint == null)
		{
			GD.PushError("KenopsiaBoss has no OrbSpawnPoint marker.");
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
		if (_player == null || BossOrbScene == null || _orbSpawnPoint == null)
		{
			GD.PushError("KenopsiaBoss cannot attack without its player and orb scene.");
			_attackCooldownRemaining = AttackCooldownSeconds;
			return;
		}

		_nextOrbAnimation = GetRandomOrbAnimation();
		_orbVolleysSpawned = 0;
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
			|| _orbVolleysSpawned >= 2)
		{
			return;
		}

		int targetFrame = _orbVolleysSpawned == 0
			? FirstOrbVolleyFrame
			: SecondOrbVolleyFrame;
		if (_sprite.Frame < targetFrame)
		{
			return;
		}

		_orbVolleysSpawned++;
		SpawnOrbFan();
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

	private void SpawnOrbFan()
	{
		if (_player == null
			|| BossOrbScene == null
			|| _orbSpawnPoint == null
			|| GetParent() is not Node2D actorParent)
		{
			GD.PushError("KenopsiaBoss could not spawn attack orbs.");
			return;
		}

		Vector2 spawnGlobalPosition = _orbSpawnPoint.GlobalPosition;
		Vector2 spawnLocalPosition = actorParent.ToLocal(spawnGlobalPosition);
		Vector2 toPlayer = _player.GlobalPosition - spawnGlobalPosition;
		if (toPlayer.LengthSquared() <= Mathf.Epsilon)
		{
			toPlayer = Vector2.Down;
		}
		else
		{
			toPlayer = toPlayer.Normalized();
		}

		float step = OrbCountPerVolley > 1
			? OrbSpreadDegrees / (OrbCountPerVolley - 1)
			: 0.0f;

		for (int i = 0; i < OrbCountPerVolley; i++)
		{
			float angleDeg = (i - (OrbCountPerVolley - 1) / 2.0f) * step;
			Vector2 direction = toPlayer.Rotated(Mathf.DegToRad(angleDeg));
			Vector2 target = spawnGlobalPosition + direction * OrbTravelDistance;

			BossOrb orb = BossOrbScene.Instantiate<BossOrb>();
			orb.AttackAnimation = _nextOrbAnimation;
			orb.TargetPosition = target;
			orb.Position = spawnLocalPosition;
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

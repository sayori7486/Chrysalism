using Godot;

public partial class WormEnemy : CharacterBody2D
{
	private const uint VisibleCollisionLayer = 1;
	private const uint BuriedCollisionLayer = 0;
	private const uint ProjectileHurtboxCollisionLayer = 4;
	private const float OrbSpawnDistance = 18.0f;
	private const float DefaultDetectionRange = 70.0f;
	private const float DefaultAttackIntervalSeconds = 3.0f;
	private const int OrbLaunchFrame = 7;

	[Signal]
	public delegate void DefeatedEventHandler();

	[Export]
	public PackedScene OrbScene { get; set; } = null!;

	[Export(PropertyHint.Range, "1,20,1")]
	public int MaxHealth { get; set; } = 3;

	[Export(PropertyHint.Range, "1,250,1")]
	public float DetectionRange { get; set; } = DefaultDetectionRange;

	[Export(PropertyHint.Range, "0.1,20,0.1")]
	public float AttackIntervalSeconds { get; set; } = DefaultAttackIntervalSeconds;

	private AnimatedSprite2D _sprite = null!;
	private Area2D _projectileHurtbox = null!;
	private Player _player = null!;
	private float _currentHealth;
	private float _attackIntervalRemaining;
	private float _originalSpriteAlpha;
	private Tween _hitFlashTween = null!;
	private bool _orbLaunchedThisCycle;
	private bool _isAttacking;
	private bool _isDefeated;

	public bool IsDefeated => _isDefeated;
	public bool IsBuried => !_isDefeated
		&& (_sprite.Frame == 0
			|| _sprite.Frame == 1
			|| _sprite.Frame == 13
			|| _sprite.Frame == 14);

	public override void _EnterTree()
	{
		AddToGroup("enemies");
	}

	public override void _Ready()
	{
		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		_projectileHurtbox = GetNodeOrNull<Area2D>("ProjectileHurtbox")!;
		if (_projectileHurtbox == null)
		{
			GD.PushError("WormEnemy could not find its projectile hurtbox.");
			return;
		}

		if (OrbScene == null
			|| MaxHealth < 1
			|| !float.IsFinite(DetectionRange)
			|| DetectionRange <= 0.0f
			|| !float.IsFinite(AttackIntervalSeconds)
			|| AttackIntervalSeconds <= 0.0f
			|| !HasAttackAnimation("attack_direita")
			|| !HasAttackAnimation("attack_esquerda"))
		{
			GD.PushError("WormEnemy requires an orb scene, valid health, and both directional attack animations.");
			return;
		}

		_player = GetTree().GetFirstNodeInGroup("player") as Player;
		if (_player == null)
		{
			GD.PushError("WormEnemy could not find the player.");
			return;
		}

		_currentHealth = MaxHealth;
		_originalSpriteAlpha = _sprite.Modulate.A;
		_sprite.FrameChanged += OnSpriteFrameChanged;
		_sprite.AnimationFinished += OnAnimationFinished;
		foreach (string animation in new[] { "attack_direita", "attack_esquerda" })
		{
			_sprite.SpriteFrames.SetAnimationLoopMode(
				animation,
				SpriteFrames.LoopMode.None
			);
		}

		SetIdleFrame();
		UpdateCollisionLayer();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_isDefeated
			|| !GodotObject.IsInstanceValid(_player)
			|| _player.IsQueuedForDeletion())
		{
			return;
		}

		_attackIntervalRemaining = Mathf.Max(
			0.0f,
			_attackIntervalRemaining - (float)delta
		);
		if (_isAttacking)
		{
			return;
		}

		SetIdleFrame();

		if (GlobalPosition.DistanceSquaredTo(_player.GlobalPosition)
				> DetectionRange * DetectionRange
			|| _attackIntervalRemaining > 0.0f)
		{
			return;
		}

		StartAttack();
	}

	public void TakeDamage(float damage = 1.0f, Vector2 knockbackDirection = default)
	{
		if (_isDefeated || IsBuried)
		{
			return;
		}

		if (damage <= 0.0f || !float.IsFinite(damage))
		{
			GD.PushError("WormEnemy received invalid damage.");
			return;
		}

		_currentHealth = Mathf.Max(0.0f, _currentHealth - damage);
		_isDefeated = _currentHealth <= 0.0f;
		if (_isDefeated)
		{
			_sprite.Stop();
			CollisionLayer = BuriedCollisionLayer;
			_projectileHurtbox.CollisionLayer = BuriedCollisionLayer;
			EmitSignal(SignalName.Defeated);
		}

		FlashAfterHit(_isDefeated);
	}

	private bool HasAttackAnimation(string animationName)
	{
		return _sprite.SpriteFrames.HasAnimation(animationName)
			&& _sprite.SpriteFrames.GetFrameCount(animationName) >= 15;
	}

	private void OnSpriteFrameChanged()
	{
		if (_isDefeated)
		{
			return;
		}

		UpdateCollisionLayer();
		if (_sprite.Frame == OrbLaunchFrame && !_orbLaunchedThisCycle)
		{
			_orbLaunchedThisCycle = true;
			LaunchOrbAtPlayer();
		}
	}

	private void OnAnimationFinished()
	{
		if (_isDefeated)
		{
			return;
		}

		_isAttacking = false;
		SetIdleFrame();
		UpdateCollisionLayer();
	}

	private void StartAttack()
	{
		string animation = _player.GlobalPosition.X >= GlobalPosition.X
			? "attack_direita"
			: "attack_esquerda";
		_isAttacking = true;
		_orbLaunchedThisCycle = false;
		_attackIntervalRemaining = AttackIntervalSeconds;
		_sprite.Play(animation);
	}

	private void SetIdleFrame()
	{
		if (_sprite.IsPlaying() || _sprite.Frame != 0)
		{
			_sprite.Stop();
			_sprite.Frame = 0;
		}
	}

	private void UpdateCollisionLayer()
	{
		bool isBuried = IsBuried;
		CollisionLayer = isBuried
			? BuriedCollisionLayer
			: VisibleCollisionLayer;
		_projectileHurtbox.CollisionLayer = isBuried
			? BuriedCollisionLayer
			: ProjectileHurtboxCollisionLayer;
	}

	private void LaunchOrbAtPlayer()
	{
		if (!GodotObject.IsInstanceValid(_player)
			|| _player.IsQueuedForDeletion())
		{
			GD.PushError("WormEnemy cannot launch an orb because the player is unavailable.");
			return;
		}

		if (GetParent() is not Node2D parent)
		{
			GD.PushError("WormEnemy cannot launch an orb without a Node2D parent.");
			return;
		}

		Vector2 direction = (_player.GlobalPosition - GlobalPosition).Normalized();
		if (direction == Vector2.Zero)
		{
			direction = Vector2.Right;
		}

		WormOrb orb = OrbScene.Instantiate<WormOrb>();
		orb.Position = parent.ToLocal(GlobalPosition + direction * OrbSpawnDistance);
		parent.AddChild(orb);
		orb.Launch(direction);
	}

	private void FlashAfterHit(bool defeated)
	{
		if (_hitFlashTween != null && _hitFlashTween.IsRunning())
		{
			_hitFlashTween.Kill();
		}

		Color modulation = _sprite.Modulate;
		modulation.A = _originalSpriteAlpha;
		_sprite.Modulate = modulation;

		Tween tween = CreateTween();
		_hitFlashTween = tween;
		for (int pulse = 0; pulse < 2; pulse++)
		{
			tween.TweenProperty(
				_sprite,
				"modulate:a",
				_originalSpriteAlpha * 0.25f,
				0.07
			);
			tween.TweenProperty(
				_sprite,
				"modulate:a",
				_originalSpriteAlpha,
				0.07
			);
		}

		if (defeated)
		{
			tween.TweenCallback(Callable.From(() => QueueFree()));
		}
	}
}

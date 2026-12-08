using Godot;

public partial class BatEnemy : CharacterBody2D
{
	private const float KnockbackSpeed = 90.0f;
	private const float KnockbackDurationSeconds = 0.14f;

	[Signal]
	public delegate void DefeatedEventHandler();

	[Export(PropertyHint.Range, "1,200,1")]
	public float MoveSpeed { get; set; } = 46.0f;

	[Export(PropertyHint.Range, "1,100,1")]
	public float AttackRange { get; set; } = 22.0f;

	[Export(PropertyHint.Range, "0.1,10,0.1")]
	public float AttackCooldownSeconds { get; set; } = 1.0f;

	[Export(PropertyHint.Range, "1,10,1")]
	public int AttackDamage { get; set; } = 1;

	[Export(PropertyHint.Range, "1,20,1")]
	public int MaxHealth { get; set; } = 2;

	private AnimatedSprite2D _sprite = null!;
	private Player _player = null!;
	private float _currentHealth;
	private float _attackCooldownRemaining;
	private float _knockbackRemaining;
	private float _originalSpriteAlpha;
	private Vector2 _knockbackDirection;
	private Vector2 _avoidanceDirection;
	private Tween _hitFlashTween = null!;
	private bool _isFacingLeft;
	private bool _isDefeated;

	public bool IsDefeated => _isDefeated;

	public override void _EnterTree()
	{
		AddToGroup("enemies");
	}

	public override void _Ready()
	{
		if (!float.IsFinite(MoveSpeed)
			|| MoveSpeed <= 0.0f
			|| !float.IsFinite(AttackRange)
			|| AttackRange <= 0.0f
			|| !float.IsFinite(AttackCooldownSeconds)
			|| AttackCooldownSeconds <= 0.0f
			|| AttackDamage < 1
			|| MaxHealth < 1)
		{
			GD.PushError("BatEnemy has invalid movement, attack, or health settings.");
			return;
		}

		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		_currentHealth = MaxHealth;
		_originalSpriteAlpha = _sprite.Modulate.A;
		_player = GetTree().GetFirstNodeInGroup("player") as Player;
		if (_player == null)
		{
			GD.PushError("BatEnemy could not find the player.");
			return;
		}

		_sprite.Play("walk_right");
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_isDefeated || _player == null)
		{
			return;
		}

		_attackCooldownRemaining = Mathf.Max(
			0.0f,
			_attackCooldownRemaining - (float)delta
		);

		if (_knockbackRemaining > 0.0f)
		{
			_knockbackRemaining = Mathf.Max(
				0.0f,
				_knockbackRemaining - (float)delta
			);
			Velocity = _knockbackDirection * KnockbackSpeed;
			MoveAndSlide();
			UpdateFacing(_knockbackDirection);
			return;
		}

		Vector2 toPlayer = _player.GlobalPosition - GlobalPosition;
		if (toPlayer.Length() <= AttackRange)
		{
			Velocity = Vector2.Zero;
			MoveAndSlide();
			if (_attackCooldownRemaining <= 0.0f)
			{
				AttackPlayer();
			}

			return;
		}

		Vector2 direction = ObstacleAvoidance.GetDirection(
			this,
			_player.GlobalPosition,
			ref _avoidanceDirection,
			AttackRange
		);
		UpdateFacing(direction);
		Velocity = direction * MoveSpeed;
		MoveAndSlide();
	}

	public void TakeDamage(float damage = 1.0f, Vector2 knockbackDirection = default)
	{
		if (_isDefeated)
		{
			return;
		}

		if (damage <= 0.0f || !float.IsFinite(damage))
		{
			GD.PushError("BatEnemy received invalid damage.");
			return;
		}

		_currentHealth = Mathf.Max(0.0f, _currentHealth - damage);
		_isDefeated = _currentHealth <= 0.0f;
		if (_isDefeated)
		{
			Velocity = Vector2.Zero;
			EmitSignal(SignalName.Defeated);
		}
		else if (knockbackDirection.LengthSquared() > Mathf.Epsilon)
		{
			_knockbackDirection = knockbackDirection.Normalized();
			_knockbackRemaining = KnockbackDurationSeconds;
			_attackCooldownRemaining = Mathf.Max(
				_attackCooldownRemaining,
				AttackCooldownSeconds
			);
		}

		FlashAfterHit(_isDefeated);
	}

	private void AttackPlayer()
	{
		PlayerHealth health = GetTree().GetFirstNodeInGroup("player_health") as PlayerHealth;
		if (health == null)
		{
			GD.PushError("BatEnemy could not find the player's health component.");
		}
		else
		{
			health.TakeDamage(AttackDamage);
		}

		_attackCooldownRemaining = AttackCooldownSeconds;
	}

	private void UpdateFacing(Vector2 direction)
	{
		if (Mathf.Abs(direction.X) <= Mathf.Epsilon)
		{
			return;
		}

		_isFacingLeft = direction.X < 0.0f;
		_sprite.FlipH = !_isFacingLeft;
		string animation = "walk_right";
		if (_sprite.Animation != animation)
		{
			_sprite.Play(animation);
		}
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
		for (int pulse = 0; pulse < 3; pulse++)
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

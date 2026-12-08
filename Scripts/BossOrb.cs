using Godot;

public partial class BossOrb : Area2D
{
	[Export(PropertyHint.Range, "1,500,1")]
	public float Speed { get; set; } = 120.0f;

	[Export(PropertyHint.Range, "0.1,10,0.1")]
	public float Damage { get; set; } = 1.0f;

	[Export(PropertyHint.Range, "1,500,1")]
	public float ExplosionTriggerRadius { get; set; } = 48.0f;

	[Export(PropertyHint.Range, "1,500,1")]
	public float ExplosionDamageRadius { get; set; } = 64.0f;

	[Export(PropertyHint.Range, "1,20,1")]
	public float LifetimeSeconds { get; set; } = 8.0f;

	public StringName AttackAnimation { get; set; } = "normal";
	public Vector2 TargetPosition { get; set; }

	private AnimatedSprite2D _sprite = null!;
	private Player _player = null!;
	private Vector2 _direction;
	private float _lifetimeRemaining;
	private bool _isExplosive;
	private bool _isExploding;
	private bool _damageApplied;

	public override void _Ready()
	{
		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		_player = GetTree().GetFirstNodeInGroup("player") as Player;
		_lifetimeRemaining = LifetimeSeconds;
		_isExplosive = AttackAnimation == "explosao_horizontal"
			|| AttackAnimation == "explosao_vertical";

		if (!float.IsFinite(Speed)
			|| Speed <= 0.0f
			|| !float.IsFinite(Damage)
			|| Damage <= 0.0f
			|| !float.IsFinite(ExplosionTriggerRadius)
			|| ExplosionTriggerRadius <= 0.0f
			|| !float.IsFinite(ExplosionDamageRadius)
			|| ExplosionDamageRadius <= 0.0f
			|| !float.IsFinite(LifetimeSeconds)
			|| LifetimeSeconds <= 0.0f)
		{
			GD.PushError("BossOrb has invalid movement, damage, or lifetime settings.");
			QueueFree();
			return;
		}

		if (_player == null)
		{
			GD.PushError("BossOrb could not find the player.");
			QueueFree();
			return;
		}

		_direction = (TargetPosition - GlobalPosition).Normalized();
		if (_direction.LengthSquared() <= Mathf.Epsilon)
		{
			_direction = Vector2.Down;
		}

		if (!IsSupportedAnimation(AttackAnimation)
			|| !_sprite.SpriteFrames.HasAnimation(AttackAnimation))
		{
			GD.PushError($"BossOrb has an unsupported attack animation: {AttackAnimation}.");
			QueueFree();
			return;
		}

		_sprite.AnimationFinished += OnAnimationFinished;
		_sprite.Animation = AttackAnimation;
		_sprite.Frame = 0;
		_sprite.Stop();

		if (_isExplosive)
		{
			_sprite.SpriteFrames.SetAnimationLoopMode(
				AttackAnimation,
				SpriteFrames.LoopMode.None
			);
		}
		else
		{
			_sprite.Rotation = _direction.Angle() + Mathf.Pi / 2.0f;
			_sprite.Play(AttackAnimation);
		}

		BodyEntered += OnBodyEntered;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_isExploding || _player == null)
		{
			if (_isExploding)
			{
				TryApplyExplosionDamage();
			}

			return;
		}

		_lifetimeRemaining -= (float)delta;
		if (_lifetimeRemaining <= 0.0f)
		{
			if (_isExplosive)
			{
				StartExplosion();
			}
			else
			{
				QueueFree();
			}

			return;
		}

		GlobalPosition += _direction * Speed * (float)delta;
		if (_isExplosive
			&& GlobalPosition.DistanceTo(_player.GlobalPosition)
				<= ExplosionTriggerRadius)
		{
			StartExplosion();
		}
	}

	private void OnBodyEntered(Node2D body)
	{
		if (body.IsInGroup("player"))
		{
			if (_isExplosive)
			{
				StartExplosion();
				TryApplyExplosionDamage();
			}
			else
			{
				ApplyDamage();
				QueueFree();
			}

			return;
		}

		if (body is StaticBody2D)
		{
			if (_isExplosive)
			{
				StartExplosion();
			}
			else
			{
				QueueFree();
			}
		}
	}

	private void StartExplosion()
	{
		if (!_isExplosive || _isExploding)
		{
			return;
		}

		_isExploding = true;
		_sprite.Play(AttackAnimation);
		TryApplyExplosionDamage();
	}

	private void TryApplyExplosionDamage()
	{
		if (_player == null
			|| _damageApplied
			|| GlobalPosition.DistanceTo(_player.GlobalPosition)
				> ExplosionDamageRadius)
		{
			return;
		}

		ApplyDamage();
	}

	private void ApplyDamage()
	{
		if (_damageApplied)
		{
			return;
		}

		PlayerHealth health = _player.GetNodeOrNull<PlayerHealth>("Health")!;
		if (health == null)
		{
			GD.PushError("BossOrb could not find the player's health component.");
			return;
		}

		_damageApplied = true;
		health.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Damage)));
	}

	private void OnAnimationFinished()
	{
		if (_isExploding)
		{
			QueueFree();
		}
	}

	private static bool IsSupportedAnimation(StringName animation)
	{
		return animation == "normal"
			|| animation == "explosao_horizontal"
			|| animation == "explosao_vertical";
	}
}

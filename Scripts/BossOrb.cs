using Godot;

public partial class BossOrb : Area2D
{
	[Export(PropertyHint.Range, "1,500,1")]
	public float Speed { get; set; } = 120.0f;

	[Export(PropertyHint.Range, "0.1,10,0.1")]
	public float Damage { get; set; } = 1.0f;

	[Export(PropertyHint.Range, "1,500,1")]
	public float ExplosionTriggerRadius { get; set; } = 48.0f;

	[Export(PropertyHint.Range, "0.1,2,0.05")]
	public float ExplosionDamageDelaySeconds { get; set; } = 0.8f;

	[Export(PropertyHint.Range, "1,20,1")]
	public float LifetimeSeconds { get; set; } = 8.0f;

	public StringName AttackAnimation { get; set; } = "normal";
	public Vector2 TargetPosition { get; set; }

	private AnimatedSprite2D _sprite = null!;
	private Player _player = null!;
	private PlayerHealth _playerHealth = null!;
	private CollisionShape2D _playerCollisionNode = null!;
	private RectangleShape2D _playerCollisionShape = null!;
	private Vector2 _direction;
	private Vector2 _explosionHalfExtents;
	private float _travelDistanceRemaining;
	private float _lifetimeRemaining;
	private float _explosionDamageDelayRemaining;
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
			|| !float.IsFinite(ExplosionDamageDelaySeconds)
			|| ExplosionDamageDelaySeconds <= 0.0f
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

		_playerHealth = _player.GetNodeOrNull<PlayerHealth>("Health")!;
		_playerCollisionNode = _player.GetNodeOrNull<CollisionShape2D>("CollisionShape2D")!;
		if (_playerHealth == null
			|| _playerCollisionNode?.Shape is not RectangleShape2D playerShape)
		{
			GD.PushError("BossOrb requires the player's health and rectangular collision shape.");
			QueueFree();
			return;
		}
		_playerCollisionShape = playerShape;

		Vector2 targetOffset = TargetPosition - GlobalPosition;
		_travelDistanceRemaining = targetOffset.Length();
		if (_travelDistanceRemaining <= Mathf.Epsilon)
		{
			GD.PushError("BossOrb requires a target position different from its spawn position.");
			QueueFree();
			return;
		}

		_direction = targetOffset / _travelDistanceRemaining;

		if (!IsSupportedAnimation(AttackAnimation)
			|| !_sprite.SpriteFrames.HasAnimation(AttackAnimation))
		{
			GD.PushError($"BossOrb has an unsupported attack animation: {AttackAnimation}.");
			QueueFree();
			return;
		}

		if (_isExplosive)
		{
			int frameCount = _sprite.SpriteFrames.GetFrameCount(AttackAnimation);
			double animationSpeed = _sprite.SpriteFrames.GetAnimationSpeed(AttackAnimation);
			if (frameCount <= 0
				|| !double.IsFinite(animationSpeed)
				|| animationSpeed <= 0.0f
				|| ExplosionDamageDelaySeconds >= frameCount / animationSpeed)
			{
				GD.PushError("BossOrb explosion damage delay must fit within its animation.");
				QueueFree();
				return;
			}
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
			_explosionHalfExtents =
				_sprite.SpriteFrames.GetFrameTexture(AttackAnimation, 0).GetSize()
				* _sprite.GlobalScale
				* 0.5f;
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
				_explosionDamageDelayRemaining = Mathf.Max(
					0.0f,
					_explosionDamageDelayRemaining - (float)delta
				);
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

		float travelDistance = Mathf.Min(
			_travelDistanceRemaining,
			Speed * (float)delta
		);
		GlobalPosition += _direction * travelDistance;
		_travelDistanceRemaining -= travelDistance;
		if (_isExplosive
			&& GlobalPosition.DistanceTo(_player.GlobalPosition)
				<= ExplosionTriggerRadius)
		{
			StartExplosion();
			return;
		}

		if (_travelDistanceRemaining <= Mathf.Epsilon)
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

	private void OnBodyEntered(Node2D body)
	{
		if (body.IsInGroup("player"))
		{
			if (_isExplosive)
			{
				StartExplosion();
			}
			else
			{
				ApplyDamage();
				QueueFree();
			}

			return;
		}
	}

	private void StartExplosion()
	{
		if (!_isExplosive || _isExploding)
		{
			return;
		}

		_isExploding = true;
		_explosionDamageDelayRemaining = ExplosionDamageDelaySeconds;
		_sprite.Play(AttackAnimation);
	}

	private void TryApplyExplosionDamage()
	{
		if (_player == null
			|| _damageApplied
			|| _explosionDamageDelayRemaining > 0.0f
			|| !PlayerOverlapsExplosion())
		{
			return;
		}

		ApplyDamage();
	}

	private bool PlayerOverlapsExplosion()
	{
		Vector2 explosionHalfExtents = AttackAnimation == "explosao_horizontal"
			? _explosionHalfExtents
			: new Vector2(_explosionHalfExtents.Y, _explosionHalfExtents.X);
		Vector2 playerHalfExtents =
			_playerCollisionShape.Size * _playerCollisionNode.GlobalScale * 0.5f;
		Vector2 distance = _playerCollisionNode.GlobalPosition - GlobalPosition;

		return Mathf.Abs(distance.X) <= explosionHalfExtents.X + playerHalfExtents.X
			&& Mathf.Abs(distance.Y) <= explosionHalfExtents.Y + playerHalfExtents.Y;
	}

	private void ApplyDamage()
	{
		if (_damageApplied)
		{
			return;
		}

		_damageApplied = true;
		_playerHealth.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Damage)));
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

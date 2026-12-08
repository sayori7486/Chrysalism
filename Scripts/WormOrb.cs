using Godot;

public partial class WormOrb : Area2D
{
	[Export(PropertyHint.Range, "1,500,1")]
	public float Speed { get; set; } = 110.0f;

	[Export(PropertyHint.Range, "1,10,1")]
	public int Damage { get; set; } = 1;

	[Export(PropertyHint.Range, "1,60,1")]
	public float LifetimeSeconds { get; set; } = 20.0f;

	private AnimatedSprite2D _sprite = null!;
	private Vector2 _direction;
	private float _lifetimeRemaining;
	private bool _launched;
	private bool _spent;

	public override void _Ready()
	{
		if (!float.IsFinite(Speed)
			|| Speed <= 0.0f
			|| Damage < 1
			|| !float.IsFinite(LifetimeSeconds)
			|| LifetimeSeconds <= 0.0f)
		{
			GD.PushError("WormOrb has invalid movement, damage, or lifetime settings.");
			QueueFree();
			return;
		}

		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		if (!_sprite.SpriteFrames.HasAnimation("default")
			|| _sprite.SpriteFrames.GetFrameCount("default") != 3)
		{
			GD.PushError("WormOrb requires a three-frame default animation.");
			QueueFree();
			return;
		}

		_sprite.SpriteFrames.SetAnimationLoopMode(
			"default",
			SpriteFrames.LoopMode.None
		);
		_sprite.AnimationFinished += HoldFinalFrame;
		_sprite.Play("default");
		BodyEntered += OnBodyEntered;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!_launched || _spent)
		{
			return;
		}

		GlobalPosition += _direction * Speed * (float)delta;
		_lifetimeRemaining -= (float)delta;
		if (_lifetimeRemaining <= 0.0f)
		{
			QueueFree();
		}
	}

	public void Launch(Vector2 direction)
	{
		if (direction.LengthSquared() <= Mathf.Epsilon)
		{
			GD.PushError("WormOrb cannot be launched with a zero direction.");
			QueueFree();
			return;
		}

		_direction = direction.Normalized();
		_lifetimeRemaining = LifetimeSeconds;
		_launched = true;
	}

	private void HoldFinalFrame()
	{
		_sprite.Stop();
		_sprite.Frame = _sprite.SpriteFrames.GetFrameCount("default") - 1;
		_sprite.FrameProgress = 0.0f;
	}

	private void OnBodyEntered(Node2D body)
	{
		if (_spent)
		{
			return;
		}

		if (body is StaticBody2D)
		{
			return;
		}

		if (body is Player || body.IsInGroup("player"))
		{
			_spent = true;
			PlayerHealth health = GetTree().GetFirstNodeInGroup("player_health") as PlayerHealth;
			if (health == null)
			{
				GD.PushError("WormOrb could not find the player's health component.");
			}
			else
			{
				health.TakeDamage(Damage);
			}

			QueueFree();
		}
	}
}

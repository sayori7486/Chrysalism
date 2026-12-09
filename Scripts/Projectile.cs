using Godot;

public partial class Projectile : Area2D
{
	[Signal]
	public delegate void EnemyHitEventHandler();

	[Export]
	public float Speed { get; set; } = 150.0f;

	[Export(PropertyHint.Range, "0.1,20,0.1")]
	public float Damage { get; set; } = 1.0f;

	[Export]
	public float LifetimeSeconds { get; set; } = 3.0f;

	public bool PierceStaticBodies { get; set; }

	[Export(PropertyHint.Range, "0,1000,1")]
	public float FadeStartDistance { get; set; } = 180.0f;

	[Export(PropertyHint.Range, "1,500,1")]
	public float FadeDistance { get; set; } = 50.0f;

	public Vector2 Direction { get; set; } = Vector2.Right;

	private AnimatedSprite2D _sprite = null!;
	private float _initialAlpha;
	private float _distanceTravelled;
	private float _lifetimeRemaining;
	private bool _hitEnemy;

	public override void _Ready()
	{
		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		_sprite.Play("travel");
		_initialAlpha = _sprite.Modulate.A;
		_lifetimeRemaining = LifetimeSeconds;
		BodyEntered += OnBodyEntered;
		AreaEntered += OnAreaEntered;
	}

	public override void _PhysicsProcess(double delta)
	{
		Vector2 movement = Direction * Speed * (float)delta;
		GlobalPosition += movement;
		_distanceTravelled += movement.Length();
		_lifetimeRemaining -= (float)delta;

		float fadeProgress = Mathf.Clamp(
			(_distanceTravelled - FadeStartDistance) / FadeDistance,
			0.0f,
			1.0f
		);
		Color modulation = _sprite.Modulate;
		modulation.A = _initialAlpha * (1.0f - fadeProgress);
		_sprite.Modulate = modulation;

		if (fadeProgress >= 1.0f || _lifetimeRemaining <= 0.0f)
		{
			QueueFree();
		}
	}

	private void OnBodyEntered(Node2D body)
	{
		if (_hitEnemy)
		{
			return;
		}

		if (body.IsInGroup("player") || body is CatFollower or Collectible)
		{
			return;
		}

		if (PierceStaticBodies && body is StaticBody2D)
		{
			return;
		}

		bool hitEnemy = false;
		if (body is KenopsiaBoss kenopsia && kenopsia.IsActive && !kenopsia.IsDefeated)
		{
			kenopsia.TakeDamage(Damage, Direction);
			hitEnemy = true;
		}
		else if (body is SlimeEnemy slime && !slime.IsDefeated)
		{
			slime.TakeDamage(Damage, Direction);
			hitEnemy = true;
		}
		else if (body is BatEnemy bat && !bat.IsDefeated)
		{
			bat.TakeDamage(Damage, Direction);
			hitEnemy = true;
		}
		else if (body is WormEnemy worm && !worm.IsDefeated && !worm.IsBuried)
		{
			worm.TakeDamage(Damage, Direction);
			hitEnemy = true;
		}

		if (hitEnemy)
		{
			_hitEnemy = true;
			EmitSignal(SignalName.EnemyHit);
		}

		QueueFree();
	}

	private void OnAreaEntered(Area2D area)
	{
		if (_hitEnemy
			|| area.GetParent() is not WormEnemy worm
			|| worm.IsDefeated
			|| worm.IsBuried)
		{
			return;
		}

		_hitEnemy = true;
		worm.TakeDamage(Damage, Direction);
		EmitSignal(SignalName.EnemyHit);
		QueueFree();
	}
}

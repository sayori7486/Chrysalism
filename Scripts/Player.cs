using System.Collections.Generic;
using Godot;

public partial class Player : CharacterBody2D
{
	private const float DamageBoostMultiplier = 1.5f;
	private const float DashStaminaCost = 0.5f;
	private const float DashDurationSeconds = 0.15f;
	private const float DashSpeedMultiplier = 3.0f;
	private const float DashInputBufferSeconds = 0.2f;
	private const float StaminaRecoveryDelaySeconds = 2.0f;
	private const float StaminaRecoveryDurationSeconds = 0.75f;
	private const int SuccessfulHitsForUltimate = 5;
	private const int UltimateImpactFrame = 3;
	private const float UltimateDamage = 5.0f;
	private const float UltimateHorizontalSpriteOffset = 101.0f;
	private const float UltimateVerticalSpriteOffset = 6.0f;
	private const float BossArenaCameraMinimumY = -550.0f;

	[Signal]
	public delegate void StaminaChangedEventHandler(float currentStamina);

	[Signal]
	public delegate void UltimateChargeChangedEventHandler(int hits);

	public enum MovementAnimationSet
	{
		Walk,
		Staff
	}

	[Export]
	public float Speed { get; set; } = 120.0f;

	[Export]
	public MovementAnimationSet AnimationSet { get; set; } = MovementAnimationSet.Walk;

	[Export]
	public PackedScene ProjectileScene { get; set; } = null!;

	[Export(PropertyHint.Range, "0.1,20,0.1")]
	public float BaseProjectileDamage { get; set; } = 1.0f;

	[Export(PropertyHint.Range, "0,4,1")]
	public int ProjectileLaunchFrame { get; set; } = 3;

	[Export]
	public bool FollowPlayer { get; set; } = false;

	[Export]
	public Rect2 CameraLimits { get; set; } = new Rect2(0, 0, 320, 256);

	private AnimatedSprite2D _sprite = null!;
	private Camera2D _camera = null!;
	private PlayerHealth _health = null!;
	private Vector2 _baseSpriteOffset;
	private readonly Dictionary<Collectible.EffectType, float> _activeEffects = new();
	private static readonly Collectible.EffectType[] TimedEffects =
	[
		Collectible.EffectType.DamageBoost,
		Collectible.EffectType.SpeedBoost,
		Collectible.EffectType.Slowdown,
		Collectible.EffectType.Rainbow
	];
	private readonly List<PhysicsBody2D> _dashCollisionExceptions = new();
	private Color _baseSpriteColor;
	private float _rainbowHue;
	private string _facing = "down";
	private float _stamina = 1.0f;
	private float _dashTimeRemaining;
	private float _dashInputBufferRemaining;
	private float _staminaRecoveryDelayRemaining;
	private Vector2 _dashDirection;
	private bool _isRecoveringStamina;
	private float _healthIncreaseTintRemaining;
	private bool _isAttacking;
	private bool _attackEffectTriggered;
	private bool _isUsingUltimate;
	private int _ultimateHitCharge;
	private bool _debugInfiniteStamina;
	private bool _bossArenaActive;
	private bool _bossEntranceEffectPlayed;
	private bool _bossCameraAdjusted;
	private Vector2 _cameraZoomBeforeBoss;
	private Vector2 _cameraOffsetBeforeBoss;
	private int _cameraLimitTopBeforeBoss;

	public float Stamina => _stamina;
	public int UltimateHitCharge => _ultimateHitCharge;
	public bool IsUltimateReady => _ultimateHitCharge >= SuccessfulHitsForUltimate;

	public void SetDebugInfiniteStamina(bool enabled)
	{
		if (!OS.IsDebugBuild())
		{
			return;
		}

		_debugInfiniteStamina = enabled;
		if (enabled)
		{
			SetStamina(1.0f);
		}
	}

	public void DebugRefillStamina()
	{
		if (OS.IsDebugBuild())
		{
			SetStamina(1.0f);
		}
	}

	public void DebugChargeUltimate()
	{
		if (!OS.IsDebugBuild())
		{
			return;
		}

		_ultimateHitCharge = SuccessfulHitsForUltimate;
		EmitSignal(SignalName.UltimateChargeChanged, _ultimateHitCharge);
	}

	public void DebugTeleport(Vector2 globalPosition)
	{
		if (!OS.IsDebugBuild())
		{
			return;
		}

		GlobalPosition = globalPosition;
		Velocity = Vector2.Zero;
	}

	public void SetBossArenaActive(bool active)
	{
		_bossArenaActive = active;
		if (active)
		{
			return;
		}

		_bossEntranceEffectPlayed = false;
		if (_camera == null || !_bossCameraAdjusted)
		{
			return;
		}

		_camera.TopLevel = false;
		_camera.Zoom = _cameraZoomBeforeBoss;
		_camera.Offset = _cameraOffsetBeforeBoss;
		_camera.LimitTop = _cameraLimitTopBeforeBoss;
		_camera.MakeCurrent();
		_bossCameraAdjusted = false;
	}

	public void EnterBossArena(float zoom)
	{
		_bossArenaActive = true;
		if (_camera == null
			|| !_camera.Enabled
			|| !float.IsFinite(zoom)
			|| zoom <= 0.0f)
		{
			GD.PushError("Player cannot enter the boss arena without a valid camera and zoom.");
			return;
		}

		if (!_bossCameraAdjusted)
		{
			_cameraZoomBeforeBoss = _camera.Zoom;
			_cameraOffsetBeforeBoss = _camera.Offset;
			_cameraLimitTopBeforeBoss = _camera.LimitTop;
		}

		_camera.TopLevel = false;
		_camera.Zoom = new Vector2(zoom, zoom);
		_camera.LimitTop = Mathf.RoundToInt(
			BossArenaCameraMinimumY - GetViewportRect().Size.Y / (2.0f * zoom)
		);
		_camera.MakeCurrent();
		_bossCameraAdjusted = true;
		PlayBossAppearanceEffect();
	}

	public void PlayBossAppearanceEffect()
	{
		if (_camera == null || !_camera.Enabled || _bossEntranceEffectPlayed)
		{
			return;
		}

		_bossEntranceEffectPlayed = true;
		Vector2 originalOffset = _camera.Offset;
		Vector2[] shakeOffsets =
		[
			new(12.0f, -7.0f),
			new(-10.0f, 8.0f),
			new(8.0f, 5.0f),
			new(-6.0f, -4.0f),
			new(3.0f, 2.0f)
		];
		Tween shakeTween = CreateTween();
		foreach (Vector2 shakeOffset in shakeOffsets)
		{
			shakeTween.TweenProperty(
				_camera,
				"offset",
				originalOffset + shakeOffset,
				0.06f
			);
		}

		shakeTween.TweenProperty(_camera, "offset", originalOffset, 0.1f);
	}

	public override void _EnterTree()
	{
		AddToGroup("player");
	}

	public override void _Ready()
	{
		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		_baseSpriteOffset = _sprite.Offset;
		_camera = GetNodeOrNull<Camera2D>("Camera2D");
		_health = GetNodeOrNull<PlayerHealth>("Health")!;
		ConfigureCamera();

		if (_sprite.SpriteFrames == null)
		{
			GD.PushError("Player AnimatedSprite2D has no SpriteFrames resource.");
			return;
		}

		if (_health == null)
		{
			GD.PushError("Player could not find its PlayerHealth component.");
		}

		_baseSpriteColor = _sprite.Modulate;

		foreach (string direction in new[] { "down", "left", "right", "up" })
		{
			_sprite.SpriteFrames.SetAnimationLoopMode(
				$"attack_{direction}",
				SpriteFrames.LoopMode.None
			);
		}

		foreach (string direction in new[] { "down", "right", "up" })
		{
			string animationName = $"ult_{direction}";
			if (!_sprite.SpriteFrames.HasAnimation(animationName)
				|| _sprite.SpriteFrames.GetFrameCount(animationName)
					<= UltimateImpactFrame)
			{
				GD.PushError(
					$"Player requires a '{animationName}' animation with enough frames to hit with its ultimate."
				);
				return;
			}

			_sprite.SpriteFrames.SetAnimationLoopMode(
				animationName,
				SpriteFrames.LoopMode.None
			);
		}

		_sprite.AnimationFinished += OnAnimationFinished;
		_sprite.FrameChanged += OnAttackFrameChanged;
		PlayAnimation(GetIdleAnimationName());
	}

	public override void _Process(double delta)
	{
		if (_activeEffects.Count == 0 && _healthIncreaseTintRemaining <= 0.0f)
		{
			return;
		}

		bool effectExpired = false;
		foreach (Collectible.EffectType effect in TimedEffects)
		{
			if (!_activeEffects.TryGetValue(effect, out float remaining))
			{
				continue;
			}

			remaining -= (float)delta;
			if (remaining > 0.0f)
			{
				_activeEffects[effect] = remaining;
				continue;
			}

			_activeEffects.Remove(effect);
			effectExpired = true;
			if (effect == Collectible.EffectType.Rainbow)
			{
				_health.RemoveTemporaryMaxHealth();
			}
		}

		if (_healthIncreaseTintRemaining > 0.0f)
		{
			_healthIncreaseTintRemaining = Mathf.Max(
				0.0f,
				_healthIncreaseTintRemaining - (float)delta
			);
			effectExpired |= _healthIncreaseTintRemaining <= 0.0f;
		}

		if (HasEffect(Collectible.EffectType.Rainbow))
		{
			_rainbowHue = Mathf.PosMod(_rainbowHue + (float)delta * 0.5f, 1.0f);
			UpdateEffectAppearance();
		}
		else if (effectExpired)
		{
			UpdateEffectAppearance();
		}
	}

	public void ApplyCollectibleEffect(
		Collectible.EffectType effect,
		float durationSeconds
	)
	{
		switch (effect)
		{
			case Collectible.EffectType.None:
				return;
			case Collectible.EffectType.HealthIncrease:
				if (_health == null)
				{
					GD.PushError("Player cannot apply a health effect without PlayerHealth.");
					return;
				}

				if (durationSeconds <= 0.0f || !float.IsFinite(durationSeconds))
				{
					GD.PushError($"Collectible effect '{effect}' has an invalid duration.");
					return;
				}

				_health.IncreaseMaxHealth();
				_healthIncreaseTintRemaining += durationSeconds;
				UpdateEffectAppearance();
				return;
			case Collectible.EffectType.DamageBoost:
			case Collectible.EffectType.SpeedBoost:
			case Collectible.EffectType.Slowdown:
			case Collectible.EffectType.Rainbow:
				if (durationSeconds <= 0.0f || !float.IsFinite(durationSeconds))
				{
					GD.PushError($"Collectible effect '{effect}' has an invalid duration.");
					return;
				}

				if (effect == Collectible.EffectType.Rainbow && _health == null)
				{
					GD.PushError("Player cannot apply the rainbow effect without PlayerHealth.");
					return;
				}

				ApplyTemporaryEffect(effect, durationSeconds);
				return;
			default:
				GD.PushError($"Player received an unsupported collectible effect: {effect}.");
				return;
		}
	}

	private void ConfigureCamera()
	{
		if (_camera == null)
		{
			return;
		}

		_camera.Enabled = FollowPlayer;
		_camera.Zoom = new Vector2(0.7f, 0.7f);
		_camera.LimitLeft = (int)CameraLimits.Position.X;
		_camera.LimitTop = (int)CameraLimits.Position.Y;
		_camera.LimitRight = (int)(CameraLimits.Position.X + CameraLimits.Size.X);
		_camera.LimitBottom = (int)(CameraLimits.Position.Y + CameraLimits.Size.Y);

		if (FollowPlayer)
		{
			_camera.MakeCurrent();
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		float deltaSeconds = (float)delta;
		UpdateStamina(deltaSeconds);

		if (Input.IsActionJustPressed("dash"))
		{
			_dashInputBufferRemaining = DashInputBufferSeconds;
		}
		else
		{
			_dashInputBufferRemaining = Mathf.Max(
				0.0f,
				_dashInputBufferRemaining - deltaSeconds
			);
		}

		if (_dashTimeRemaining > 0.0f)
		{
			MoveDuringDash(deltaSeconds);
			return;
		}

		bool ultimatePressed = Input.IsActionJustPressed("ultimate");
		bool attackPressed = !ultimatePressed
			&& Input.IsActionJustPressed("attack");
		if (!_isAttacking && ultimatePressed && IsUltimateReady)
		{
			StartUltimate();
		}

		Vector2 direction = GetMovementDirection();
		if (!_isAttacking
			&& _dashInputBufferRemaining > 0.0f
			&& _stamina >= DashStaminaCost
			&& !_isRecoveringStamina)
		{
			StartDash(direction);
			MoveDuringDash(deltaSeconds);
			return;
		}

		if (AnimationSet == MovementAnimationSet.Staff
			&& !_isAttacking
			&& attackPressed)
		{
			StartAttack();
		}

		if (_isAttacking)
		{
			Velocity = Vector2.Zero;
			MoveAndSlide();
			return;
		}

		Velocity = direction * Speed * GetSpeedMultiplier();
		MoveAndSlide();

		if (direction == Vector2.Zero)
		{
			PlayAnimation(GetIdleAnimationName());
			return;
		}

		UpdateMovementAnimation(direction);
	}

	private Vector2 GetMovementDirection()
	{
		var direction = new Vector2(
			Input.GetAxis("move_left", "move_right"),
			Input.GetAxis("move_up", "move_down")
		);
		if (OS.GetName() == "Android" && direction != Vector2.Zero)
		{
			return direction.Normalized();
		}

		return direction.Length() > 1.0f ? direction.Normalized() : direction;
	}

	private float GetSpeedMultiplier()
	{
		float speedMultiplier = 1.0f;
		if (HasEffect(Collectible.EffectType.SpeedBoost))
		{
			speedMultiplier *= 1.25f;
		}

		if (HasEffect(Collectible.EffectType.Slowdown))
		{
			speedMultiplier *= 0.9f;
		}

		if (HasEffect(Collectible.EffectType.Rainbow))
		{
			speedMultiplier *= 1.15f;
		}

		return speedMultiplier;
	}

	private void StartDash(Vector2 movementDirection)
	{
		_dashDirection = movementDirection == Vector2.Zero
			? GetFacingDirection()
			: movementDirection;
		_dashTimeRemaining = DashDurationSeconds;
		_dashInputBufferRemaining = 0.0f;
		SetStamina(_stamina - DashStaminaCost);
		if (_stamina <= 0.0f && !_isRecoveringStamina)
		{
			_isRecoveringStamina = true;
			_staminaRecoveryDelayRemaining = StaminaRecoveryDelaySeconds;
		}
	}

	private Vector2 GetFacingDirection()
	{
		return _facing switch
		{
			"up" => Vector2.Up,
			"left" => Vector2.Left,
			"right" => Vector2.Right,
			_ => Vector2.Down,
		};
	}

	private void MoveDuringDash(float delta)
	{
		_dashTimeRemaining = Mathf.Max(0.0f, _dashTimeRemaining - delta);
		SetDashEnemyCollisionExceptions(true);
		Velocity = _dashDirection * Speed * GetSpeedMultiplier() * DashSpeedMultiplier;
		MoveAndSlide();
		UpdateMovementAnimation(_dashDirection);

		if (_dashTimeRemaining <= 0.0f)
		{
			Velocity = Vector2.Zero;
			SetDashEnemyCollisionExceptions(false);
		}
	}

	private void SetDashEnemyCollisionExceptions(bool enabled)
	{
		if (enabled)
		{
			foreach (Node node in GetTree().GetNodesInGroup("enemies"))
			{
				if (node is not PhysicsBody2D enemy || !enemy.IsInsideTree())
				{
					continue;
				}

				if (_dashCollisionExceptions.Contains(enemy))
				{
					continue;
				}

				AddCollisionExceptionWith(enemy);
				enemy.AddCollisionExceptionWith(this);
				_dashCollisionExceptions.Add(enemy);
			}

			return;
		}

		foreach (PhysicsBody2D enemy in _dashCollisionExceptions)
		{
			if (!GodotObject.IsInstanceValid(enemy) || !enemy.IsInsideTree())
			{
				continue;
			}

			RemoveCollisionExceptionWith(enemy);
			enemy.RemoveCollisionExceptionWith(this);
		}

		_dashCollisionExceptions.Clear();
	}

	private void UpdateStamina(float delta)
	{
		if (_debugInfiniteStamina)
		{
			SetStamina(1.0f);
			return;
		}

		if (_dashTimeRemaining > 0.0f)
		{
			return;
		}

		if (_isRecoveringStamina)
		{
			if (_staminaRecoveryDelayRemaining > 0.0f)
			{
				_staminaRecoveryDelayRemaining = Mathf.Max(
					0.0f,
					_staminaRecoveryDelayRemaining - delta
				);
				return;
			}

			SetStamina(_stamina + delta / StaminaRecoveryDurationSeconds);
			if (_stamina >= 1.0f)
			{
				_isRecoveringStamina = false;
			}
		}
	}

	private void SetStamina(float value)
	{
		float stamina = Mathf.Clamp(value, 0.0f, 1.0f);
		if (Mathf.IsEqualApprox(_stamina, stamina))
		{
			return;
		}

		_stamina = stamina;
		EmitSignal(SignalName.StaminaChanged, _stamina);
	}

	private void UpdateMovementAnimation(Vector2 direction)
	{
		if (Mathf.Abs(direction.X) > Mathf.Abs(direction.Y))
		{
			_facing = direction.X > 0.0f ? "right" : "left";
		}
		else if (direction != Vector2.Zero)
		{
			_facing = direction.Y > 0.0f ? "down" : "up";
		}

		string animationPrefix = AnimationSet == MovementAnimationSet.Staff ? "staff" : "walk";
		PlayAnimation($"{animationPrefix}_{_facing}");
	}

	private void StartAttack()
	{
		string animationName = $"attack_{_facing}";
		if (!_sprite.SpriteFrames.HasAnimation(animationName))
		{
			GD.PushError($"Player is missing the '{animationName}' animation.");
			return;
		}

		_isUsingUltimate = false;
		_sprite.FlipH = false;
		_sprite.Offset = _baseSpriteOffset;
		_isAttacking = true;
		_attackEffectTriggered = false;
		UpdateEffectAppearance();
		_sprite.Play(animationName);
	}

	private void StartUltimate()
	{
		string animationName = _facing == "left" ? "ult_right" : $"ult_{_facing}";
		if (!_sprite.SpriteFrames.HasAnimation(animationName)
			|| _sprite.SpriteFrames.GetFrameCount(animationName)
				<= UltimateImpactFrame)
		{
			GD.PushError($"Player is missing usable ultimate animation '{animationName}'.");
			return;
		}

		_isAttacking = true;
		_isUsingUltimate = true;
		_attackEffectTriggered = false;
		_ultimateHitCharge = 0;
		EmitSignal(SignalName.UltimateChargeChanged, _ultimateHitCharge);
		_sprite.FlipH = _facing == "left";
		float horizontalOffset = _facing switch
		{
			"right" => UltimateHorizontalSpriteOffset,
			"left" => -UltimateHorizontalSpriteOffset,
			_ => 0.0f,
		};
		_sprite.Offset = _baseSpriteOffset + new Vector2(
			horizontalOffset,
			UltimateVerticalSpriteOffset
		);
		UpdateEffectAppearance();
		_sprite.Play(animationName);
	}

	private void OnAttackFrameChanged()
	{
		if (!_isAttacking || _attackEffectTriggered)
		{
			return;
		}

		int effectFrame = _isUsingUltimate
			? UltimateImpactFrame
			: ProjectileLaunchFrame;
		if (_sprite.Frame != effectFrame)
		{
			return;
		}

		_attackEffectTriggered = true;
		if (_isUsingUltimate)
		{
			ApplyUltimateDamage();
			return;
		}

		SpawnProjectile();
	}

	private void OnAnimationFinished()
	{
		if (!_isAttacking)
		{
			return;
		}

		_isAttacking = false;
		_isUsingUltimate = false;
		_sprite.FlipH = false;
		_sprite.Offset = _baseSpriteOffset;
		UpdateEffectAppearance();
		PlayAnimation(GetIdleAnimationName());
	}

	private void SpawnProjectile()
	{
		if (ProjectileScene == null)
		{
			GD.PushError("Player has no ProjectileScene assigned.");
			return;
		}

		if (GetParent() is not Node2D parent)
		{
			GD.PushError("Player cannot spawn a projectile without a Node2D parent.");
			return;
		}

		Vector2 direction = _facing switch
		{
			"up" => Vector2.Up,
			"left" => Vector2.Left,
			"right" => Vector2.Right,
			_ => Vector2.Down,
		};

		Projectile projectile = ProjectileScene.Instantiate<Projectile>();
		projectile.Direction = direction;
		projectile.PierceStaticBodies = _bossArenaActive;
		projectile.EnemyHit += OnProjectileEnemyHit;
		float damageMultiplier = 1.0f;
		if (HasEffect(Collectible.EffectType.DamageBoost))
		{
			damageMultiplier *= DamageBoostMultiplier;
		}

		if (HasEffect(Collectible.EffectType.Rainbow))
		{
			damageMultiplier *= 1.15f;
		}

		projectile.Damage = Mathf.Max(0.1f, BaseProjectileDamage) * damageMultiplier;
		Vector2 spawnGlobalPosition = GlobalPosition + new Vector2(0.0f, -8.0f)
			+ direction * 12.0f;
		projectile.Position = parent.ToLocal(spawnGlobalPosition);
		parent.AddChild(projectile);
	}

	private void ApplyUltimateDamage()
	{
		Vector2 attackDirection = GetFacingDirection();
		Vector2 perpendicularDirection = new(
			-attackDirection.Y,
			attackDirection.X
		);
		if (!TryGetUltimateAttackBounds(
			attackDirection,
			perpendicularDirection,
			out float attackRange,
			out float attackHalfWidth
		))
		{
			return;
		}

		foreach (Node node in GetTree().GetNodesInGroup("enemies"))
		{
			if (node is not Node2D enemy || enemy.IsQueuedForDeletion())
			{
				continue;
			}

			Vector2 toEnemy = enemy.GlobalPosition - GlobalPosition;
			float distanceAlongAttack = toEnemy.Dot(attackDirection);
			float distanceAcrossAttack = Mathf.Abs(
				toEnemy.Dot(perpendicularDirection)
			);
			bool attackingKenopsia = _bossArenaActive && enemy is KenopsiaBoss;
			float enemyAttackRange = attackingKenopsia
				? 500.0f
				: attackRange;
			float enemyAttackHalfWidth = attackingKenopsia
				? 96.0f
				: attackHalfWidth;
			if (distanceAlongAttack < 0.0f
				|| distanceAlongAttack > enemyAttackRange
				|| distanceAcrossAttack > enemyAttackHalfWidth)
			{
				continue;
			}

			if (enemy is KenopsiaBoss kenopsia && !kenopsia.IsDefeated)
			{
				kenopsia.TakeDamage(UltimateDamage, attackDirection);
			}
			else if (enemy is SlimeEnemy slime && !slime.IsDefeated)
			{
				slime.TakeDamage(UltimateDamage, attackDirection);
			}
			else if (enemy is BatEnemy bat && !bat.IsDefeated)
			{
				bat.TakeDamage(UltimateDamage, attackDirection);
			}
			else if (enemy is WormEnemy worm
				&& !worm.IsDefeated
				&& !worm.IsBuried)
			{
				worm.TakeDamage(UltimateDamage, attackDirection);
			}
		}
	}

	private bool TryGetUltimateAttackBounds(
		Vector2 attackDirection,
		Vector2 perpendicularDirection,
		out float attackRange,
		out float attackHalfWidth
	)
	{
		attackRange = 0.0f;
		attackHalfWidth = 0.0f;
		Texture2D frameTexture = _sprite.SpriteFrames.GetFrameTexture(
			_sprite.Animation,
			_sprite.Frame
		);
		Rect2 visibleBounds = frameTexture.GetImage().GetUsedRect();
		if (visibleBounds.Size == Vector2.Zero)
		{
			GD.PushError(
				$"Ultimate animation '{_sprite.Animation}' frame {_sprite.Frame} has no visible pixels."
			);
			return false;
		}

		Vector2 textureCenter = frameTexture.GetSize() / 2.0f;
		Vector2[] visibleCorners =
		[
			visibleBounds.Position,
			new(visibleBounds.End.X, visibleBounds.Position.Y),
			new(visibleBounds.Position.X, visibleBounds.End.Y),
			visibleBounds.End
		];
		foreach (Vector2 visibleCorner in visibleCorners)
		{
			Vector2 spriteOffset = visibleCorner - textureCenter;
			if (_sprite.FlipH)
			{
				spriteOffset.X = -spriteOffset.X;
			}

			Vector2 visiblePoint = _sprite.ToGlobal(_sprite.Offset + spriteOffset);
			Vector2 fromPlayer = visiblePoint - GlobalPosition;
			attackRange = Mathf.Max(
				attackRange,
				fromPlayer.Dot(attackDirection)
			);
			attackHalfWidth = Mathf.Max(
				attackHalfWidth,
				Mathf.Abs(fromPlayer.Dot(perpendicularDirection))
			);
		}

		return true;
	}

	private void OnProjectileEnemyHit()
	{
		RegisterSuccessfulHit();
	}

	private void RegisterSuccessfulHit()
	{
		if (_ultimateHitCharge >= SuccessfulHitsForUltimate)
		{
			return;
		}

		_ultimateHitCharge++;
		EmitSignal(SignalName.UltimateChargeChanged, _ultimateHitCharge);
	}

	private string GetIdleAnimationName()
	{
		string animationPrefix = AnimationSet == MovementAnimationSet.Staff
			? "staff_idle"
			: "idle";
		return $"{animationPrefix}_{_facing}";
	}

	private void PlayAnimation(string animationName)
	{
		if (_sprite.SpriteFrames == null)
		{
			return;
		}

		if (_sprite.SpriteFrames.HasAnimation(animationName))
		{
			if (_sprite.Animation != animationName)
			{
				_sprite.Play(animationName);
			}
		}
	}

	private void ApplyTemporaryEffect(
		Collectible.EffectType effect,
		float durationSeconds
	)
	{
		if (effect == Collectible.EffectType.Rainbow && !HasEffect(effect))
		{
			_health.AddTemporaryMaxHealth();
		}

		float remainingDuration = _activeEffects.TryGetValue(effect, out float remaining)
			? remaining
			: 0.0f;
		_activeEffects[effect] = remainingDuration + durationSeconds;
		UpdateEffectAppearance();
	}

	private bool HasEffect(Collectible.EffectType effect)
	{
		return _activeEffects.ContainsKey(effect);
	}

	private void UpdateEffectAppearance()
	{
		_sprite.SpeedScale = _isAttacking && HasEffect(Collectible.EffectType.Rainbow)
			? 1.15f
			: 1.0f;

		Color tint;
		float tintStrength = 0.35f;
		if (HasEffect(Collectible.EffectType.Rainbow))
		{
			tint = Color.FromHsv(_rainbowHue, 0.75f, 1.0f);
		}
		else if (HasEffect(Collectible.EffectType.DamageBoost))
		{
			tint = new Color(1.0f, 0.15f, 0.15f);
			tintStrength = 0.65f;
		}
		else if (HasEffect(Collectible.EffectType.SpeedBoost))
		{
			tint = new Color(1.0f, 0.78f, 0.12f);
			tintStrength = 0.75f;
		}
		else if (HasEffect(Collectible.EffectType.Slowdown))
		{
			tint = new Color(0.55f, 0.12f, 1.0f);
			tintStrength = 0.85f;
		}
		else if (_healthIncreaseTintRemaining > 0.0f)
		{
			tint = new Color(0.72f, 1.0f, 0.72f);
			tintStrength = 0.55f;
		}
		else
		{
			tint = Colors.White;
		}

		Color modulation = _baseSpriteColor.Lerp(tint, tintStrength);
		modulation.A = _sprite.Modulate.A;
		_sprite.Modulate = modulation;
	}
}

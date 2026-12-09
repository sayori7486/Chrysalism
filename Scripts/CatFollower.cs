using System.Collections.Generic;
using Godot;

public partial class CatFollower : CharacterBody2D
{
	private const string ThroneCollisionGroup = "cat_ignore_throne";
	private const float ItemFetchIntervalSeconds = 15.0f;
	private const float ItemPickupDistance = 12.0f;
	private const float ItemDeliveryDistance = 28.0f;
	private const float FallbackAttackDurationSeconds = 0.6f;
	private static readonly Vector2 CarriedItemOffset = new(0.0f, -14.0f);

	private enum ItemFetchState
	{
		Following,
		GoingToItem,
		ReturningToPlayer
	}

	[Export]
	public bool WaitForDialogueBeforeFollowing { get; set; } = true;

	[Export]
	public float FollowSpeed { get; set; } = 130.0f;

	[Export]
	public float FollowDistance { get; set; } = 20.0f;

	[Export]
	public bool FetchItemsForPlayer { get; set; }

	[Export]
	public bool AttackEnemies { get; set; }

	[Export(PropertyHint.Range, "1,300,1")]
	public float EnemyDetectionRange { get; set; } = 140.0f;

	[Export(PropertyHint.Range, "1,100,1")]
	public float EnemyAttackRange { get; set; } = 22.0f;

	[Export(PropertyHint.Range, "0.1,2,0.1")]
	public float EnemyAttackDamage { get; set; } = 0.5f;

	[Export(PropertyHint.Range, "0.1,5,0.1")]
	public float EnemyAttackCooldownSeconds { get; set; } = 0.25f;

	private Player _player = null!;
	private AnimatedSprite2D _sprite = null!;
	private string _facing = "down";
	private bool _isFollowing;
	private float _itemFetchElapsed;
	private ItemFetchState _itemFetchState;
	private Collectible _fetchTarget = null!;
	private Vector2 _avoidanceDirection;
	private Node2D _enemyTarget = null!;
	private float _enemyAttackCooldownRemaining;
	private float _enemyAttackElapsed;
	private float _enemyAttackDuration;
	private float _enemyAttackHitTime;
	private bool _isAttackingEnemy;
	private bool _enemyAttackHitApplied;
	private readonly HashSet<ulong> _enemyCollisionExceptionIds = new();

	public override void _EnterTree()
	{
		AddToGroup("cat_followers");
	}

	public override void _Ready()
	{
		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		PlayAnimation("idle_down");

		if (AttackEnemies
			&& (!float.IsFinite(EnemyDetectionRange)
				|| EnemyDetectionRange <= 0.0f
				|| !float.IsFinite(EnemyAttackRange)
				|| EnemyAttackRange <= 0.0f
				|| !float.IsFinite(EnemyAttackDamage)
				|| EnemyAttackDamage <= 0.0f
				|| !float.IsFinite(EnemyAttackCooldownSeconds)
				|| EnemyAttackCooldownSeconds <= 0.0f))
		{
			GD.PushError("CatFollower has invalid enemy attack settings.");
			return;
		}

		if (AttackEnemies && !HasAnyAttackAnimation())
		{
			GD.PushWarning("CatFollower attack animations are missing or have no frames; attacks will use a timed fallback.");
		}

		_player = GetTree().GetFirstNodeInGroup("player") as Player;
		if (_player == null)
		{
			GD.PushError("CatFollower could not find the player.");
			return;
		}

		AddCollisionExceptionWith(_player);
		_player.AddCollisionExceptionWith(this);

		foreach (Node node in GetTree().GetNodesInGroup(ThroneCollisionGroup))
		{
			if (node is PhysicsBody2D throne)
			{
				AddCollisionExceptionWith(throne);
				throne.AddCollisionExceptionWith(this);
			}
		}

		UpdateEnemyCollisionExceptions();

		foreach (Node node in GetTree().GetNodesInGroup("cat_followers"))
		{
			if (node is CatFollower otherCat && otherCat != this)
			{
				AddCollisionExceptionWith(otherCat);
				otherCat.AddCollisionExceptionWith(this);
			}
		}

		if (!WaitForDialogueBeforeFollowing)
		{
			StartFollowing();
			return;
		}

		DialogueController dialogue =
			GetTree().GetFirstNodeInGroup("dialogue_controller") as DialogueController;
		if (dialogue == null)
		{
			StartFollowing();
			return;
		}

		dialogue.DialogueFinished += StartFollowing;
	}

	private void UpdateEnemyCollisionExceptions()
	{
		foreach (Node node in GetTree().GetNodesInGroup("enemies"))
		{
			if (node is not PhysicsBody2D enemy
				|| !_enemyCollisionExceptionIds.Add(enemy.GetInstanceId()))
			{
				continue;
			}

			AddCollisionExceptionWith(enemy);
			enemy.AddCollisionExceptionWith(this);
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		UpdateEnemyCollisionExceptions();
		if (!_isFollowing)
		{
			return;
		}

		if (AttackEnemies && UpdateEnemyCombat((float)delta))
		{
			return;
		}

		if (FetchItemsForPlayer)
		{
			UpdateItemFetch((float)delta);
		}
		else
		{
			FollowPlayer();
		}
	}

	private void StartFollowing()
	{
		if (_isFollowing)
		{
			return;
		}

		_isFollowing = true;
	}

	private void FollowPlayer()
	{
		MoveToward(_player.GlobalPosition, FollowDistance);
	}

	private bool UpdateEnemyCombat(float delta)
	{
		_enemyAttackCooldownRemaining = Mathf.Max(
			0.0f,
			_enemyAttackCooldownRemaining - delta
		);

		if (_isAttackingEnemy)
		{
			Velocity = Vector2.Zero;
			MoveAndSlide();
			_enemyAttackElapsed += delta;
			if (!_enemyAttackHitApplied && _enemyAttackElapsed >= _enemyAttackHitTime)
			{
				ApplyEnemyAttack();
			}

			if (_enemyAttackElapsed >= _enemyAttackDuration)
			{
				_isAttackingEnemy = false;
				_enemyAttackCooldownRemaining = EnemyAttackCooldownSeconds;
				PlayAnimation($"idle_{_facing}");
			}

			return true;
		}

		if (!IsLivingEnemy(_enemyTarget)
			|| GlobalPosition.DistanceSquaredTo(_enemyTarget.GlobalPosition)
				> EnemyDetectionRange * EnemyDetectionRange)
		{
			Node2D newTarget = FindNearestEnemy();
			if (_enemyTarget != newTarget)
			{
				_enemyTarget = newTarget;
				_avoidanceDirection = Vector2.Zero;
			}
		}

		if (!IsLivingEnemy(_enemyTarget))
		{
			_enemyTarget = null!;
			_avoidanceDirection = Vector2.Zero;
			return false;
		}

		Vector2 toEnemy = _enemyTarget.GlobalPosition - GlobalPosition;
		if (toEnemy.Length() <= EnemyAttackRange)
		{
			if (_enemyAttackCooldownRemaining > 0.0f)
			{
				Velocity = Vector2.Zero;
				MoveAndSlide();
				PlayAnimation($"idle_{_facing}");
				return true;
			}

			StartEnemyAttack(toEnemy);
			Velocity = Vector2.Zero;
			MoveAndSlide();
			return true;
		}

		MoveToward(_enemyTarget.GlobalPosition, EnemyAttackRange);
		return true;
	}

	private Node2D FindNearestEnemy()
	{
		Node2D closestEnemy = null!;
		float closestDistanceSquared = EnemyDetectionRange * EnemyDetectionRange;
		foreach (Node node in GetTree().GetNodesInGroup("enemies"))
		{
			if (node is not Node2D enemy || !IsLivingEnemy(enemy))
			{
				continue;
			}

			float distanceSquared = GlobalPosition.DistanceSquaredTo(enemy.GlobalPosition);
			if (distanceSquared < closestDistanceSquared)
			{
				closestEnemy = enemy;
				closestDistanceSquared = distanceSquared;
			}
		}

		return closestEnemy;
	}

	private static bool IsLivingEnemy(Node2D enemy)
	{
		return GodotObject.IsInstanceValid(enemy)
			&& !enemy.IsQueuedForDeletion()
			&& (enemy is SlimeEnemy slime && !slime.IsDefeated
				|| enemy is BatEnemy bat && !bat.IsDefeated
				|| enemy is WormEnemy worm && !worm.IsDefeated);
	}

	private void StartEnemyAttack(Vector2 direction)
	{
		UpdateFacing(direction);
		_isAttackingEnemy = true;
		_enemyAttackHitApplied = false;
		_enemyAttackElapsed = 0.0f;
		_enemyAttackDuration = GetAttackAnimationDuration($"attack_{_facing}");
		_enemyAttackHitTime = _enemyAttackDuration * 0.5f;

		string animationName = $"attack_{_facing}";
		if (_sprite.SpriteFrames.HasAnimation(animationName)
			&& _sprite.SpriteFrames.GetFrameCount(animationName) > 0)
		{
			_sprite.SpriteFrames.SetAnimationLoopMode(
				animationName,
				SpriteFrames.LoopMode.None
			);
			_sprite.Frame = 0;
			_sprite.Play(animationName);
		}
		else
		{
			PlayAnimation($"idle_{_facing}");
		}
	}

	private float GetAttackAnimationDuration(string animationName)
	{
		if (!_sprite.SpriteFrames.HasAnimation(animationName))
		{
			return FallbackAttackDurationSeconds;
		}

		int frameCount = _sprite.SpriteFrames.GetFrameCount(animationName);
		float animationSpeed = (float)_sprite.SpriteFrames.GetAnimationSpeed(animationName)
			* Mathf.Abs(_sprite.SpeedScale);
		if (frameCount <= 0 || !float.IsFinite(animationSpeed) || animationSpeed <= 0.0f)
		{
			return FallbackAttackDurationSeconds;
		}

		return frameCount / animationSpeed;
	}

	private bool HasAnyAttackAnimation()
	{
		foreach (string direction in new[] { "down", "left", "right", "up" })
		{
			string animationName = $"attack_{direction}";
			if (_sprite.SpriteFrames.HasAnimation(animationName)
				&& _sprite.SpriteFrames.GetFrameCount(animationName) > 0)
			{
				return true;
			}
		}

		return false;
	}

	private void ApplyEnemyAttack()
	{
		_enemyAttackHitApplied = true;
		if (!IsLivingEnemy(_enemyTarget))
		{
			return;
		}

		Vector2 toEnemy = _enemyTarget.GlobalPosition - GlobalPosition;
		if (toEnemy.Length() > EnemyAttackRange + 4.0f)
		{
			return;
		}

		Vector2 knockbackDirection = toEnemy.LengthSquared() > Mathf.Epsilon
			? toEnemy.Normalized()
			: Vector2.Zero;
		switch (_enemyTarget)
		{
			case SlimeEnemy slime:
				slime.TakeDamage(EnemyAttackDamage, knockbackDirection);
				break;
			case BatEnemy bat:
				bat.TakeDamage(EnemyAttackDamage, knockbackDirection);
				break;
			case WormEnemy worm:
				worm.TakeDamage(EnemyAttackDamage, knockbackDirection);
				break;
		}
	}

	private void UpdateItemFetch(float delta)
	{
		if (_itemFetchState == ItemFetchState.Following)
		{
			_itemFetchElapsed += delta;
			if (_itemFetchElapsed >= ItemFetchIntervalSeconds)
			{
				_itemFetchElapsed = 0.0f;
				if (TryStartItemFetch())
				{
					return;
				}
			}

			FollowPlayer();
			return;
		}

		if (!GodotObject.IsInstanceValid(_fetchTarget)
			|| _fetchTarget.IsQueuedForDeletion())
		{
			_itemFetchState = ItemFetchState.Following;
			_fetchTarget = null!;
			_avoidanceDirection = Vector2.Zero;
			FollowPlayer();
			return;
		}

		if (_itemFetchState == ItemFetchState.GoingToItem)
		{
			if (_fetchTarget.IsBeingCarried)
			{
				_itemFetchState = ItemFetchState.Following;
				_fetchTarget = null!;
				_avoidanceDirection = Vector2.Zero;
				FollowPlayer();
				return;
			}

			if (GlobalPosition.DistanceTo(_fetchTarget.GlobalPosition) <= ItemPickupDistance)
			{
				if (!_fetchTarget.TryPickUpByCat())
				{
					_itemFetchState = ItemFetchState.Following;
					_fetchTarget = null!;
					_avoidanceDirection = Vector2.Zero;
					FollowPlayer();
					return;
				}

				_itemFetchState = ItemFetchState.ReturningToPlayer;
				_avoidanceDirection = Vector2.Zero;
				UpdateCarriedItemPosition();
				return;
			}

			MoveToward(_fetchTarget.GlobalPosition, ItemPickupDistance);
			return;
		}

		if (GlobalPosition.DistanceTo(_player.GlobalPosition) <= ItemDeliveryDistance)
		{
			_fetchTarget.DeliverToPlayer(_player);
			_fetchTarget = null!;
			_itemFetchState = ItemFetchState.Following;
			_avoidanceDirection = Vector2.Zero;
			return;
		}

		MoveToward(_player.GlobalPosition, ItemDeliveryDistance);
		UpdateCarriedItemPosition();
	}

	private bool TryStartItemFetch()
	{
		Collectible target = null!;
		float closestDistanceSquared = float.PositiveInfinity;
		foreach (Node node in GetTree().GetNodesInGroup("collectibles"))
		{
			if (node is not Collectible collectible
				|| collectible.IsQueuedForDeletion()
				|| collectible.IsBeingCarried)
			{
				continue;
			}

			float distanceSquared = GlobalPosition.DistanceSquaredTo(collectible.GlobalPosition);
			if (distanceSquared < closestDistanceSquared)
			{
				target = collectible;
				closestDistanceSquared = distanceSquared;
			}
		}

		if (target == null)
		{
			return false;
		}

		_fetchTarget = target;
		_itemFetchState = ItemFetchState.GoingToItem;
		_avoidanceDirection = Vector2.Zero;
		AddCollisionExceptionWith(target);
		target.AddCollisionExceptionWith(this);
		return true;
	}

	private void UpdateCarriedItemPosition()
	{
		if (GodotObject.IsInstanceValid(_fetchTarget)
			&& !_fetchTarget.IsQueuedForDeletion())
		{
			_fetchTarget.GlobalPosition = GlobalPosition + CarriedItemOffset;
		}
	}

	private void MoveToward(Vector2 targetPosition, float stoppingDistance)
	{
		Vector2 toTarget = targetPosition - GlobalPosition;
		if (toTarget.Length() <= Mathf.Max(0.0f, stoppingDistance))
		{
			StopMoving();
			return;
		}

		Vector2 direction = ObstacleAvoidance.GetDirection(
			this,
			targetPosition,
			ref _avoidanceDirection,
			stoppingDistance
		);
		if (direction == Vector2.Zero)
		{
			StopMoving();
			return;
		}

		Vector2 previousPosition = GlobalPosition;
		Velocity = direction * FollowSpeed;
		MoveAndSlide();

		Vector2 movement = GlobalPosition - previousPosition;
		if (movement.LengthSquared() > 0.0001f)
		{
			UpdateAnimation(movement);
		}
		else
		{
			Velocity = Vector2.Zero;
			PlayAnimation($"idle_{_facing}");
		}
	}

	private void StopMoving()
	{
		Velocity = Vector2.Zero;
		MoveAndSlide();
		PlayAnimation($"idle_{_facing}");
	}

	private void UpdateAnimation(Vector2 direction)
	{
		UpdateFacing(direction);
		PlayAnimation($"walk_{_facing}");
	}

	private void UpdateFacing(Vector2 direction)
	{
		if (Mathf.Abs(direction.X) > Mathf.Abs(direction.Y))
		{
			_facing = direction.X > 0.0f ? "right" : "left";
		}
		else if (direction != Vector2.Zero)
		{
			_facing = direction.Y > 0.0f ? "down" : "up";
		}
	}

	private void PlayAnimation(string animationName)
	{
		if (_sprite.SpriteFrames != null
			&& _sprite.SpriteFrames.HasAnimation(animationName)
			&& _sprite.Animation != animationName)
		{
			_sprite.Play(animationName);
		}
	}
}

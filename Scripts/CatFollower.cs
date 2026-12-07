using Godot;

public partial class CatFollower : CharacterBody2D
{
	[Export]
	public bool WaitForDialogueBeforeFollowing { get; set; } = true;

	[Export]
	public float FollowSpeed { get; set; } = 130.0f;

	[Export]
	public float FollowDistance { get; set; } = 20.0f;

	private Player _player = null!;
	private AnimatedSprite2D _sprite = null!;
	private string _facing = "down";
	private bool _isFollowing;

	public override void _EnterTree()
	{
		AddToGroup("cat_followers");
	}

	public override void _Ready()
	{
		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		PlayAnimation("idle_down");

		_player = GetTree().GetFirstNodeInGroup("player") as Player;
		if (_player == null)
		{
			GD.PushError("CatFollower could not find the player.");
			return;
		}

		AddCollisionExceptionWith(_player);
		_player.AddCollisionExceptionWith(this);

		foreach (Node node in GetTree().GetNodesInGroup("enemies"))
		{
			if (node is PhysicsBody2D enemy)
			{
				AddCollisionExceptionWith(enemy);
			}
		}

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

	public override void _PhysicsProcess(double delta)
	{
		if (!_isFollowing)
		{
			return;
		}

		FollowPlayer();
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
		Vector2 toPlayer = _player.GlobalPosition - GlobalPosition;
		if (toPlayer.Length() <= Mathf.Max(0.0f, FollowDistance))
		{
			StopMoving();
			return;
		}

		Vector2 direction = ObstacleAvoidance.GetDirection(
			this,
			_player.GlobalPosition,
			FollowDistance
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
		if (Mathf.Abs(direction.X) > Mathf.Abs(direction.Y))
		{
			_facing = direction.X > 0.0f ? "right" : "left";
		}
		else if (direction != Vector2.Zero)
		{
			_facing = direction.Y > 0.0f ? "down" : "up";
		}

		PlayAnimation($"walk_{_facing}");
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

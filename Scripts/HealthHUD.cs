using Godot;

public partial class HealthHUD : CanvasLayer
{
	private const float FullStaminaThreshold = 0.75f;
	private const float EmptyStaminaThreshold = 0.25f;

	private AnimatedSprite2D _animatedHealth = null!;
	private AnimatedSprite2D _lifeStage = null!;
	private Sprite2D _staminaSprite = null!;
	private Sprite2D _staminaNoColorSprite = null!;
	private ColorRect _ultimateGlow = null!;

	public override void _Ready()
	{
		_animatedHealth = GetNode<AnimatedSprite2D>("AnimatedHealth");
		_lifeStage = GetNode<AnimatedSprite2D>("LifeStage");
		_staminaSprite = GetNode<Sprite2D>("Sprite2D");
		_staminaNoColorSprite = GetNode<Sprite2D>("Sprite2D2 no color");

		_animatedHealth.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
		_lifeStage.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
		_staminaSprite.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
		_staminaNoColorSprite.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
		_lifeStage.Play("full");

		if (_animatedHealth.SpriteFrames == null
			|| !_animatedHealth.SpriteFrames.HasAnimation("muito")
			|| !_animatedHealth.SpriteFrames.HasAnimation("medio")
			|| !_animatedHealth.SpriteFrames.HasAnimation("zero"))
		{
			GD.PushError("AnimatedHealth must define the 'muito', 'medio' and 'zero' stamina animations.");
			return;
		}

		_animatedHealth.Play("muito");

		PlayerHealth health = GetTree().GetFirstNodeInGroup("player_health") as PlayerHealth;
		if (health == null)
		{
			GD.PushError("HealthHUD could not find the player's health component.");
			return;
		}

		health.HealthChanged += UpdateHealthStage;
		UpdateHealthStage(health.CurrentHealth, health.MaxHealth);

		Player player = GetTree().GetFirstNodeInGroup("player") as Player;
		if (player == null)
		{
			GD.PushError("HealthHUD could not find the player stamina source.");
			return;
		}

		player.StaminaChanged += UpdateStamina;
		UpdateStamina(player.Stamina);

		_ultimateGlow = GetNode<ColorRect>("UltimateGlow");
		_ultimateGlow.Modulate = new Color(1.0f, 1.0f, 1.0f, 0.8f);
		_ultimateGlow.Visible = false;
	}

	private void UpdateStamina(float currentStamina)
	{
		string animation = currentStamina >= FullStaminaThreshold
			? "muito"
			: currentStamina > EmptyStaminaThreshold
				? "medio"
				: "zero";
		if (_animatedHealth.Animation != animation)
		{
			_animatedHealth.Play(animation);
		}

		bool isZero = animation == "zero";
		_staminaSprite.Visible = !isZero;
		_staminaNoColorSprite.Visible = isZero;
	}

	private void UpdateHealthStage(int currentHealth, int maxHealth)
	{
		int mediumThreshold = (maxHealth + 1) / 2;
		string animation = currentHealth >= maxHealth
			? "full"
			: currentHealth >= mediumThreshold
				? "medium"
				: "low";

		if (_lifeStage.Animation != animation)
		{
			_lifeStage.Play(animation);
		}
	}

	public void SetUltimateGlowVisible(bool show)
	{
		if (_ultimateGlow != null)
		{
			_ultimateGlow.Visible = show;
		}
	}
}

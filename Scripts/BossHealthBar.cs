using Godot;

public partial class BossHealthBar : CanvasLayer
{
	private const string FrameTexturePath = "res://Sprites/Boss/vida boss.png";
	private const string FillTexturePath = "res://Sprites/Boss/vida boss_preencher.png";
	private static readonly Vector2 BarPosition = new(160.0f, 162.0f);

	private KenopsiaBoss _boss = null!;
	private Sprite2D _frameSprite = null!;
	private Sprite2D _fillSprite = null!;
	private Image _sourceFillImage = null!;
	private ImageTexture _fillTexture = null!;
	private int _fillLeft;
	private int _fillRight;

	public override void _Ready()
	{
		_boss = GetParent() as KenopsiaBoss;
		if (_boss == null)
		{
			GD.PushError("BossHealthBar must be a child of KenopsiaBoss.");
			return;
		}

		Texture2D frameTexture = GD.Load<Texture2D>(FrameTexturePath);
		Texture2D fillTexture = GD.Load<Texture2D>(FillTexturePath);
		if (frameTexture == null || fillTexture == null)
		{
			GD.PushError("BossHealthBar could not load its frame or fill texture.");
			return;
		}

		_sourceFillImage = fillTexture.GetImage();
		if (_sourceFillImage == null
			|| _sourceFillImage.IsEmpty()
			|| frameTexture.GetSize() != _sourceFillImage.GetSize())
		{
			GD.PushError("BossHealthBar textures must have matching, readable dimensions.");
			return;
		}

		FindFillBounds();
		if (_fillRight <= _fillLeft)
		{
			GD.PushError("BossHealthBar fill texture contains no visible pixels.");
			return;
		}

		Layer = 4;
		_fillTexture = ImageTexture.CreateFromImage(CreateFillImage(0));
		_fillSprite = new Sprite2D
		{
			Texture = _fillTexture,
			TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
			Position = BarPosition,
			ZIndex = 1,
			Visible = false,
		};
		_frameSprite = new Sprite2D
		{
			Texture = frameTexture,
			TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
			Position = BarPosition,
			ZIndex = 0,
			Visible = false,
		};
		AddChild(_fillSprite);
		AddChild(_frameSprite);

		_boss.HealthChanged += UpdateHealth;
		if (_boss.MaxHealth > 0.0f)
		{
			UpdateHealth(_boss.CurrentHealth, _boss.MaxHealth);
		}
	}

	public override void _ExitTree()
	{
		if (_boss != null)
		{
			_boss.HealthChanged -= UpdateHealth;
		}
	}

	private void UpdateHealth(float currentHealth, float maxHealth)
	{
		if (!float.IsFinite(currentHealth)
			|| !float.IsFinite(maxHealth)
			|| maxHealth <= 0.0f)
		{
			GD.PushError("BossHealthBar received invalid health values.");
			return;
		}

		float healthRatio = Mathf.Clamp(currentHealth / maxHealth, 0.0f, 1.0f);
		int filledWidth = Mathf.RoundToInt((_fillRight - _fillLeft) * healthRatio);
		_fillTexture.Update(CreateFillImage(filledWidth));
		bool isVisible = currentHealth > 0.0f;
		_fillSprite.Visible = isVisible;
		_frameSprite.Visible = isVisible;
	}

	private void FindFillBounds()
	{
		_fillLeft = _sourceFillImage.GetWidth();
		_fillRight = 0;
		for (int y = 0; y < _sourceFillImage.GetHeight(); y++)
		{
			for (int x = 0; x < _sourceFillImage.GetWidth(); x++)
			{
				if (_sourceFillImage.GetPixel(x, y).A <= 0.0f)
				{
					continue;
				}

				_fillLeft = Mathf.Min(_fillLeft, x);
				_fillRight = Mathf.Max(_fillRight, x + 1);
			}
		}
	}

	private Image CreateFillImage(int filledWidth)
	{
		var image = Image.CreateEmpty(
			_sourceFillImage.GetWidth(),
			_sourceFillImage.GetHeight(),
			false,
			Image.Format.Rgba8
		);
		image.Fill(Colors.Transparent);

		int visibleRight = _fillLeft + filledWidth;
		for (int y = 0; y < _sourceFillImage.GetHeight(); y++)
		{
			for (int x = _fillLeft; x < visibleRight; x++)
			{
				Color pixel = _sourceFillImage.GetPixel(x, y);
				if (pixel.A > 0.0f)
				{
					image.SetPixel(x, y, pixel);
				}
			}
		}

		return image;
	}
}

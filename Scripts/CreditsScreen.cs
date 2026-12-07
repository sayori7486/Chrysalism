using Godot;

public partial class CreditsScreen : Control
{
	private const string MainMenuScenePath = "res://Scenes/menu.tscn";
	private ColorRect _transitionFade = null!;
	private Button _mobileReturnButton = null!;
	private bool _returningToMenu;

	public override void _Ready()
	{
		_transitionFade = GetNode<ColorRect>("TransitionFade");
		_mobileReturnButton = GetNode<Button>("MobileReturnButton");
		ApplyCreditsScrollbarColor();

		bool isAndroid = OS.GetName() == "Android";
		_mobileReturnButton.Visible = isAndroid;
		_mobileReturnButton.Pressed += ReturnToMainMenu;
		if (isAndroid)
		{
			GetNode<Label>("CreditsPanel/Contents/ReturnPrompt").Text =
				"TOQUE NO BOTÃO PARA VOLTAR";
		}

		Tween fadeIn = CreateTween();
		fadeIn.TweenProperty(_transitionFade, "color:a", 0.0f, 0.8f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
	}

	private void ApplyCreditsScrollbarColor()
	{
		ScrollContainer creditsScroll =
			GetNode<ScrollContainer>("CreditsPanel/Contents/CreditsScroll");
		VScrollBar scrollbar = creditsScroll.GetVScrollBar();
		scrollbar.CustomMinimumSize = new Vector2(6.0f, 0.0f);
		var grabber = new StyleBoxFlat
		{
			BgColor = new Color(0.7647059f, 0.59607846f, 0.99607843f, 1.0f),
			CornerRadiusTopLeft = 3,
			CornerRadiusTopRight = 3,
			CornerRadiusBottomLeft = 3,
			CornerRadiusBottomRight = 3,
		};
		var track = new StyleBoxFlat
		{
			BgColor = new Color(0.7647059f, 0.59607846f, 0.99607843f, 0.25f),
			CornerRadiusTopLeft = 3,
			CornerRadiusTopRight = 3,
			CornerRadiusBottomLeft = 3,
			CornerRadiusBottomRight = 3,
		};

		scrollbar.AddThemeStyleboxOverride("scroll", track);
		scrollbar.AddThemeStyleboxOverride("grabber", grabber);
		scrollbar.AddThemeStyleboxOverride("grabber_highlight", grabber);
		scrollbar.AddThemeStyleboxOverride("grabber_pressed", grabber);
	}

	public override void _UnhandledKeyInput(InputEvent @event)
	{
		if (@event is not InputEventKey key
			|| !key.Pressed
			|| key.Echo
			|| key.Keycode is not (Key.Space or Key.Enter or Key.Escape)
			|| _returningToMenu)
		{
			return;
		}

		GetViewport().SetInputAsHandled();
		ReturnToMainMenu();
	}

	private async void ReturnToMainMenu()
	{
		if (_returningToMenu)
		{
			return;
		}

		_returningToMenu = true;
		Tween fadeOut = CreateTween();
		fadeOut.TweenProperty(_transitionFade, "color:a", 1.0f, 0.6f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
		await ToSignal(fadeOut, Tween.SignalName.Finished);

		Error error = GetTree().ChangeSceneToFile(MainMenuScenePath);
		if (error == Error.Ok)
		{
			return;
		}

		GD.PushError($"CreditsScreen could not open the main menu: {error}");
		_returningToMenu = false;
		Tween fadeIn = CreateTween();
		fadeIn.TweenProperty(_transitionFade, "color:a", 0.0f, 0.3f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
	}
}

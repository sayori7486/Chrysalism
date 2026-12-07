using Godot;

public partial class Cutscene1 : Control
{
	private VideoStreamPlayer _video = null!;
	private ColorRect _fade = null!;
	private Button _skipButton = null!;
	private Tween _fadeTween = null!;
	private bool _transitioning;

	public override void _Ready()
	{
		GetNode<MusicManager>("/root/MusicManager").StopMusic();

		_video = GetNode<VideoStreamPlayer>("AspectRatioContainer/Video");
		_fade = GetNode<ColorRect>("FadeOverlay");
		_skipButton = GetNode<Button>("SkipButton");
		_video.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
		_skipButton.Visible = OS.GetName() == "Android";
		_skipButton.Pressed += SkipCutscene;

		if (_video.Stream == null)
		{
			GD.PushError("Cutscene1 has no video stream assigned.");
			return;
		}

		_video.Finished += OnVideoFinished;
		_video.Play();

		_fadeTween = CreateTween();
		_fadeTween.TweenProperty(_fade, "color:a", 0.0f, 1.2f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
	}

	public override void _UnhandledKeyInput(InputEvent @event)
	{
		if (@event is not InputEventKey key
			|| !key.Pressed
			|| key.Echo
			|| key.Keycode is not (Key.Space or Key.Escape))
		{
			return;
		}

		GetViewport().SetInputAsHandled();
		SkipCutscene();
	}

	private void OnVideoFinished()
	{
		TransitionToOutside();
	}

	private void SkipCutscene()
	{
		if (_transitioning)
		{
			return;
		}

		_video.Stop();
		TransitionToOutside();
	}

	private async void TransitionToOutside()
	{
		if (_transitioning)
		{
			return;
		}

		_transitioning = true;
		if (_fadeTween != null && _fadeTween.IsRunning())
		{
			_fadeTween.Kill();
		}

		_fadeTween = CreateTween();
		_fadeTween.TweenProperty(_fade, "color:a", 1.0f, 1.0f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
		await ToSignal(_fadeTween, Tween.SignalName.Finished);

		const string outsidePath = "res://Scenes/outside.tscn";
		Error error = GetTree().ChangeSceneToFile(outsidePath);
		if (error != Error.Ok)
		{
			GD.PushError($"Could not open outside scene '{outsidePath}': {error}");
		}
	}

	public bool DebugSkipToOutside()
	{
		if (!OS.IsDebugBuild() || _transitioning)
		{
			return false;
		}

		_transitioning = true;
		_video.Stop();
		bool success = GetNode<SaveManager>("/root/SaveManager")
			.DebugChangeScene("res://Scenes/outside.tscn");
		if (!success)
		{
			_transitioning = false;
			_video.Play();
		}

		return success;
	}
}

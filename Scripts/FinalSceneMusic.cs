using Godot;

public partial class FinalSceneMusic : Node
{
	private const string MusicPath = "res://Music/I'll be Here (Full).wav";
	private const string CreditsScenePath = "res://Scenes/creditos.tscn";
	private const float MusicFadeDuration = 1.0f;
	private MusicManager _musicManager = null!;
	private bool _transitioningToCredits;

	public override void _Ready()
	{
		_musicManager = GetNode<MusicManager>("/root/MusicManager");
		_ = _musicManager.TransitionToTrack(MusicPath, MusicFadeDuration);
		VideoStreamPlayer video = GetNode<VideoStreamPlayer>("../AspectRatioContainer/Video");
		video.Finished += OnVideoFinished;
	}

	private void OnVideoFinished()
	{
		if (_transitioningToCredits)
		{
			return;
		}

		_transitioningToCredits = true;
		CallDeferred(nameof(OpenCredits));
	}

	private void OpenCredits()
	{
		Error error = GetTree().ChangeSceneToFile(CreditsScenePath);
		if (error != Error.Ok)
		{
			_transitioningToCredits = false;
			GD.PushError($"FinalSceneMusic could not open credits scene '{CreditsScenePath}': {error}");
		}
	}
}

using Godot;

public partial class VirtualJoystick : Control
{
	[Export(PropertyHint.Range, "40,160,1")]
	public float JoystickSize { get; set; } = 80.0f;

	[Export(PropertyHint.Range, "16,60,1")]
	public float TipSize { get; set; } = 30.0f;

	[Export(PropertyHint.Range, "0,0.5,0.01")]
	public float Deadzone { get; set; } = 0.15f;

	private int _touchIndex = -1;
	private bool _mousePressed;
	private Vector2 _stickOffset;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		Size = Vector2.One * JoystickSize;
		QueueRedraw();
	}

	public override void _Input(InputEvent @event)
	{
		if (!IsVisibleInTree())
		{
			return;
		}

		InputEvent localEvent = MakeInputLocal(@event);
		switch (localEvent)
		{
			case InputEventScreenTouch touch when touch.Pressed && _touchIndex == -1:
				if (new Rect2(Vector2.Zero, Size).HasPoint(touch.Position))
				{
					_touchIndex = touch.Index;
					UpdateJoystick(touch.Position);
				}

				break;
			case InputEventScreenTouch touch when touch.Index == _touchIndex:
				_touchIndex = -1;
				ResetJoystick();
				break;
			case InputEventScreenDrag drag when drag.Index == _touchIndex:
				UpdateJoystick(drag.Position);
				break;
			case InputEventMouseButton button when button.ButtonIndex == MouseButton.Left:
				if (button.Pressed && _touchIndex == -1
					&& new Rect2(Vector2.Zero, Size).HasPoint(button.Position))
				{
					_mousePressed = true;
					UpdateJoystick(button.Position);
				}
				else if (!button.Pressed && _mousePressed)
				{
					_mousePressed = false;
					ResetJoystick();
				}

				break;
			case InputEventMouseMotion motion when _mousePressed:
				UpdateJoystick(motion.Position);
				break;
		}
	}

	public override void _ExitTree()
	{
		CancelInput();
	}

	public void CancelInput()
	{
		_touchIndex = -1;
		_mousePressed = false;
		ResetJoystick();
	}

	public override void _Draw()
	{
		Vector2 center = Size * 0.5f;
		DrawCircle(center, JoystickSize * 0.5f, new Color(0.765f, 0.596f, 0.996f, 0.3f));
		DrawCircle(
			center + _stickOffset,
			TipSize * 0.5f,
			new Color(0.765f, 0.596f, 0.996f, 0.9f)
		);
	}

	private void UpdateJoystick(Vector2 pointerPosition)
	{
		float radius = JoystickSize * 0.5f;
		Vector2 offset = pointerPosition - Size * 0.5f;
		float distance = Mathf.Min(offset.Length(), radius);
		Vector2 direction = distance > 0.0f ? offset / offset.Length() : Vector2.Zero;
		float strength = distance / radius;

		float visualRadius = Mathf.Max(0.0f, radius - TipSize * 0.5f);
		_stickOffset = direction * Mathf.Min(distance, visualRadius);
		if (strength < Deadzone)
		{
			direction = Vector2.Zero;
		}
		else
		{
			direction *= strength;
		}

		SetMovementAction("move_left", Mathf.Max(0.0f, -direction.X));
		SetMovementAction("move_right", Mathf.Max(0.0f, direction.X));
		SetMovementAction("move_up", Mathf.Max(0.0f, -direction.Y));
		SetMovementAction("move_down", Mathf.Max(0.0f, direction.Y));
		QueueRedraw();
	}

	private void ResetJoystick()
	{
		_stickOffset = Vector2.Zero;
		ReleaseMovementActions();
		QueueRedraw();
	}

	private static void ReleaseMovementActions()
	{
		Input.ActionRelease("move_left");
		Input.ActionRelease("move_right");
		Input.ActionRelease("move_up");
		Input.ActionRelease("move_down");
	}

	private static void SetMovementAction(StringName action, float strength)
	{
		if (strength <= 0.0f)
		{
			Input.ActionRelease(action);
			return;
		}

		Input.ActionPress(action, strength);
	}
}

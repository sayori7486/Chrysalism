using Godot;

public static class ObstacleAvoidance
{
	private static readonly float[] ProbeDistances = [16.0f, 8.0f, 3.0f];
	private static readonly float[] AvoidanceAngles =
	[
		22.5f, -22.5f,
		45.0f, -45.0f,
		90.0f, -90.0f,
		135.0f, -135.0f,
		180.0f
	];

	public static Vector2 GetDirection(
		CharacterBody2D body,
		Vector2 targetPosition,
		float stoppingDistance = 0.0f
	)
	{
		Vector2 targetOffset = targetPosition - body.GlobalPosition;
		float approachDistance = targetOffset.Length() - stoppingDistance;
		if (approachDistance <= Mathf.Epsilon)
		{
			return Vector2.Zero;
		}

		Vector2 directDirection = targetOffset.Normalized();
		foreach (float probeDistanceLimit in ProbeDistances)
		{
			float probeDistance = Mathf.Min(probeDistanceLimit, approachDistance);
			if (!body.TestMove(
				body.GlobalTransform,
				directDirection * probeDistance,
				null,
				body.SafeMargin,
				false
			))
			{
				return directDirection;
			}

			Vector2 bestDirection = Vector2.Zero;
			float bestAlignment = float.NegativeInfinity;
			foreach (float angle in AvoidanceAngles)
			{
				Vector2 candidateDirection = directDirection.Rotated(
					Mathf.DegToRad(angle)
				);
				if (body.TestMove(
					body.GlobalTransform,
					candidateDirection * probeDistance,
					null,
					body.SafeMargin,
					false
				))
				{
					continue;
				}

				float alignment = candidateDirection.Dot(directDirection);
				if (alignment > bestAlignment)
				{
					bestAlignment = alignment;
					bestDirection = candidateDirection;
				}
			}

			if (bestDirection != Vector2.Zero)
			{
				return bestDirection;
			}
		}

		return directDirection;
	}
}

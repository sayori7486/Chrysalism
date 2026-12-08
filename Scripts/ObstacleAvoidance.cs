using Godot;

public static class ObstacleAvoidance
{
	private const float ProbeDistance = 16.0f;
	private static readonly float[] AvoidanceAngles =
	[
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
		Vector2 avoidanceDirection = Vector2.Zero;
		return GetDirection(body, targetPosition, ref avoidanceDirection, stoppingDistance);
	}

	public static Vector2 GetDirection(
		CharacterBody2D body,
		Vector2 targetPosition,
		ref Vector2 avoidanceDirection,
		float stoppingDistance = 0.0f
	)
	{
		Vector2 targetOffset = targetPosition - body.GlobalPosition;
		float approachDistance = targetOffset.Length() - stoppingDistance;
		if (approachDistance <= Mathf.Epsilon)
		{
			avoidanceDirection = Vector2.Zero;
			return Vector2.Zero;
		}

		Vector2 directDirection = targetOffset.Normalized();
		if (!body.TestMove(
			body.GlobalTransform,
			directDirection * approachDistance,
			null,
			body.SafeMargin,
			false
		))
		{
			avoidanceDirection = Vector2.Zero;
			return directDirection;
		}

		if (avoidanceDirection != Vector2.Zero
			&& avoidanceDirection.Dot(directDirection) > -0.5f
			&& !body.TestMove(
				body.GlobalTransform,
				avoidanceDirection * Mathf.Min(ProbeDistance, approachDistance),
				null,
				body.SafeMargin,
				false
			))
		{
			return avoidanceDirection;
		}

		float probeDistance = Mathf.Min(ProbeDistance, approachDistance);
		Vector2 bestDirection = Vector2.Zero;
		float bestScore = float.NegativeInfinity;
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

			Vector2 nextPosition = body.GlobalPosition + candidateDirection * probeDistance;
			Vector2 remainingOffset = targetPosition - nextPosition;
			float remainingDistance = remainingOffset.Length() - stoppingDistance;
			bool nextPathClear = remainingDistance <= Mathf.Epsilon;
			if (!nextPathClear)
			{
				Transform2D nextTransform = body.GlobalTransform;
				nextTransform.Origin = nextPosition;
				Vector2 nextDirection = remainingOffset.Normalized();
				nextPathClear = !body.TestMove(
					nextTransform,
					nextDirection * remainingDistance,
					null,
					body.SafeMargin,
					false
				);
			}

			float score = candidateDirection.Dot(directDirection);
			if (nextPathClear)
			{
				score += 2.0f;
			}
			if (avoidanceDirection != Vector2.Zero)
			{
				score += candidateDirection.Dot(avoidanceDirection) * 0.25f;
			}

			if (score > bestScore)
			{
				bestScore = score;
				bestDirection = candidateDirection;
			}
		}

		avoidanceDirection = bestDirection;
		return bestDirection;
	}
}

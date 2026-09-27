using Godot;
using Players;
using System;

public partial class GoalManager : Node2D
{
    public AnimatedSprite2D GoalNetSprite;
    public CollisionShape2D GoalNetCollider;

    private SpikeballManager manager;
    private PlayerController trackedBall;
    private float lastBallY;

    public override void _Ready()
    {
        manager = GetParent<SpikeballManager>();
        GoalNetSprite = GetNode<AnimatedSprite2D>("GoalNetSprite");
        GoalNetCollider = GetNode<CollisionShape2D>("GoalNetSprite/GoalNet/GoalNetCollider");
        manager.BallPlayerChanged += OnBallPlayerChanged;
    }

    private void OnBallPlayerChanged()
    {
        Player player = manager.GetBallPlayer();
        GoalNetSprite.Modulate = player.Color;
    }

    // A goal is the ball's center crossing the net line moving DOWN while inside the rim.
    // Checked every physics frame rather than on Area2D.BodyEntered, which fires a frame late:
    // by then a fast (or boosting) ball was already too low to pass an "entered from above" check.
    public override void _PhysicsProcess(double delta)
    {
        PlayerController ball = manager.GetBallController();
        if (ball == null)
        {
            trackedBall = null;
            return;
        }

        float ballY = ball.GlobalPosition.Y;
        if (ball == trackedBall)
        {
            Rect2 net = NetRect();
            float netLineY = net.GetCenter().Y;
            bool insideRim = ball.GlobalPosition.X >= net.Position.X && ball.GlobalPosition.X <= net.End.X;
            // RoundInPlay: after a goal the ball keeps moving during post-round; re-crossing mustn't re-score
            if (manager.RoundInPlay && insideRim && lastBallY < netLineY && ballY >= netLineY)
            {
                GoalNetSprite.Play("goal");
                Audio.Instance.PlaySfx(Audio.Goal);
                manager.EmitSignal(SpikeballManager.SignalName.GoalScored);
            }
        }

        trackedBall = ball;
        lastBallY = ballY;
    }

    public Rect2 NetRect()
    {
        Vector2 size = ((RectangleShape2D)GoalNetCollider.Shape).Size;
        return new Rect2(GoalNetCollider.GlobalPosition - size / 2, size);
    }
}

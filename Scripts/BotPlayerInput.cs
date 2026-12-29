using Godot;
using System.Linq;

namespace Players
{
    // A CPU player. Same interface as a controller: each physics frame the PlayerController asks
    // which way to move and whether to boost, and the bot answers from the game state.
    public class BotPlayerInput : IPlayerInput
    {
        // --- Tuning knobs: make bots easier/harder here ---
        // CPU move speed relative to a human in the same role. 1.0 = same speed.
        public const float SPEED_SCALE = 0.85f;
        // How far off the ball a chasing spikeball aims (px). Bigger = sloppier chasers.
        private const float CHASE_WOBBLE = 22f;
        // Chasers re-aim at where the ball WAS this often (seconds). Bigger = easier to juke.
        private const float REACTION_TIME = 0.5f;
        // Spikeballs closer than this push the ball bot away (px).
        private const float DANGER_RADIUS = 50f;
        // How strongly the ball bot prioritizes dodging over heading for the hoop.
        private const float AVOID_WEIGHT = 3f;
        // The ball bot boosts away when a spikeball gets this close (px).
        private const float BOOST_PANIC_RADIUS = 28f;
        // How high above the net the ball bot lines up before dropping in (px).
        private const float APPROACH_HEIGHT = 14f;
        // Walls closer than this push the ball bot back toward open space (px).
        private const float WALL_MARGIN = 18f;
        private const float BALL_RADIUS = 5f;

        private readonly PlayerController self;
        private Vector2 chaseTarget;
        private float reactionTimer;
        private bool wantsBoost;
        // Stuck detection: if the ball bot barely moves for a moment (wedged on a rim post or wall), wiggle free
        private Vector2 lastCheckedPos;
        private float stuckCheckTimer;
        private Vector2 escapeDirection;
        private float escapeTimer;

        public BotPlayerInput(PlayerController self)
        {
            this.self = self;
        }

        private SpikeballManager Manager => self.GetParent<SpikeballManager>();

        public Vector2 GetMoveDirection()
        {
            return self.PlayerMode == PlayerMode.Ball ? PlayBall() : ChaseBall();
        }

        public bool IsBoostJustPressed()
        {
            bool boost = wantsBoost;
            wantsBoost = false;
            return boost;
        }

        private Vector2 PlayBall()
        {
            Rect2 net = Manager.GetNode<GoalManager>("GoalManager").NetRect();
            Vector2 pos = self.GlobalPosition;
            Vector2 aboveNet = new Vector2(net.GetCenter().X, net.Position.Y - APPROACH_HEIGHT);

            // Lined up over the hoop? Drop straight down through it. Otherwise head for the spot above it.
            // Keep dropping until the goal line (the net's center, where GoalManager counts a goal), not
            // just the net's top edge: stopping at the top edge sent the ball back up a pixel short of
            // scoring, and it bobbed there until the round timed out.
            float goalLineY = net.GetCenter().Y;
            bool linedUp = Mathf.Abs(pos.X - aboveNet.X) < 3f && pos.Y < goalLineY;
            Vector2 goal = linedUp ? Vector2.Down : (aboveNet - pos).Normalized();

            float delta = (float)self.GetPhysicsProcessDeltaTime();
            if (escapeTimer > 0f)
            {
                escapeTimer -= delta;
                return escapeDirection;
            }
            stuckCheckTimer -= delta;
            if (stuckCheckTimer <= 0f)
            {
                stuckCheckTimer = 0.25f;
                if (!linedUp && pos.DistanceTo(lastCheckedPos) < 4f)
                {
                    // Back off up-and-left (away from the rim posts and backboard), with some randomness
                    escapeDirection = new Vector2(-1f, -0.5f).Rotated((GD.Randf() - 0.5f) * 2f);
                    escapeTimer = 0.3f;
                }
                lastCheckedPos = pos;
            }

            Vector2 avoid = WallPush(pos);

            // Past the SpikeBallBlocker's edge the spikeballs physically can't reach us: stop dodging
            // them, or their push balances the pull toward the hoop and the ball just hovers there.
            if (pos.X - BALL_RADIUS > SpikeReachX()) return goal + avoid;

            // Steer away from nearby spikeballs, harder the closer they are
            foreach (var spike in Spikeballs())
            {
                Vector2 away = pos - spike.GlobalPosition;
                float distance = away.Length();
                if (distance < DANGER_RADIUS && distance > 0.01f)
                    avoid += away.Normalized() * (DANGER_RADIUS - distance) / DANGER_RADIUS * AVOID_WEIGHT;
                if (distance < BOOST_PANIC_RADIUS)
                    wantsBoost = true;
            }

            return goal + avoid;
        }

        // Pushes away from the arena walls. The controller stops dead on walls instead of sliding,
        // so a ball that dodges into a wall gets pinned there.
        private Vector2 WallPush(Vector2 pos)
        {
            Rect2 arena = Arena();
            Vector2 push = Vector2.Zero;
            if (pos.X - arena.Position.X < WALL_MARGIN) push.X += 1f;
            if (arena.End.X - pos.X < WALL_MARGIN) push.X -= 1f;
            if (pos.Y - arena.Position.Y < WALL_MARGIN) push.Y += 1f;
            if (arena.End.Y - pos.Y < WALL_MARGIN) push.Y -= 1f;
            return push * 1.5f;
        }

        private Rect2 Arena()
        {
            var wall = Manager.GetNode<CollisionPolygon2D>("Background/WorldBarrier/WorldBarrierCollider");
            Rect2 bounds = new Rect2(wall.Polygon[0], Vector2.Zero);
            foreach (Vector2 point in wall.Polygon) bounds = bounds.Expand(point);
            return new Rect2(wall.GlobalPosition + bounds.Position, bounds.Size);
        }

        // Left edge of the wall that keeps spikeballs away from the hoop
        private float SpikeReachX()
        {
            var blocker = Manager.GetNode<CollisionShape2D>("GoalManager/SpikeBallBlocker/SpikeBallBlocker");
            return blocker.GlobalPosition.X - ((RectangleShape2D)blocker.Shape).Size.X / 2;
        }

        private Vector2 ChaseBall()
        {
            PlayerController ball = Manager.GetBallController();
            if (ball == null) return Vector2.Zero;

            // Like a person: glance at the ball, commit to a spot near it, glance again a moment later.
            // Chasing the ball's exact live position every frame made them impossible to dodge.
            reactionTimer -= (float)self.GetPhysicsProcessDeltaTime();
            if (reactionTimer <= 0f)
            {
                reactionTimer = REACTION_TIME;
                Vector2 wobble = Vector2.FromAngle(GD.Randf() * Mathf.Tau) * GD.Randf() * CHASE_WOBBLE;
                chaseTarget = ball.GlobalPosition + wobble;
            }

            return chaseTarget - self.GlobalPosition;
        }

        private System.Collections.Generic.IEnumerable<PlayerController> Spikeballs()
        {
            return Manager.PlayerControllers.Values
                .Where(pc => GodotObject.IsInstanceValid(pc) && pc.PlayerMode == PlayerMode.SpikeBall);
        }
    }
}

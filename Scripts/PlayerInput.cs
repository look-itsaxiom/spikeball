using Godot;

namespace Players
{
    // Where a PlayerController gets its intent from each physics frame.
    // Humans read the InputMap, bots will compute it from the game state.
    public interface IPlayerInput
    {
        Vector2 GetMoveDirection();
        bool IsBoostJustPressed();
    }

    // Reads the per-player actions that PlayerRegistrar creates (controller or keyboard).
    public class ActionPlayerInput : IPlayerInput
    {
        private readonly int playerId;

        public ActionPlayerInput(int playerId)
        {
            this.playerId = playerId;
        }

        public Vector2 GetMoveDirection()
        {
            return new Vector2(
                Input.GetActionStrength($"Move_Player{playerId}_Right") - Input.GetActionStrength($"Move_Player{playerId}_Left"),
                Input.GetActionStrength($"Move_Player{playerId}_Down") - Input.GetActionStrength($"Move_Player{playerId}_Up"));
        }

        public bool IsBoostJustPressed()
        {
            return Input.IsActionJustPressed($"Boost_Player{playerId}");
        }
    }
}

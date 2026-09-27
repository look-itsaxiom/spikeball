using Godot;
using Godot.Collections;
using System;
using System.Linq;

public partial class PlayerSelect : Control
{
    public Array<Color> ColorOptions = new Array<Color>
    {
        //Colors.DarkRed,
        Colors.Red,
        //Colors.OrangeRed,
        Colors.Orange,
        Colors.Gold,
        //Colors.Yellow,
        //Colors.Chartreuse,
        //Colors.LimeGreen,
        Colors.Green,
        //Colors.Teal,
        Colors.Blue,
        Colors.Purple,
        Colors.HotPink
    };

    public HBoxContainer ColorOptionsContainer;
    public Control ColorOptionTemplate;
    public VBoxContainer PlayerLanesContainer;
    public Label JoinBanner;
    public Dictionary<int, Color> colorXPositionMap = new Dictionary<int, Color>();
    public Dictionary<int, Control> playerIdToLaneMap = new Dictionary<int, Control>();
    public Dictionary<int, Array<Vector2I>> playerLaneAnchorPoints = new Dictionary<int, Array<Vector2I>>();
    public Dictionary<int, Label> playerNumberLabels = new Dictionary<int, Label>();
    public Dictionary<int, Label> playerReadyLabels = new Dictionary<int, Label>();
    public Dictionary<int, bool> playerReadyStates = new Dictionary<int, bool>();
    public const int MIN_PLAYERS = 2;
    public PackedScene PlayerColorSelectorScene = ResourceLoader.Load<PackedScene>("res://Scenes/PlayerColorSelector.tscn");

    public override void _Ready()
    {
        ColorOptionsContainer = GetNode<HBoxContainer>("PlayerColorSelect/ColorOptions");
        ColorOptionTemplate = GetNode<Control>("PlayerColorSelect/ColorOptions/ColorOption");
        JoinBanner = GetNode<Label>("JoinBanner");
        PlayerLanesContainer = GetNode<VBoxContainer>("PlayerColorSelect/PlayerLanes");

        InitializeColorOptions();
        Audio.Instance.PlayMusic(Audio.MenuTrack);

        JoinBanner.Visible = true;
        Timer joinBannerTimer = new Timer();
        joinBannerTimer.WaitTime = 0.75f;
        joinBannerTimer.OneShot = false;
        joinBannerTimer.Autostart = true;
        joinBannerTimer.Timeout += () =>
        {
            JoinBanner.Visible = !JoinBanner.Visible;
        };
        AddChild(joinBannerTimer);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventJoypadButton joypadButton && joypadButton.IsPressed() && joypadButton.ButtonIndex == JoyButton.Start)
        {
            GD.Print("Start button pressed, Device: " + joypadButton.Device);
            if (!PlayerRegistrar.Instance.IsDeviceRegistered(joypadButton.Device))
            {
                AddPlayer(joypadButton.Device);
            }
        }
        else if (@event is InputEventKey key && key.Pressed && !key.Echo && key.PhysicalKeycode == Key.Enter)
        {
            GD.Print("Enter pressed, joining with keyboard");
            AddPlayer(PlayerRegistrar.KEYBOARD_DEVICE);
        }
        base._Input(@event);
    }

    public void AddPlayer(int deviceId)
    {
        // Register device with player registrar to get player ID back
        var playerRegistration = PlayerRegistrar.Instance.RegisterDevice(deviceId);
        if (playerRegistration == null) return;
        // Determine which lane is the next available
        int playerLaneIndex = playerIdToLaneMap.Count + 1;
        if (playerLaneIndex <= 4)
        {
            // Get the PlayerLane for the player
            var playerLane = PlayerLanesContainer.GetChild(playerLaneIndex - 1);
            if (playerLane == null) return;
            playerIdToLaneMap[playerRegistration.Id] = playerLane as Control;

            // Determine anchor points for that lane
            var anchorPoints = playerLaneAnchorPoints[playerLaneIndex];

            // Create a PlayerColorSelector instance for that player and pass in the anchor points and player ID
            var playerColorSelector = PlayerColorSelectorScene.Instantiate<PlayerColorSelector>();
            playerColorSelector.InitializePlayerColorSelector(anchorPoints, playerRegistration.Id);
            playerLane.AddChild(playerColorSelector);
            playerColorSelector.ColorSelected += SetPlayerColor;
            playerColorSelector.PlayerReady += OnPlayerReady;
            playerReadyStates[playerRegistration.Id] = false;

            // Selectors start on the first color; without this, a player who never moves stays white
            PlayerRegistrar.Instance.SetPlayerColor(playerRegistration.Id, ColorOptions[0]);
        }
    }

    private void OnPlayerReady(int playerNumber, bool isReady)
    {
        playerReadyStates[playerNumber] = isReady;
        if (playerReadyLabels.TryGetValue(playerNumber, out var readyLabel))
        {
            readyLabel.Text = isReady ? "READY" : "";
        }

        bool everyoneReady = playerReadyStates.Count >= MIN_PLAYERS && playerReadyStates.Values.All(ready => ready);
        if (everyoneReady)
        {
            GD.Print("All players ready, starting game.");
            Audio.Instance.PlaySfx(Audio.MenuConfirm);
            // Deferred: we're inside an input callback, don't swap scenes mid-event
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://Scenes/Core_Spikeball.tscn");
        }
    }

    private void SetPlayerColor(int playerNumber, Vector2I position)
    {
        if (colorXPositionMap.TryGetValue(position.X, out var color))
        {
            PlayerRegistrar.Instance.SetPlayerColor(playerNumber, color);
        }
        else
        {
            GD.PushWarning($"No color at selector x={position.X} for Player {playerNumber}");
        }
    }

    // Where a selector sits over a color swatch. Used for both the anchor points and
    // the color lookup so the two always agree.
    private static int SelectorX(Control colorOption)
    {
        return (int)(colorOption.Position.X + colorOption.Size.X / 2 - 8);
    }


    private void InitializeColorOptions()
    {
        foreach (var color in ColorOptions)
        {
            var colorOption = ColorOptionTemplate.Duplicate() as Control;
            var colorRect = colorOption.GetNode<ColorRect>("ColorRect");
            colorRect.Color = color;
            ColorOptionsContainer.AddChild(colorOption);
        }
        ColorOptionTemplate.Free();

        CallDeferred(nameof(MapColorPositions));
    }

    private void MapColorPositions()
    {
        foreach (Control child in ColorOptionsContainer.GetChildren())
        {
            colorXPositionMap.Add(SelectorX(child), child.GetNode<ColorRect>("ColorRect").Color);
        }

        InitializePlayerLanes();
    }


    private void InitializePlayerLanes()
    {
        for (int i = 0; i < PlayerLanesContainer.GetChildCount(); i++)
        {
            if (PlayerLanesContainer.GetChild(i) is Control playerLane)
            {
                playerNumberLabels[i + 1] = playerLane.GetNode<Label>($"Player{i + 1}LabelContainer/Player{i + 1}Label");
                playerReadyLabels[i + 1] = playerLane.GetNode<Label>($"Player{i + 1}LabelContainer/Player{i + 1}ReadyLabel");
                var anchorPoints = new Array<Vector2I>();
                foreach (Control child in ColorOptionsContainer.GetChildren())
                {
                    if (child is Control colorOption)
                    {
                        // Center of the player lane vertically, in the lane's own coordinates
                        // (the selector is added as a child of the lane, so don't add the lane's position)
                        float centerY = playerLane.Size.Y / 2 - 8;

                        Vector2I anchorPoint = new Vector2I(SelectorX(colorOption), (int)centerY);
                        GD.Print($"Anchor point for Player {i + 1}: {anchorPoint}");
                        anchorPoints.Add(anchorPoint);
                    }
                }
                playerLaneAnchorPoints.Add(i + 1, anchorPoints);
            }
        }
        GD.Print("Player lanes anchor points initialized.");
        GD.Print(playerLaneAnchorPoints.Count + " player lanes anchor points found.");

    }
}

using Godot;
using Godot.Collections;
using Players;
using System;
using System.Linq;

public partial class SpikeballManager : Node2D
{
    public enum RoundResult
    {
        BallScored,
        BallStopped,
        Debug
    }

    public Dictionary<int, Player> Players { get; private set; } = new Dictionary<int, Player>();
    public Dictionary<int, PlayerController> PlayerControllers { get; private set; } = new Dictionary<int, PlayerController>();
    public Dictionary<int, int> PlayerScores { get; private set; } = new Dictionary<int, int>();
    public Dictionary<int, bool> PlayerHasBeenBallRecently { get; private set; } = new Dictionary<int, bool>();
    public const double ROUND_DURATION = 15.0;
    public const double PRE_ROUND_DURATION = 3.0;
    public const double POST_ROUND_DURATION = 2.0;

    public PackedScene BallScene;
    public PackedScene SpikeBallScene;

    public Timer RoundTimer;
    public Timer PreRoundTimer;
    public Timer PostRoundTimer;

    public StartUI StartUI { get; private set; }

    private bool roundEnded = false;
    // The ticking cue for the final seconds of a round; kept so it can be cut off if the round ends early
    private AudioStreamPlayer lastSecondsCue;
    private bool lastSecondsCuePlayed = false;
    private const double LAST_SECONDS_CUE_AT = 3.0;

    [Signal]
    public delegate void BallPlayerChangedEventHandler();

    [Signal]
    public delegate void GoalScoredEventHandler();

    [Signal]
    public delegate void GoalStoppedEventHandler();

    public override void _Ready()
    {
        StartUI = GetNode<StartUI>("StartUI");
        GD.Print("SpikeballManager initialized.");
        BallScene = ResourceLoader.Load<PackedScene>("res://Scenes/Player_Ball.tscn");
        SpikeBallScene = ResourceLoader.Load<PackedScene>("res://Scenes/Player_Spikeball.tscn");
        this.GoalScored += () => EndRound(RoundResult.BallScored);
        this.GoalStopped += () => EndRound(RoundResult.BallStopped);
        RoundTimer = new Timer();
        RoundTimer.WaitTime = ROUND_DURATION;
        RoundTimer.OneShot = true;
        RoundTimer.Timeout += RoundEndTimeout;
        AddChild(RoundTimer);
        PreRoundTimer = new Timer();
        PreRoundTimer.WaitTime = PRE_ROUND_DURATION;
        PreRoundTimer.OneShot = true;
        PreRoundTimer.Timeout += StartRound;
        AddChild(PreRoundTimer);
        PostRoundTimer = new Timer();
        PostRoundTimer.WaitTime = POST_ROUND_DURATION;
        PostRoundTimer.OneShot = true;
        PostRoundTimer.Timeout += StartPostRound;
        AddChild(PostRoundTimer);
        GD.Print("SpikeballManager ready.");
        Audio.Instance.PlayMusic(Audio.IngameTrack);
        StartGame();
    }

    public void StartGame()
    {
        GD.Print("Starting game...");
        Players.Clear();
        PlayerControllers.Clear();
        PlayerScores.Clear();
        PlayerHasBeenBallRecently.Clear();

        var registeredPlayers = PlayerRegistrar.Instance.GetRegisteredPlayers();

        // Launched straight into this scene (F6) without going through the lobby:
        // drop in a keyboard player so there's something to test with.
        if (registeredPlayers.Count == 0)
        {
            GD.Print("No registered players, adding a keyboard player for testing.");
            var keyboardPlayer = PlayerRegistrar.Instance.RegisterDevice(PlayerRegistrar.KEYBOARD_DEVICE);
            keyboardPlayer.Color = Colors.Orange;
        }

        foreach (var playerRegistration in registeredPlayers)
        {
            Player player = new Player
            {
                Id = playerRegistration.Id,
                Mode = PlayerMode.Setup,
                Color = playerRegistration.Color,
                IsBot = playerRegistration.IsBot
            };
            Players.Add(playerRegistration.Id, player);
            PlayerScores.Add(playerRegistration.Id, 0);
            PlayerHasBeenBallRecently.Add(playerRegistration.Id, false);
        }

        StartUI.CreatePlayerScoreUI(Players);
        StartPreRound();
    }

    public void StartPreRound()
    {
        GD.Print("Starting pre-round...");
        StartUI.PreRoundTimerPanel.Visible = true;
        StartUI.PreRoundTimerLabel.Visible = true;
        StartUI.PreRoundTimerLabel.Text = "Get Ready!";
        StartUI.ListenForPreRoundTimer = true;
        PreRoundTimer.Start();
        // Beeps land on 3, 2, 1, in step with the countdown label
        Audio.Instance.PlaySfx(Audio.Countdown);
    }

    private void StartRound()
    {
        GD.Print("Starting round...");
        roundEnded = false;
        lastSecondsCuePlayed = false;
        GD.Print("Picking new ball player...");
        // just in case
        PlayerControllers.Clear();
        ClearPlayerControllers();
        var roundBallPlayer = PickBallPlayer();

        GD.Print($"New ball player: {roundBallPlayer.Id} - {roundBallPlayer.Mode}");
        GD.Print("Setting up ball player controller...");
        Node2D parentNode = GetTree().Root.GetNode<Node2D>("Core_Spikeball");

        PlayerController ballPlayer = BallScene.Instantiate<PlayerController>();
        PlayerControllers.Add(roundBallPlayer.Id, ballPlayer);
        Marker2D ballSpawn = parentNode.GetNode<Marker2D>("SpawnPoints/Ball");

        // Add to the tree before init: InitPlayerState reaches the manager via GetParent()
        parentNode.AddChild(ballPlayer);
        ballPlayer.InitPlayerState(roundBallPlayer);
        ballPlayer.GlobalPosition = ballSpawn.GlobalPosition;
        GD.Print("Ball player controller setup complete.");
        GD.Print("Setting up spike ball players...");
        foreach (var player in Players.Values.Where(p => p.Mode == PlayerMode.SpikeBall))
        {
            GD.Print($"Setting up spike ball player: {player.Id}");
            PlayerController spikeBallPlayer = SpikeBallScene.Instantiate<PlayerController>();
            PlayerControllers.Add(player.Id, spikeBallPlayer);
            Node2D spikeBallSpawns = parentNode.GetNode<Node2D>("SpawnPoints/SpikeBalls");
            var spikeBallMarkers = spikeBallSpawns.GetChildren().OfType<Marker2D>();
            Marker2D randomSpawn = spikeBallMarkers.ElementAt(new RandomNumberGenerator().RandiRange(0, spikeBallMarkers.Count() - 1));
            parentNode.AddChild(spikeBallPlayer);
            spikeBallPlayer.InitPlayerState(player);
            spikeBallPlayer.GlobalPosition = randomSpawn.GlobalPosition;
        }
        GD.Print("Spike ball players setup complete.");

        StartUI.PreRoundTimerPanel.Visible = false;
        StartUI.PreRoundTimerLabel.Visible = false;
        StartUI.RoundTimerLabel.Visible = true;
        GD.Print("Starting round timer...");
        RoundTimer.Start();
    }

    private void StartPostRound()
    {
        GD.Print("Starting post-round...");
        GD.Print("Clearing player controllers...");
        ClearPlayerControllers();

        GD.Print("Determining if game should end...");
        if (PlayerScores.Values.Any(score => score >= 10))
        {
            EndGame();
        }
        else
        {
            StartPreRound();
        }
    }

    public void EndRound(RoundResult roundResult)
    {
        GD.Print($"Attempting to end round with result: {roundResult}");
        if (roundEnded) return;
        roundEnded = true;
        GD.Print($"Round ended with result: {roundResult}");
        RoundTimer.Stop();
        if (IsInstanceValid(lastSecondsCue)) lastSecondsCue.Stop();
        GD.Print("Calculating scores...");
        var playerId = GetBallPlayer().Id;
        if (roundResult == RoundResult.BallScored)
        {
            PlayerScores[playerId] += PlayerScores.Count - 1;
        }
        else if (roundResult == RoundResult.BallStopped)
        {
            foreach (var playerScore in PlayerScores)
            {
                if (playerScore.Key != playerId)
                    PlayerScores[playerScore.Key] += 1;
            }
        }
        GD.Print("Scores calculated.");
        GD.Print("Updating player scores in UI...");
        StartUI.UpdatePlayerScores(PlayerScores);
        GD.Print("Player scores updated in UI.");
        PostRoundTimer.Start();
    }

    public void EndGame()
    {
        GD.Print("Game Over! Scores: ");
        foreach (var score in PlayerScores)
        {
            GD.Print($"Player {score.Key}: {score.Value}");
        }
        ClearPlayerControllers();

        int winnerId = PlayerScores.MaxBy(score => score.Value).Key;
        StartUI.ListenForPreRoundTimer = false;
        StartUI.RoundTimerLabel.Visible = false;
        StartUI.PreRoundTimerPanel.Visible = true;
        StartUI.PreRoundTimerLabel.Visible = true;
        StartUI.PreRoundTimerLabel.Text = $"PLAYER {winnerId} WINS!";
        StartUI.PreRoundTimerLabel.Modulate = Players[winnerId].Color;

        // Let the fanfare finish before the next match starts
        Audio.Instance.PlaySfx(Audio.EndGameFanfare);
        GetTree().CreateTimer(Audio.EndGameFanfare.GetLength()).Timeout += () =>
        {
            StartUI.PreRoundTimerLabel.Modulate = Colors.White;
            StartGame();
        };
    }

    public override void _Process(double delta)
    {
        if (!roundEnded && !lastSecondsCuePlayed && !RoundTimer.IsStopped() && RoundTimer.TimeLeft <= LAST_SECONDS_CUE_AT)
        {
            lastSecondsCuePlayed = true;
            // Ticks land on 3, 2, 1 seconds left and finish as the timer hits 0
            lastSecondsCue = Audio.Instance.PlaySfx(Audio.LastTimer);
        }
    }

    private void ClearPlayerControllers()
    {
        PlayerControllers.Values.ToList().ForEach(pc => pc.Free());
        PlayerControllers.Clear();
    }


    // True from round start until the round ends (goal, pop, or timeout)
    public bool RoundInPlay => !roundEnded && !RoundTimer.IsStopped();

    // The ball's node for the current round, or null between rounds
    public PlayerController GetBallController()
    {
        return PlayerControllers.Values.FirstOrDefault(pc => IsInstanceValid(pc) && pc.PlayerMode == PlayerMode.Ball);
    }

    public Player GetBallPlayer()
    {
        GD.Print("Getting ball player...");
        return Players.Values.FirstOrDefault(player => player.Mode == PlayerMode.Ball);
    }

    // purely debugging input
    public override void _Input(InputEvent @event)
    {
        // "Restart_Game" no longer exists in the InputMap, so this is a raw key check (F5)
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.PhysicalKeycode == Key.F5)
        {
            EndRound(RoundResult.Debug);
        }
    }

    private Player PickBallPlayer()
    {
        if (PlayerHasBeenBallRecently.All(hasBeenBall => hasBeenBall.Value == true))
        {
            PlayerHasBeenBallRecently.Keys.ToList().ForEach(key => PlayerHasBeenBallRecently[key] = false);
        }
        var availablePlayers = PlayerHasBeenBallRecently.Where(hasBeenBall => hasBeenBall.Value == false).ToList();
        RandomNumberGenerator rng = new RandomNumberGenerator();
        rng.Randomize();
        var newBallPlayerId = availablePlayers[rng.RandiRange(0, availablePlayers.Count - 1)].Key;
        var newBallPlayer = Players.Values.FirstOrDefault(p => p.Id == newBallPlayerId);
        newBallPlayer.Mode = PlayerMode.Ball;
        PlayerHasBeenBallRecently[newBallPlayerId] = true;
        Players.Values.Where(p => p.Id != newBallPlayer.Id).ToList().ForEach(p => p.Mode = PlayerMode.SpikeBall);
        EmitSignal(nameof(BallPlayerChanged));
        return newBallPlayer;
    }

    private void RoundEndTimeout()
    {
        PlayerController ballPlayerController = PlayerControllers.Values.FirstOrDefault(pc => pc.PlayerMode == PlayerMode.Ball);
        ballPlayerController?.Explode();
        EmitSignal(SignalName.GoalStopped);
    }

}

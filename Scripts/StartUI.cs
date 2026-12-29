using Godot;
using Godot.Collections;
using Players;
using System;

public partial class StartUI : Control
{
    public Button StartButton;
    public HBoxContainer PlayerScoresContainer;
    public PackedScene ScoreLabelScene = ResourceLoader.Load<PackedScene>("res://Scenes/ScoreLabel.tscn");
    public Panel PreRoundTimerPanel;
    public Label PreRoundTimerLabel;
    public bool ListenForPreRoundTimer = false;
    public Label RoundTimerLabel;
    public Dictionary<int, Label> PlayerScoreLabels = new Dictionary<int, Label>();
    // Read through the manager every time: StartUI is the manager's child, so its _Ready runs
    // before the manager's, when these timers don't exist yet. Caching them there stored null.
    public Timer PreRoundTimer => GetParent<SpikeballManager>().PreRoundTimer;
    public Timer RoundTimer => GetParent<SpikeballManager>().RoundTimer;

    public override void _Ready()
    {
        PlayerScoresContainer = GetNode<HBoxContainer>("PlayerScoresContainer");
        PreRoundTimerPanel = GetNode<Panel>("PreRoundTimerPanel");
        PreRoundTimerLabel = GetNode<Label>("PreRoundTimerPanel/PreRoundTimerLabel");
        RoundTimerLabel = GetNode<Label>("RoundTimerLabel");
    }

    public void CreatePlayerScoreUI(Dictionary<int, Player> players)
    {
        var existingScoreLabels = PlayerScoresContainer.GetChildren();
        foreach (var label in existingScoreLabels)
        {
            if (label is Label scoreLabel)
            {
                PlayerScoresContainer.RemoveChild(scoreLabel);
                scoreLabel.QueueFree();
            }
        }

        PlayerScoreLabels.Clear();

        foreach (var player in players.Values)
        {
            var scoreLabel = ScoreLabelScene.Instantiate<Label>();
            scoreLabel.Text = "0";
            scoreLabel.LabelSettings = new LabelSettings
            {
                FontColor = player.Color,
            };
            PlayerScoresContainer.AddChild(scoreLabel);
            PlayerScoreLabels[player.Id] = scoreLabel;
        }
    }

    public void UpdatePlayerScores(Dictionary<int, int> playerScores)
    {
        foreach (var score in playerScores)
        {
            if (PlayerScoreLabels.TryGetValue(score.Key, out var scoreLabel))
            {
                scoreLabel.Text = score.Value.ToString();
            }
        }
    }

    public override void _Process(double delta)
    {
        if (RoundTimer == null || PreRoundTimer == null) return;

        if (ListenForPreRoundTimer)
        {
            // Round up so a 3s countdown reads 3, 2, 1 (in step with the countdown beeps), not 2, 1, 0
            PreRoundTimerLabel.Text = Mathf.CeilToInt(PreRoundTimer.TimeLeft).ToString();
        }

        // During the pre-round countdown the round clock hasn't started: show the full round, not 0
        double roundTimeLeft = PreRoundTimer.IsStopped() ? RoundTimer.TimeLeft : SpikeballManager.ROUND_DURATION;
        RoundTimerLabel.Text = Mathf.CeilToInt(roundTimeLeft).ToString();
    }
}

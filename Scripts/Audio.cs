using Godot;

// Autoload: owns the music (so it survives scene changes) and plays one-shot sound effects.
public partial class Audio : Node
{
    public static Audio Instance { get; private set; }

    public static readonly AudioStream MenuTrack = Load("Music/menu_track.ogg");
    public static readonly AudioStream IngameTrack = Load("Music/ingame_track.ogg");

    public static readonly AudioStream SelectorMove = Load("SFX/selector_move.wav");
    public static readonly AudioStream ReadyUp = Load("SFX/ready_up.wav");
    public static readonly AudioStream Unready = Load("SFX/unready.wav");
    public static readonly AudioStream MenuConfirm = Load("SFX/menu_confirm.wav");
    public static readonly AudioStream Countdown = Load("SFX/countdown.wav");
    public static readonly AudioStream LastTimer = Load("SFX/last_timer.wav");
    public static readonly AudioStream Boost = Load("SFX/boost.wav");
    public static readonly AudioStream Explosion = Load("SFX/explosion.wav");
    public static readonly AudioStream Goal = Load("SFX/goal.wav");
    public static readonly AudioStream EndGameFanfare = Load("SFX/end_game_fanfare.wav");

    private const float MUSIC_VOLUME_DB = -8f;
    private AudioStreamPlayer musicPlayer;

    public override void _Ready()
    {
        Instance = this;
        // Keep playing while the game is paused / between scenes
        ProcessMode = ProcessModeEnum.Always;
        musicPlayer = new AudioStreamPlayer { VolumeDb = MUSIC_VOLUME_DB };
        AddChild(musicPlayer);
    }

    // Switches tracks; calling it with the track that's already playing does nothing,
    // so the lobby music doesn't restart every time the lobby scene loads.
    public void PlayMusic(AudioStream track)
    {
        if (musicPlayer.Stream == track && musicPlayer.Playing) return;
        musicPlayer.Stream = track;
        musicPlayer.Play();
    }

    // Plays a sound on its own player so overlapping sounds (e.g. several explosions) don't cut
    // each other off. pitchVariation 0.1 = random pitch within ±10%. Returns the player so a
    // long cue (like the last-seconds ticks) can be stopped early.
    public AudioStreamPlayer PlaySfx(AudioStream sound, float pitchVariation = 0f)
    {
        var player = new AudioStreamPlayer
        {
            Stream = sound,
            PitchScale = 1f + (float)GD.RandRange(-pitchVariation, pitchVariation)
        };
        AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
        return player;
    }

    private static AudioStream Load(string path)
    {
        return GD.Load<AudioStream>("res://Assets/Audio/" + path);
    }
}

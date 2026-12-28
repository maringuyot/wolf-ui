using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace WolfUI;

/// <summary>
/// Plays the sounds of the menus. Moving and selecting are handled here for every button, the rest calls <see cref="Play"/>.
/// </summary>
[GlobalClass]
public partial class SoundEffects : Node
{
    /// <summary>
    /// From the least to the most important: only the last one plays when there are several at once.
    /// The exception is <see cref="Tick"/>, which plays along with <see cref="Move"/>.
    /// </summary>
    public enum Sound
    {
        Move,
        Accept,
        /// <summary>A key of the number pad, instead of <see cref="Accept"/>.</summary>
        Tick,
        Back,
        Error,
        Ready
    }

    private const int FramesWithoutMove = 4;

    // The buttons that already have sounds, because a button can enter the tree more than once.
    private static readonly StringName ButtonGroup = "HasSoundEffects";

    private static readonly StringName[] Directions =
        ["ui_left", "ui_right", "ui_up", "ui_down", "ui_focus_next", "ui_focus_prev"];

    private static Sound? _next;
    private static bool _hasMoved;

    private readonly Dictionary<Sound, AudioStreamPlayer> _players = [];
    private ulong _inputFrame;
    private int _framesUntilMove;

    public override void _Ready()
    {
        foreach (var sound in Enum.GetValues<Sound>())
        {
            var player = new AudioStreamPlayer
            {
                Stream = GD.Load<AudioStream>($"res://Audio/{sound.ToString().ToLower()}.wav"),
                MaxPolyphony = 10 // Otherwise a sound that is played again cuts off the previous one.
            };
            _players[sound] = player;
            AddChild(player);
        }

        foreach (var button in GetTree().Root.FindChildren("*", nameof(Button), owned: false))
            AddSounds(button);
        GetTree().NodeAdded += AddSounds;
    }

    public override void _ExitTree()
    {
        GetTree().NodeAdded -= AddSounds;
    }

    private void AddSounds(Node node)
    {
        if (node is not Button button || button.IsInGroup(ButtonGroup)) return;
        button.AddToGroup(ButtonGroup);
        button.FocusEntered += PlayMove;
        button.Pressed += () => Play(Sound.Accept);
    }

    /// <summary>Plays a sound at the end of this frame, unless a more important one is asked for as well.</summary>
    public static void Play(Sound sound)
    {
        if (sound == Sound.Move)
            _hasMoved = true;
        else if (_next is null || sound > _next)
            _next = sound;
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true } || Directions.Any(d => @event.IsActionPressed(d, true)))
            _inputFrame = Engine.GetProcessFrames();
    }

    public override void _Process(double delta)
    {
        if (_framesUntilMove > 0)
            _framesUntilMove--;

        var (sound, hasMoved) = (_next, _hasMoved);
        (_next, _hasMoved) = (null, false);

        // Number keys are pressed quickly after moving to them, so both are heard. Others hide the move they cause.
        if (sound is not (null or Sound.Tick))
            _framesUntilMove = FramesWithoutMove;
        if (hasMoved && _framesUntilMove == 0)
            _players[Sound.Move].Play();
        if (sound is { } other)
            _players[other].Play();
    }

    // The highlight also moves on its own, for example when a page has loaded.
    private void PlayMove()
    {
        if (HoverFocus.IsMovingFocus || Engine.GetProcessFrames() - _inputFrame <= 1)
            Play(Sound.Move);
    }
}

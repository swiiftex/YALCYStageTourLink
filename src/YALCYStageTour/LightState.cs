using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace YALCYStageTour;

public enum SongPhase
{
    Waiting,
    Playing,
    Ended,
}

/// <summary>One frame of the song as the game sees it.</summary>
/// <param name="Beats">Beats since the chart started (whole numbers fall on beat lines).</param>
/// <param name="Measures">Measures since the chart started (whole numbers fall on bar lines).</param>
/// <param name="LightingIndex">Which lighting event of the chart is current, or -1 before the first.</param>
/// <param name="Preset">The current lighting event's preset name, or null.</param>
public readonly record struct SongFrame(
    SongPhase Phase,
    bool Paused,
    double Beats,
    double Measures,
    float Bpm,
    int LightingIndex,
    string? Preset);

/// <summary>
/// Keeps what YALCY should be showing and builds the 51-byte YARG packets (datagram version 5) that tell it.
/// Beats, keyframes and effects are pulses: each goes out in one packet, followed by a quiet one, so YALCY sees a change.
/// </summary>
public sealed class LightState
{
    public const int PacketSize = 51;
    public const int FogMs = 8000;

    private const uint Header = 0x59415247; // "YARG"
    private const byte MeasureBeat = 0;
    private const byte StrongBeat = 1;
    private const byte NoBeat = 3;
    private const byte SceneMenu = 1;
    private const byte SceneGameplay = 2;
    private const byte SceneScore = 3;
    private const byte AtMenu = 0;
    private const byte Unpaused = 1;
    private const byte PausedState = 2;
    private const byte VenueLarge = 2;

    // Byte offsets in the packet (YALCY's UdpIntake.ByteIndexName).
    private const int VersionAt = 4, PlatformAt = 5, SceneAt = 6, PauseAt = 7, VenueAt = 8, BpmAt = 9;
    private const int CueAt = 34, FogAt = 36, FogRemainingAt = 37, StrobeAt = 39, BeatAt = 40, KeyframeAt = 41, BonusAt = 42;

    private readonly PresetCues _cues;
    private readonly Queue<byte> _beats = new();
    private readonly Queue<byte> _keyframes = new();
    private int _bonuses;
    private bool _lastHadPulse;

    private bool _inSong;
    private bool _paused;
    private byte _scene = SceneMenu;
    private float _bpm = 120f;
    private long _fogUntilMs;
    private long _lastBeat = long.MinValue;
    private long _lastMeasure = long.MinValue;
    private int _lightingIndex = -1;

    public LightState(PresetCues cues)
    {
        _cues = cues;
    }

    public Cue Cue { get; private set; } = Cue.Menu;
    public Cue Strobe { get; private set; } = Cue.Strobe_Off;
    public float Bpm => _bpm;
    public bool InSong => _inSong;

    /// <summary>Beats and bar beats sent since the song started, for the log.</summary>
    public int BeatsSent { get; private set; }
    public int MeasuresSent { get; private set; }
    public int EffectsSent { get; private set; }

    /// <summary>True when YALCY has not seen the latest state yet, or a pulse is waiting.</summary>
    public bool Changed { get; private set; } = true;

    private bool HasPulses => _beats.Count > 0 || _keyframes.Count > 0 || _bonuses > 0;

    /// <summary>No song is loaded: the game is in its menus.</summary>
    public void Menu()
    {
        if (!_inSong && _scene == SceneMenu) return;
        _inSong = false;
        _paused = false;
        _scene = SceneMenu;
        Cue = Cue.Menu;
        Strobe = Cue.Strobe_Off;
        _fogUntilMs = 0;
        ResetSong();
        Changed = true;
    }

    public void Song(in SongFrame frame, long nowMs)
    {
        var scene = frame.Phase == SongPhase.Ended ? SceneScore : SceneGameplay;
        if (!_inSong || scene != _scene || frame.Paused != _paused) Changed = true;
        if (!_inSong) ResetSong();
        _inSong = true;
        _scene = scene;
        _paused = frame.Paused;

        var cue = frame.Phase switch
        {
            SongPhase.Ended => Cue.Score,
            SongPhase.Waiting => Cue.Intro,
            _ => frame.Preset is null ? Cue.Default : _cues.Map(frame.Preset),
        };
        var strobe = frame.Phase == SongPhase.Playing ? PresetCues.StrobeFor(frame.Preset) : Cue.Strobe_Off;

        if (frame.LightingIndex != _lightingIndex)
        {
            // A new lighting event that keeps the same cue still moves cues that step on keyframes.
            if (frame.Phase == SongPhase.Playing && _lightingIndex >= 0 && frame.LightingIndex > _lightingIndex && cue == Cue)
            {
                _keyframes.Enqueue((byte)Cue.Keyframe_Next);
                Changed = true;
            }

            _lightingIndex = frame.LightingIndex;
        }

        if (cue != Cue || strobe != Strobe) Changed = true;
        Cue = cue;
        Strobe = strobe;

        if (frame.Bpm >= 20f && frame.Bpm <= 400f && Math.Abs(frame.Bpm - _bpm) > 0.5f)
        {
            _bpm = frame.Bpm;
            Changed = true;
        }

        TrackBeats(frame);
    }

    /// <summary>A special effect fired on stage: smoke also turns the fog on for a while.</summary>
    public void Effect(bool fog, long nowMs)
    {
        _bonuses++;
        EffectsSent++;
        if (fog) _fogUntilMs = nowMs + FogMs;
        Changed = true;
    }

    public byte[] NextPacket(long nowMs)
    {
        var beat = NoBeat;
        byte keyframe = 0;
        var bonus = false;

        if (!_lastHadPulse)
        {
            if (_beats.Count > 0) beat = _beats.Dequeue();
            if (_keyframes.Count > 0) keyframe = _keyframes.Dequeue();
            if (_bonuses > 0) { _bonuses--; bonus = true; }
        }

        _lastHadPulse = beat != NoBeat || keyframe != 0 || bonus;
        Changed = _lastHadPulse || HasPulses;

        var packet = new byte[PacketSize];
        BinaryPrimitives.WriteUInt32LittleEndian(packet, Header);
        packet[VersionAt] = 5;
        packet[PlatformAt] = 1; // Windows
        packet[SceneAt] = _scene;
        packet[PauseAt] = !_inSong ? AtMenu : _paused ? PausedState : Unpaused;
        packet[VenueAt] = _inSong ? VenueLarge : (byte)0;
        BinaryPrimitives.WriteSingleLittleEndian(packet.AsSpan(BpmAt), _bpm);
        packet[CueAt] = (byte)Cue;

        var fogLeft = _fogUntilMs - nowMs;
        if (_inSong && fogLeft > 0)
        {
            packet[FogAt] = 1;
            BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(FogRemainingAt), (ushort)Math.Min(ushort.MaxValue, fogLeft / 10));
        }

        packet[StrobeAt] = (byte)Strobe;
        packet[BeatAt] = beat;
        packet[KeyframeAt] = keyframe;
        packet[BonusAt] = (byte)(bonus ? 1 : 0);
        return packet;
    }

    private void TrackBeats(in SongFrame frame)
    {
        if (frame.Phase != SongPhase.Playing || double.IsNaN(frame.Beats) || double.IsNaN(frame.Measures))
        {
            _lastBeat = long.MinValue;
            return;
        }

        if (frame.Paused) return;

        var beat = (long)Math.Floor(frame.Beats);
        var measure = (long)Math.Floor(frame.Measures);

        // Only a step of one or two beats is played time; anything else is a seek or a restart, so just follow it.
        if (_lastBeat != long.MinValue && beat > _lastBeat && beat - _lastBeat <= 2)
        {
            var bar = measure > _lastMeasure;
            _beats.Enqueue(bar ? MeasureBeat : StrongBeat);
            BeatsSent++;
            if (bar) MeasuresSent++;
            Changed = true;
        }

        _lastBeat = beat;
        _lastMeasure = measure;
    }

    private void ResetSong()
    {
        _beats.Clear();
        _keyframes.Clear();
        _bonuses = 0;
        _lastBeat = long.MinValue;
        _lastMeasure = long.MinValue;
        _lightingIndex = -1;
        BeatsSent = 0;
        MeasuresSent = 0;
        EffectsSent = 0;
    }
}

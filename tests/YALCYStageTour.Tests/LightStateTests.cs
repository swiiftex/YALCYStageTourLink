using System;
using System.Buffers.Binary;
using Xunit;
using YALCYStageTour;

namespace YALCYStageTour.Tests;

public sealed class LightStateTests
{
    private static SongFrame Playing(double beats, string? preset = "neutral_verse", int index = 0, bool paused = false) =>
        new(SongPhase.Playing, paused, beats, beats / 4, 120f, index, preset);

    // A song already playing, with its first packets sent.
    private static LightState InSong(double beats = 0.5)
    {
        var state = new LightState(new PresetCues());
        state.Song(Playing(beats), 0);
        Drain(state);
        return state;
    }

    private static void Drain(LightState state)
    {
        for (var i = 0; i < 20 && state.Changed; i++) state.NextPacket(0);
    }

    [Fact]
    public void MenuPacketsAreValidAndUseTheMenuCue()
    {
        var packet = new LightState(new PresetCues()).NextPacket(0);
        Assert.Equal(51, packet.Length);
        Assert.Equal(0x59415247u, BinaryPrimitives.ReadUInt32LittleEndian(packet));
        Assert.Equal(5, packet[4]);
        Assert.Equal(1, packet[6]); // menu
        Assert.Equal(0, packet[7]); // at menu
        Assert.Equal((byte)Cue.Menu, packet[34]);
        Assert.Equal(3, packet[40]); // no beat
    }

    [Fact]
    public void SongPacketsCarryTheCueAndTempo()
    {
        var state = new LightState(new PresetCues());
        state.Song(Playing(0.5, "excited_chorus"), 0);
        var packet = state.NextPacket(0);
        Assert.Equal(51, packet.Length);
        Assert.Equal(2, packet[6]); // gameplay
        Assert.Equal(1, packet[7]); // unpaused
        Assert.Equal(2, packet[8]); // large venue
        Assert.Equal(120f, BinaryPrimitives.ReadSingleLittleEndian(packet.AsSpan(9)));
        Assert.Equal((byte)Cue.Frenzy, packet[34]);
        Assert.Equal((byte)Cue.Strobe_Off, packet[39]);
    }

    [Fact]
    public void EachBeatIsOnePulseFollowedByAQuietPacket()
    {
        var state = InSong(3.9);
        state.Song(Playing(4.1), 0); // crosses beat 4, which starts measure 1
        Assert.True(state.Changed);
        Assert.Equal(0, state.NextPacket(0)[40]); // measure beat
        Assert.Equal(3, state.NextPacket(0)[40]); // quiet
        Assert.False(state.Changed);

        state.Song(Playing(5.1), 0);
        Assert.Equal(1, state.NextPacket(0)[40]); // strong beat
    }

    [Fact]
    public void SeeksAndPausesSendNoBeats()
    {
        var state = InSong(10.5);
        state.Song(Playing(40.2), 0); // jumped ahead
        state.Song(Playing(2.2), 0); // restarted
        Assert.False(state.Changed);

        state.Song(Playing(3.4, paused: true), 0);
        var packet = state.NextPacket(0);
        Assert.Equal(2, packet[7]); // paused
        Assert.Equal(3, packet[40]);
    }

    [Fact]
    public void ANewEventWithTheSameCueSendsAKeyframe()
    {
        var state = InSong();
        state.Song(Playing(0.6, "neutral_verse", index: 1), 0);
        Assert.Equal((byte)Cue.Keyframe_Next, state.NextPacket(0)[41]);

        state.Song(Playing(0.7, "excited_chorus", index: 2), 0);
        var packet = state.NextPacket(0);
        Assert.Equal((byte)Cue.Frenzy, packet[34]);
        Assert.Equal(0, packet[41]);
    }

    [Fact]
    public void SmokeTurnsTheFogOnForAWhile()
    {
        var state = InSong();
        state.Effect(true, 1000);
        var packet = state.NextPacket(1000);
        Assert.Equal(1, packet[42]); // bonus effect
        Assert.Equal(1, packet[36]); // fog
        Assert.Equal(LightState.FogMs / 10, BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(37)));

        Assert.Equal(0, state.NextPacket(1000 + LightState.FogMs)[36]);
    }

    [Fact]
    public void WaitingEndingAndLeavingTheSong()
    {
        var state = new LightState(new PresetCues());
        state.Song(new SongFrame(SongPhase.Waiting, false, double.NaN, double.NaN, 0f, -1, null), 0);
        Assert.Equal((byte)Cue.Intro, state.NextPacket(0)[34]);

        state.Song(new SongFrame(SongPhase.Ended, false, 100, 25, 120f, 3, "neutral_verse"), 0);
        var score = state.NextPacket(0);
        Assert.Equal(3, score[6]);
        Assert.Equal((byte)Cue.Score, score[34]);

        state.Menu();
        Assert.True(state.Changed);
        Assert.Equal((byte)Cue.Menu, state.NextPacket(0)[34]);
    }

    [Fact]
    public void ImplausibleTempoIsIgnored()
    {
        var state = InSong();
        state.Song(new SongFrame(SongPhase.Playing, false, 0.6, 0.15, 5000f, 0, "neutral_verse"), 0);
        Assert.Equal(120f, state.Bpm);
        state.Song(new SongFrame(SongPhase.Playing, false, 0.7, 0.17, 150f, 0, "neutral_verse"), 0);
        Assert.Equal(150f, state.Bpm);
    }
}

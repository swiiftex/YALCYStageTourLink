using System;
using System.Collections.Generic;
using Xunit;
using YALCYStageTour;

namespace YALCYStageTour.Tests;

public sealed class PresetCuesTests
{
    [Fact]
    public void CueNumbersMatchYarg()
    {
        // The cue numbers YARG and YALCY use (YALCY's UdpIntake.CueByte).
        Assert.Equal(33, Enum.GetValues(typeof(Cue)).Length);
        Assert.Equal(0, (byte)Cue.Default);
        Assert.Equal(11, (byte)Cue.Cool_Automatic);
        Assert.Equal(14, (byte)Cue.Frenzy);
        Assert.Equal(24, (byte)Cue.Strobe_Off);
        Assert.Equal(26, (byte)Cue.Warm_Automatic);
        Assert.Equal(28, (byte)Cue.Keyframe_Next);
        Assert.Equal(30, (byte)Cue.Menu);
        Assert.Equal(32, (byte)Cue.NoCue);
    }

    [Theory]
    [InlineData("neutral_verse", Cue.Warm_Automatic)]
    [InlineData("neutral", Cue.Warm_Automatic)]
    [InlineData("pop_verse", Cue.Warm_Automatic)]
    [InlineData("pop_chorus", Cue.Frenzy)]
    [InlineData("metal_chorus", Cue.Dischord)]
    [InlineData("metal_verse", Cue.Default)]
    [InlineData("rock_chorus", Cue.Frenzy)]
    [InlineData("ballad_verse", Cue.Cool_Automatic)]
    [InlineData("harmonious_1", Cue.Harmony)]
    [InlineData("harmonious_2", Cue.Harmony)]
    [InlineData("off", Cue.Blackout_Slow)]
    [InlineData("light_verse", Cue.Cool_Automatic)]
    [InlineData("excited_chorus", Cue.Frenzy)]
    [InlineData("light_chorus", Cue.Harmony)]
    [InlineData("heavy_chorus", Cue.Dischord)]
    [InlineData("neutral_pre_chorus", Cue.Sweep)]
    [InlineData("serious_bridge", Cue.Silhouettes_Spotlight)]
    [InlineData("powerful_solo", Cue.Searchlights)]
    [InlineData("Neutral_Intro", Cue.Intro)]
    [InlineData("excited_outro", Cue.Flare_Slow)]
    [InlineData("heavy_ending", Cue.BigRockEnding)]
    [InlineData("blackout", Cue.Blackout_Fast)]
    [InlineData("powerful_something", Cue.Frenzy)]
    [InlineData("verse", Cue.Warm_Automatic)]
    [InlineData("", Cue.Default)]
    [InlineData(null, Cue.Default)]
    public void PresetsMapToCues(string? preset, Cue expected)
    {
        Assert.Equal(expected, new PresetCues().Map(preset));
    }

    [Fact]
    public void OverridesWinAndBadLinesAreReported()
    {
        var warnings = new List<string>();
        var overrides = PresetCues.ParseOverrides(new[]
        {
            "# comment",
            "",
            " Neutral_Verse = stomp ",
            "excited_chorus = NotACue",
            "no equals sign",
        }, warnings.Add);

        var cues = new PresetCues(overrides);
        Assert.Equal(Cue.Stomp, cues.Map("neutral_verse"));
        Assert.Equal(Cue.Frenzy, cues.Map("excited_chorus"));
        Assert.Equal(2, warnings.Count);
    }

    [Theory]
    [InlineData("neutral_verse", Cue.Strobe_Off)]
    [InlineData("strobe", Cue.Strobe_Medium)]
    [InlineData("strobe_fast", Cue.Strobe_Fast)]
    [InlineData("strobe_fastest", Cue.Strobe_Fastest)]
    [InlineData("slow_strobe", Cue.Strobe_Slow)]
    public void StrobePresets(string preset, Cue expected)
    {
        Assert.Equal(expected, PresetCues.StrobeFor(preset));
    }

    [Theory]
    [InlineData("pyro_front", TriggerEffect.Bonus)]
    [InlineData("Smoke", TriggerEffect.Fog)]
    [InlineData("crowd_wave", TriggerEffect.None)]
    [InlineData(null, TriggerEffect.None)]
    public void TriggerEffects(string? trigger, TriggerEffect expected)
    {
        Assert.Equal(expected, PresetCues.EffectFor(trigger));
    }

    [Fact]
    public void IndexAtFindsTheCurrentEvent()
    {
        var events = new[] { new ChartEvent(1000, new[] { "a" }), new ChartEvent(5000, new[] { "b" }), new ChartEvent(9000, new[] { "c" }) };
        Assert.Equal(-1, ChartEvent.IndexAt(events, 999));
        Assert.Equal(0, ChartEvent.IndexAt(events, 1000));
        Assert.Equal(1, ChartEvent.IndexAt(events, 8999));
        Assert.Equal(2, ChartEvent.IndexAt(events, 50_000));
        Assert.Equal(-1, ChartEvent.IndexAt(Array.Empty<ChartEvent>(), 0));
    }
}

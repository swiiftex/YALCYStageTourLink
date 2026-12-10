namespace YALCYStageTour;

/// <summary>The lighting cue numbers YALCY reads from a YARG packet (YALCY's UdpIntake.CueByte).</summary>
public enum Cue : byte
{
    Default = 0,
    Dischord = 1,
    Chorus = 2,
    Cool_Manual = 3,
    Stomp = 4,
    Verse = 5,
    Warm_Manual = 6,
    BigRockEnding = 7,
    Blackout_Fast = 8,
    Blackout_Slow = 9,
    Blackout_Spotlight = 10,
    Cool_Automatic = 11,
    Flare_Fast = 12,
    Flare_Slow = 13,
    Frenzy = 14,
    Intro = 15,
    Harmony = 16,
    Silhouettes = 17,
    Silhouettes_Spotlight = 18,
    Searchlights = 19,
    Strobe_Fastest = 20,
    Strobe_Fast = 21,
    Strobe_Medium = 22,
    Strobe_Slow = 23,
    Strobe_Off = 24,
    Sweep = 25,
    Warm_Automatic = 26,
    Keyframe_First = 27,
    Keyframe_Next = 28,
    Keyframe_Previous = 29,
    Menu = 30,
    Score = 31,
    NoCue = 32,
}

/// <summary>What a venue trigger named in the chart does to the lights.</summary>
public enum TriggerEffect
{
    None,
    Bonus,
    Fog,
}

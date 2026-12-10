using System;
using System.Collections.Generic;

namespace YALCYStageTour;

/// <summary>
/// Turns Stage Tour's lighting preset names into YALCY cues. Presets are a style and a song section, such as
/// "pop_verse" or "metal_chorus", or a single word such as "neutral" or "off"; "harmonious_1" and the like are
/// numbered variants. Names listed in cues.txt win over the built-in table.
/// </summary>
public sealed class PresetCues
{
    // Each column of the table below, with the style words that fall in it.
    private static readonly string[][] Moods =
    {
        new[] { "light", "ballad", "soft", "calm", "chill", "acoustic" },
        new[] { "neutral", "normal", "default" },
        new[] { "serious", "dark", "moody", "grunge", "gloomy" },
        new[] { "excited", "pop", "dance", "funk", "disco", "party", "happy" },
        new[] { "powerful", "rock", "punk", "anthem", "epic" },
        new[] { "heavy", "metal", "hard", "aggressive" },
    };

    // One row per section, one column per mood in the order above; the last column is for presets without a mood.
    private static readonly Cue[] VerseRow = { Cue.Cool_Automatic, Cue.Warm_Automatic, Cue.Cool_Automatic, Cue.Warm_Automatic, Cue.Default, Cue.Default, Cue.Warm_Automatic };
    private static readonly Cue[] ChorusRow = { Cue.Harmony, Cue.Flare_Fast, Cue.Searchlights, Cue.Frenzy, Cue.Frenzy, Cue.Dischord, Cue.Frenzy };
    private static readonly Cue[] BridgeRow = { Cue.Flare_Slow, Cue.Sweep, Cue.Silhouettes_Spotlight, Cue.Sweep, Cue.Searchlights, Cue.Dischord, Cue.Sweep };
    private static readonly Cue[] SoloRow = { Cue.Flare_Slow, Cue.Flare_Slow, Cue.Searchlights, Cue.Searchlights, Cue.Searchlights, Cue.Searchlights, Cue.Searchlights };
    private static readonly Cue[] OtherRow = { Cue.Cool_Automatic, Cue.Warm_Automatic, Cue.Cool_Automatic, Cue.Sweep, Cue.Frenzy, Cue.Dischord, Cue.Default };

    private readonly IReadOnlyDictionary<string, Cue> _overrides;

    public PresetCues(IReadOnlyDictionary<string, Cue>? overrides = null)
    {
        _overrides = overrides ?? new Dictionary<string, Cue>();
    }

    /// <summary>Reads "preset = CueName" lines; blank lines and lines starting with # are skipped.</summary>
    public static Dictionary<string, Cue> ParseOverrides(IEnumerable<string> lines, Action<string>? warn = null)
    {
        var result = new Dictionary<string, Cue>(StringComparer.Ordinal);
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
            var eq = line.IndexOf('=');
            if (eq <= 0)
            {
                warn?.Invoke($"cues.txt: ignored \"{line}\" (expected preset = CueName)");
                continue;
            }

            var preset = Normalise(line.Substring(0, eq));
            var cueName = line.Substring(eq + 1).Trim();
            if (!Enum.TryParse(cueName, true, out Cue cue) || !Enum.IsDefined(typeof(Cue), cue))
            {
                warn?.Invoke($"cues.txt: unknown cue \"{cueName}\" for {preset}");
                continue;
            }

            result[preset] = cue;
        }

        return result;
    }

    public Cue Map(string? preset)
    {
        var p = Normalise(preset);
        if (p.Length == 0) return Cue.Default;
        if (_overrides.TryGetValue(p, out var chosen)) return chosen;

        if (p.Contains("blackout")) return Cue.Blackout_Fast;
        if (p == "off" || p == "dark" || p == "lights_off") return Cue.Blackout_Slow;
        if (p.Contains("harmon")) return Cue.Harmony;
        if (p.Contains("silhouette")) return Cue.Silhouettes;
        if (p.Contains("searchlight")) return Cue.Searchlights;

        var tokens = p.Split(new[] { '_', '-', ' ', '.' }, StringSplitOptions.RemoveEmptyEntries);
        var mood = Moods.Length; // no mood
        foreach (var token in tokens)
        {
            var i = Array.FindIndex(Moods, words => Array.IndexOf(words, token) >= 0);
            if (i >= 0) { mood = i; break; }
        }

        if (Has(tokens, "intro")) return Cue.Intro;
        if (Has(tokens, "ending", "end", "finale", "bre")) return Cue.BigRockEnding;
        if (Has(tokens, "outro")) return Cue.Flare_Slow;
        if (Has(tokens, "solo")) return SoloRow[mood];
        if (Has(tokens, "prechorus", "pre", "build", "buildup")) return Cue.Sweep;
        if (Has(tokens, "chorus", "hook", "refrain")) return ChorusRow[mood];
        if (Has(tokens, "bridge", "break", "breakdown", "interlude")) return BridgeRow[mood];
        if (Has(tokens, "verse")) return VerseRow[mood];
        return OtherRow[mood];
    }

    /// <summary>The strobe cue for a preset: Strobe_Off unless its name asks for a strobe.</summary>
    public static Cue StrobeFor(string? preset)
    {
        var p = Normalise(preset);
        if (!p.Contains("strobe")) return Cue.Strobe_Off;
        if (p.Contains("fastest")) return Cue.Strobe_Fastest;
        if (p.Contains("fast")) return Cue.Strobe_Fast;
        if (p.Contains("slow")) return Cue.Strobe_Slow;
        return Cue.Strobe_Medium;
    }

    /// <summary>What a chart venue trigger does, judged by its name.</summary>
    public static TriggerEffect EffectFor(string? trigger)
    {
        var t = Normalise(trigger);
        if (t.Length == 0) return TriggerEffect.None;
        if (t.Contains("fog") || t.Contains("smoke") || t.Contains("haze")) return TriggerEffect.Fog;
        foreach (var word in new[] { "pyro", "flame", "fire", "explo", "spark", "confetti", "flash", "laser", "boom" })
        {
            if (t.Contains(word)) return TriggerEffect.Bonus;
        }

        return TriggerEffect.None;
    }

    private static string Normalise(string? name) => (name ?? string.Empty).Trim().ToLowerInvariant();

    private static bool Has(string[] tokens, params string[] words)
    {
        foreach (var token in tokens)
        {
            foreach (var word in words)
            {
                if (token == word) return true;
            }
        }

        return false;
    }
}

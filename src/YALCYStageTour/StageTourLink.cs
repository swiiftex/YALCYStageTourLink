using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using HarmonyLib;
using Il2CppRebirthClient.Venues.Common;
using Il2CppRebirthClient.Venues.Common.SpecialEffects;
using Il2CppRebirthCommon.Parsing;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

[assembly: MelonInfo(typeof(YALCYStageTour.StageTourLink), "YALCY Stage Tour Link", "0.1.0", "YALCY")]
[assembly: MelonGame("RedOctane Games", "Stage Tour")]

namespace YALCYStageTour;

/// <summary>
/// Follows the song Stage Tour is playing and sends its lighting to YALCY as YARG packets over UDP.
/// It only reads the game: the chart's lighting events, beats and venue triggers, and the smoke and laser effects.
/// For offline play only.
/// </summary>
public sealed class StageTourLink : MelonMod
{
    internal static VenueController? Venue;
    internal static float LastVenueUpdate;
    internal static int PendingSmoke;
    internal static int PendingLasers;

    private const float PauseAfterSeconds = 0.5f;
    private const long HeartbeatMs = 250;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
    private MelonPreferences_Entry<string> _host = null!;
    private MelonPreferences_Entry<int> _port = null!;
    private MelonPreferences_Entry<bool> _logBeats = null!;
    private UdpClient? _udp;
    private LightState _state = null!;
    private PresetCues _cues = null!;
    private string _dataDir = string.Empty;

    private IntPtr _chart;
    private List<ChartEvent> _lighting = new();
    private List<ChartEvent> _triggers = new();
    private int _nextTrigger;
    private long _lastTime;
    private long _lastSend = long.MinValue;
    private long _lastError = long.MinValue;
    private int _beatsLogged;
    private bool _summaryLogged;

    public override void OnInitializeMelon()
    {
        var prefs = MelonPreferences.CreateCategory("YALCYStageTour", "YALCY Stage Tour Link");
        _host = prefs.CreateEntry("Host", "127.0.0.1", description: "Computer YALCY runs on");
        _port = prefs.CreateEntry("Port", 36107, description: "YALCY's YARG UDP port");
        _logBeats = prefs.CreateEntry("LogBeats", false, description: "Log the first beats and tempo of each song");

        _dataDir = Path.Combine(MelonEnvironment.UserDataDirectory, "YALCYStageTour");
        Directory.CreateDirectory(_dataDir);
        _cues = new PresetCues(LoadOverrides());
        _state = new LightState(_cues);

        _udp = new UdpClient();
        _udp.Connect(_host.Value, _port.Value);
        LoggerInstance.Msg($"Sending lighting to YALCY at {_host.Value}:{_port.Value}. Use this mod in offline modes only.");
    }

    public override void OnUpdate()
    {
        var now = _clock.ElapsedMilliseconds;
        try
        {
            Tick(now);
        }
        catch (Exception e)
        {
            if (now - _lastError > 5000)
            {
                _lastError = now;
                LoggerInstance.Error($"Could not read the venue: {e.Message}");
            }

            _state.Menu();
        }

        if (_udp is null || (!_state.Changed && now - _lastSend < HeartbeatMs)) return;
        try
        {
            var packet = _state.NextPacket(now);
            _udp.Send(packet, packet.Length);
        }
        catch (SocketException)
        {
            // YALCY is not listening yet; keep trying.
        }

        _lastSend = now;
    }

    public override void OnDeinitializeMelon()
    {
        _udp?.Dispose();
    }

    private void Tick(long now)
    {
        var venue = Venue;
        if (venue is null || venue.WasCollected || venue == null)
        {
            Venue = null;
            if (_state.InSong && !_summaryLogged) LogSummary("left the song");
            _chart = IntPtr.Zero;
            _state.Menu();
            return;
        }

        var chart = venue._chartData?.Chart;
        if (chart is null)
        {
            _state.Song(new SongFrame(SongPhase.Waiting, false, double.NaN, double.NaN, 0f, -1, null), now);
            return;
        }

        if (chart.Pointer != _chart) LoadChart(chart);

        var phase = venue.State switch
        {
            VenueState.Playing => SongPhase.Playing,
            VenueState.Ended => SongPhase.Ended,
            _ => SongPhase.Waiting,
        };
        var paused = venue._previousPauseState || (phase == SongPhase.Playing && Time.unscaledTime - LastVenueUpdate > PauseAfterSeconds);

        var time = venue.ChartVisualTime;
        var us = time.Value;
        var beatMap = chart.BeatMap;
        var beats = beatMap.TimeToBeats(time);
        var measures = beatMap.TimeToMeasures(time);
        var bpm = (float)((beatMap.TimeToBeats(Microseconds.FromMicroseconds(us + 1_000_000)) - beats) * 60.0);

        var index = ChartEvent.IndexAt(_lighting, us);
        var preset = index >= 0 ? _lighting[index].Names.FirstOrDefault(n => n.Length > 0) : null;
        if (preset is not null && _seen.Add(preset)) Remember("preset", preset, _cues.Map(preset).ToString());

        if (phase == SongPhase.Playing) FireTriggers(us, now);
        TakeEffects(now);

        if (_logBeats.Value && phase == SongPhase.Playing && _beatsLogged < 16 && Math.Floor(beats) > Math.Floor(BeatsAt(beatMap, _lastTime)))
        {
            _beatsLogged++;
            LoggerInstance.Msg($"beat {beats:0.00} measure {measures:0.00} at {us / 1000} ms, {bpm:0.0} BPM, preset {preset ?? "none"}");
        }

        _lastTime = us;
        _state.Song(new SongFrame(phase, paused, beats, measures, bpm, index, preset), now);
        if (phase == SongPhase.Ended && !_summaryLogged) LogSummary("song ended");
    }

    private static double BeatsAt(BeatMap map, long us) => map.TimeToBeats(Microseconds.FromMicroseconds(us));

    private void LoadChart(Chart chart)
    {
        _chart = chart.Pointer;
        _beatsLogged = 0;
        _summaryLogged = false;
        var venue = chart.Venue;
        var track = venue is null ? IntPtr.Zero : venue.Pointer;
        _lighting = ChartReader.ReadField(track, "<Lighting>k__BackingField");
        _triggers = ChartReader.ReadField(track, "<VenueTriggers>k__BackingField");
        _nextTrigger = 0;
        _lastTime = long.MinValue;

        var presets = _lighting.SelectMany(e => e.Names).Where(n => n.Length > 0).Distinct().ToList();
        LoggerInstance.Msg($"Song loaded: {_lighting.Count} lighting events ({string.Join(", ", presets.Take(12))}{(presets.Count > 12 ? ", ..." : "")}), {_triggers.Count} venue triggers.");
        LogTempo(chart.BeatMap);
        foreach (var name in _triggers.SelectMany(e => e.Names).Where(n => n.Length > 0).Distinct())
        {
            if (_seen.Add("trigger:" + name)) Remember("trigger", name, PresetCues.EffectFor(name).ToString());
        }
    }

    // The tempo at a few points of the song, to check beats line up with what you hear.
    private void LogTempo(BeatMap map)
    {
        var end = _lighting.Count > 0 ? _lighting[^1].Time : 120_000_000L;
        var samples = new List<string>();
        foreach (var at in new[] { end / 4, end / 2, end * 3 / 4 })
        {
            var beats = BeatsAt(map, at);
            var bpm = (BeatsAt(map, at + 1_000_000) - beats) * 60.0;
            var bars = map.TimeToMeasures(Microseconds.FromMicroseconds(at));
            samples.Add($"{at / 1_000_000}s: {bpm:0.0} BPM, beat {beats:0.0}, bar {bars:0.0}");
        }

        LoggerInstance.Msg("Tempo check: " + string.Join("; ", samples));
    }

    private void LogSummary(string why)
    {
        _summaryLogged = true;
        LoggerInstance.Msg($"{char.ToUpper(why[0])}{why[1..]}: sent {_state.BeatsSent} beats ({_state.MeasuresSent} bar beats) and {_state.EffectsSent} effects, last tempo {_state.Bpm:0.0} BPM.");
    }

    private void FireTriggers(long us, long now)
    {
        // A jump backwards (restart, rewind) starts from the right place again without firing anything.
        if (us < _lastTime - 500_000 || _lastTime == long.MinValue)
        {
            _nextTrigger = ChartEvent.IndexAt(_triggers, us) + 1;
            return;
        }

        while (_nextTrigger < _triggers.Count && _triggers[_nextTrigger].Time <= us)
        {
            foreach (var name in _triggers[_nextTrigger].Names)
            {
                var effect = PresetCues.EffectFor(name);
                if (effect != TriggerEffect.None) _state.Effect(effect == TriggerEffect.Fog, now);
            }

            _nextTrigger++;
        }
    }

    private void TakeEffects(long now)
    {
        for (var smoke = Interlocked.Exchange(ref PendingSmoke, 0); smoke > 0; smoke--) _state.Effect(true, now);
        for (var lasers = Interlocked.Exchange(ref PendingLasers, 0); lasers > 0; lasers--) _state.Effect(false, now);
    }

    private Dictionary<string, Cue> LoadOverrides()
    {
        var path = Path.Combine(_dataDir, "cues.txt");
        if (!File.Exists(path))
        {
            File.WriteAllLines(path, new[]
            {
                "# Pick the YALCY cue for a Stage Tour lighting preset, one per line: preset = CueName",
                "# The presets each song uses are listed in seen.txt next to this file, with the cue chosen for them.",
                "# Cues: " + string.Join(", ", Enum.GetNames(typeof(Cue)).Where(n => !n.StartsWith("Keyframe") && !n.StartsWith("Strobe"))),
                "# neutral_verse = Warm_Automatic",
            });
        }

        return PresetCues.ParseOverrides(File.ReadAllLines(path), LoggerInstance.Warning);
    }

    private void Remember(string kind, string name, string result)
    {
        try
        {
            File.AppendAllText(Path.Combine(_dataDir, "seen.txt"), $"{kind}\t{name}\t{result}{Environment.NewLine}");
        }
        catch (IOException)
        {
            // Only a record for tuning cues.txt.
        }
    }
}

[HarmonyPatch(typeof(VenueController), nameof(VenueController.GameplayUpdate))]
internal static class VenueUpdatePatch
{
    private static void Postfix(VenueController __instance)
    {
        StageTourLink.Venue = __instance;
        StageTourLink.LastVenueUpdate = Time.unscaledTime;
    }
}

[HarmonyPatch(typeof(VenueController), nameof(VenueController.GameplayUninitialize))]
internal static class VenueEndPatch
{
    private static void Postfix() => StageTourLink.Venue = null;
}

[HarmonyPatch(typeof(SmokeMachine), "TriggerSpecialEffect")]
internal static class SmokePatch
{
    private static void Postfix() => Interlocked.Increment(ref StageTourLink.PendingSmoke);
}

[HarmonyPatch(typeof(Laser), "TriggerSpecialEffect")]
internal static class LaserPatch
{
    private static void Postfix() => Interlocked.Increment(ref StageTourLink.PendingLasers);
}

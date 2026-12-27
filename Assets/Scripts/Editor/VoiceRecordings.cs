using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// The game plays copies of Marnix's voice recordings: without silence at both ends, without rumble, and all equally loud.
// The recordings are in Assets/Audio/VoiceActing/Marnix and are only read; the copies are in Assets/Audio/Voice.
// When a recording is replaced under the same name, its copy is made again by itself. Trailhead > Update Voice Recordings
// does it for all of them. A new recording that the game has to play needs a line in the list below.
public class VoiceRecordings : AssetPostprocessor
{
    private const string From = "Assets/Audio/VoiceActing/Marnix/", To = "Assets/Audio/Voice/";

    private class Copy
    {
        public string recording, name;
        public double loudness; // dB
        // For recordings of which only a part is used, in seconds. 'whole' is how long the recording was then, because the part
        // is in another place in a new one.
        public double start, end, whole;
        public bool needsPart; // it can't be used as a whole
    }

    private static readonly Copy[] Copies =
    {
        new Copy { recording = "MainStoryLines/ATrailCalledHIXZTrail", name = "ATrailCalledHIXZTrail", loudness = -19 },
        new Copy { recording = "MainStoryLines/AlrightLetsHikeThisTrail", name = "AlrightLetsHikeThisTrail", loudness = -19 },
        new Copy { recording = "WittyLines/IDontThinkThat'sWhereTheHikingTrailWouldBeV1", name = "NotWhereTheTrailWouldBe 1", loudness = -19 },
        new Copy { recording = "WittyLines/IDontThinkThat'sWhereTheHikingTrailWouldBeV2", name = "NotWhereTheTrailWouldBe 2", loudness = -19 },
        new Copy { recording = "WittyLines/IShouldReallyGrabMyGearFirstV1", name = "GrabMyGearFirst 1", loudness = -19 },
        new Copy { recording = "WittyLines/IShouldGrabMyGearFirstV2", name = "GrabMyGearFirst 2", loudness = -19 },
        new Copy { recording = "Sounds/SimpleJawnV1", name = "Yawn 1", loudness = -21 },
        new Copy { recording = "Sounds/SimpleJawnV2", name = "Yawn 2", loudness = -21 },
        new Copy { recording = "Sounds/HardBreathInAndOut", name = "Breath In 1", loudness = -24, start = 0.06, end = 1.04, whole = 2.29, needsPart = true },
        new Copy { recording = "Sounds/HardBreathInAndOut", name = "Breath Out 1", loudness = -23, start = 1.08, end = 2.29, whole = 2.29, needsPart = true },
        new Copy { recording = "Sounds/JumpV1", name = "Jump 1", loudness = -19, end = 0.5, whole = 0.88 },
        new Copy { recording = "Sounds/JumpV2", name = "Jump 2", loudness = -19 },
        new Copy { recording = "Sounds/JumpV3", name = "Jump 3", loudness = -19, end = 0.5, whole = 0.57 },
        new Copy { recording = "Sounds/JumpV4", name = "Jump 4", loudness = -19 },
        new Copy { recording = "Sounds/JumpV5", name = "Jump 5", loudness = -19 },
    };

    private static readonly HashSet<string> waiting = new HashSet<string>();

    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        bool any = false;
        foreach (string path in imported)
        {
            if (path.StartsWith(From) && Copies.Any(copy => PathOf(copy) == path)) any |= waiting.Add(path);
        }
        if (any) UpdateWaiting();
    }

    private static void UpdateWaiting()
    {
        // A recording that comes in while playing is changed when the game stops.
        EditorApplication.playModeStateChanged -= AfterPlaying;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged += AfterPlaying;
            return;
        }
        string[] changed = Copies.Where(copy => waiting.Contains(PathOf(copy)) && Make(copy)).Select(copy => copy.name).ToArray();
        waiting.Clear();
        if (changed.Length > 0) Debug.Log("New voice recording in the game: " + string.Join(", ", changed));
    }

    private static void AfterPlaying(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredEditMode) UpdateWaiting();
    }

    [MenuItem("Trailhead/Update Voice Recordings")]
    private static void UpdateAll()
    {
        AssetDatabase.Refresh();
        string[] changed = Copies.Where(Make).Select(copy => copy.name).ToArray();
        Debug.Log(changed.Length == 0 ? "The game already has all the newest voice recordings." : "New voice recordings in the game: " + string.Join(", ", changed));
    }

    private static string PathOf(Copy copy) => From + copy.recording + ".wav";

    // Returns whether the copy changed. The file is replaced and its .meta stays, so everything that plays it keeps it.
    private static bool Make(Copy copy)
    {
        string path = To + copy.name + ".wav";
        if (!File.Exists(PathOf(copy)))
        {
            Debug.LogWarning($"The recording {PathOf(copy)} is gone, so {copy.name} stays as it was.");
            return false;
        }
        try
        {
            double[] sound = Read(PathOf(copy), out int rate);
            if (copy.whole > 0.0)
            {
                bool same = Math.Abs((double)sound.Length / rate - copy.whole) < 0.02;
                if (!same && copy.needsPart)
                {
                    Debug.LogWarning($"{PathOf(copy)} is new, and the game uses only a part of it for {copy.name}. Set that part in VoiceRecordings.cs.");
                    return false;
                }
                if (same) sound = Part(sound, (int)(copy.start * rate), (int)(copy.end * rate));
            }
            byte[] made = Level(sound, rate, copy.loudness);
            if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(made)) return false;
            File.WriteAllBytes(path, made);
        }
        catch (Exception problem) when (problem is IOException || problem is InvalidDataException)
        {
            Debug.LogWarning($"{PathOf(copy)} can't be read, so {copy.name} stays as it was. {problem.Message}");
            return false;
        }
        AssetDatabase.ImportAsset(path);
        return true;
    }

    private static byte[] Level(double[] sound, int rate, double loudness)
    {
        // Rumble below 75 Hz.
        double keep = Math.Exp(-2.0 * Math.PI * 75.0 / rate), before = 0.0, now = 0.0;
        for (int i = 0; i < sound.Length; i++)
        {
            now = keep * (now + sound[i] - before);
            before = sound[i];
            sound[i] = now;
        }

        int window = rate / 100;
        List<double> loud = Loudness(sound, window);
        if (loud.Count == 0 || loud.Max() < 0.001) throw new InvalidDataException("It is silent.");
        double silent = loud.Max() * 0.012;
        int first = loud.FindIndex(v => v > silent), last = loud.FindLastIndex(v => v > silent);
        sound = Part(sound, first * window - window * 2, (last + 1) * window + window * 4);

        loud = Loudness(sound, window);
        double most = loud.Max();
        double gain = Math.Pow(10.0, loudness / 20.0) / Math.Sqrt(loud.Where(v => v > most * 0.1).Average(v => v * v));
        int fadeIn = (int)(0.008 * rate), fadeOut = (int)(0.045 * rate);

        MemoryStream file = new MemoryStream();
        BinaryWriter writer = new BinaryWriter(file);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + sound.Length * 2);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(sound.Length * 2);
        for (int i = 0; i < sound.Length; i++)
        {
            double value = sound[i] * gain;
            // Soft instead of cracking when it is very loud for a moment.
            if (Math.Abs(value) > 0.7) value = Math.Sign(value) * (0.7 + 0.25 * Math.Tanh((Math.Abs(value) - 0.7) / 0.25));
            value *= Math.Min(1.0, Math.Min((double)i / fadeIn, (double)(sound.Length - 1 - i) / fadeOut));
            writer.Write((short)(32767.0 * value));
        }
        return file.ToArray();
    }

    private static List<double> Loudness(double[] sound, int window)
    {
        List<double> loud = new List<double>();
        for (int i = 0; i < sound.Length - window; i += window)
        {
            double sum = 0.0;
            for (int j = i; j < i + window; j++) sum += sound[j] * sound[j];
            loud.Add(Math.Sqrt(sum / window));
        }
        return loud;
    }

    private static double[] Part(double[] sound, int start, int end)
    {
        start = Math.Max(start, 0);
        return sound.Skip(start).Take(Math.Min(end, sound.Length) - start).ToArray();
    }

    // A wav file, with more channels made into one.
    private static double[] Read(string path, out int rate)
    {
        byte[] file = File.ReadAllBytes(path);
        int kind = 0, channels = 0, bits = 0, start = 0, length = 0;
        rate = 0;
        for (long at = 12; at + 8 <= file.Length;)
        {
            int here = (int)at;
            string name = Encoding.ASCII.GetString(file, here, 4);
            long size = BitConverter.ToUInt32(file, here + 4);
            if (name == "fmt " && here + 24 <= file.Length)
            {
                kind = BitConverter.ToUInt16(file, here + 8);
                channels = BitConverter.ToUInt16(file, here + 10);
                rate = BitConverter.ToInt32(file, here + 12);
                bits = BitConverter.ToUInt16(file, here + 22);
                if (kind == 0xFFFE && here + 34 <= file.Length) kind = BitConverter.ToUInt16(file, here + 32); // the real kind is further on
            }
            if (name == "data")
            {
                start = here + 8;
                length = (int)Math.Min(size, file.Length - start);
            }
            at += 8 + size + (size & 1);
        }
        bool known = kind == 1 && (bits == 16 || bits == 24 || bits == 32) || kind == 3 && bits == 32;
        if (!known || channels == 0 || rate < 8000 || length == 0) throw new InvalidDataException("It is not a normal wav file.");

        int bytes = bits / 8;
        double[] sound = new double[length / (bytes * channels)];
        for (int i = 0; i < sound.Length; i++)
        {
            double sum = 0.0;
            for (int c = 0; c < channels; c++)
            {
                int at = start + (i * channels + c) * bytes;
                sum += bits == 16 ? BitConverter.ToInt16(file, at) / 32768.0
                    : bits == 24 ? ((file[at] << 8 | file[at + 1] << 16 | file[at + 2] << 24) >> 8) / 8388608.0
                    : kind == 3 ? BitConverter.ToSingle(file, at)
                    : BitConverter.ToInt32(file, at) / 2147483648.0;
            }
            sound[i] = sum / channels;
        }
        return sound;
    }
}

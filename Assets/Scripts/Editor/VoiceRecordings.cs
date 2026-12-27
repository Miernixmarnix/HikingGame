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
//
// The friend in a hike together has Assets/Audio/VoiceActing/Elijah, with the same folders, and copies in Assets/Audio/Voice/Elijah.
// Those need no list: the name of a file tells which line of Assets/Resources/Second Voice it is, like RightBehindYou.wav.
// Lines without a recording stay text only.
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
        bool second = imported.Any(IsOfSecond);
        secondWaits |= second;
        if (any || second) UpdateWaiting();
    }

    // ---- The friend in a hike together ----

    private const string FromSecond = "Assets/Audio/VoiceActing/Elijah/", ToSecond = "Assets/Audio/Voice/Elijah/";
    private const double SecondLoudness = -19;
    private static bool secondWaits;

    // The folder Sounds waits until the game has a place for his yawns and breaths.
    private static bool IsOfSecond(string path) => path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) && (path.StartsWith(FromSecond + "MainStoryLines/") || path.StartsWith(FromSecond + "WittyLines/"));

    // Returns the names of the copies that changed.
    private static string[] UpdateSecond()
    {
        secondWaits = false;
        VoiceLines voice = AssetDatabase.LoadAssetAtPath<VoiceLines>("Assets/Resources/Second Voice.asset");
        if (voice == null || !Directory.Exists(FromSecond)) return new string[0];
        string[] files = Directory.GetFiles(FromSecond, "*.wav", SearchOption.AllDirectories).Select(path => path.Replace('\\', '/')).Where(IsOfSecond).OrderBy(path => path, StringComparer.Ordinal).ToArray();
        List<string> changed = new List<string>();
        HashSet<ThoughtBorder.Line> found = new HashSet<ThoughtBorder.Line>();
        foreach (string file in files)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            ThoughtBorder.Line line = LineFor(name, voice.All);
            if (line == null)
            {
                Debug.LogWarning($"Which line is {file}? Give it the words of a line in Second Voice as its name, like RightBehindYou.wav.");
                continue;
            }
            if (!found.Add(line))
            {
                Debug.Log($"{name} is another take of \"{line.text}\". The game uses the first one.");
                continue;
            }
            Directory.CreateDirectory(ToSecond);
            string copy = ToSecond + name + ".wav";
            if (MakeCopy(file, copy, name, (sound, rate) => sound, SecondLoudness)) changed.Add(name);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(copy);
            if (clip == null || line.voice == clip) continue;
            line.voice = clip;
            EditorUtility.SetDirty(voice);
        }
        AssetDatabase.SaveAssetIfDirty(voice);
        return changed.ToArray();
    }

    // The words of the name are the words of the line, give or take a few letters and a V2 at the end.
    internal static ThoughtBorder.Line LineFor(string name, ThoughtBorder.Line[] lines)
    {
        string said = Letters(System.Text.RegularExpressions.Regex.Replace(name, @"[\s_-]*[Vv]?\d+$", ""));
        if (said.Length < 4) return null;
        ThoughtBorder.Line best = null;
        double least = 0.34;
        foreach (ThoughtBorder.Line line in lines)
        {
            string whole = Letters(line.text);
            bool part = said.Length >= 8 && whole.Contains(said) || whole.Length >= 8 && said.Contains(whole);
            double off = said == whole ? -1.0 : part ? 0.0 : Difference(said, whole) / (double)Math.Max(said.Length, whole.Length);
            if (off >= least) continue;
            least = off;
            best = line;
        }
        return best;
    }

    private static string Letters(string text) => new string(text.Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray());

    // How many letters have to change to make one from the other.
    private static int Difference(string a, string b)
    {
        int[] row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int corner = row[0];
            row[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int above = row[j];
                row[j] = Math.Min(Math.Min(row[j], row[j - 1]) + 1, corner + (a[i - 1] == b[j - 1] ? 0 : 1));
                corner = above;
            }
        }
        return row[b.Length];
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
        if (secondWaits) changed = changed.Concat(UpdateSecond()).ToArray();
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
        string[] changed = Copies.Where(Make).Select(copy => copy.name).Concat(UpdateSecond()).ToArray();
        Debug.Log(changed.Length == 0 ? "The game already has all the newest voice recordings." : "New voice recordings in the game: " + string.Join(", ", changed));
    }

    private static string PathOf(Copy copy) => From + copy.recording + ".wav";

    // Returns whether the copy changed. The file is replaced and its .meta stays, so everything that plays it keeps it.
    private static bool Make(Copy copy)
    {
        return MakeCopy(PathOf(copy), To + copy.name + ".wav", copy.name, Used, copy.loudness);

        double[] Used(double[] sound, int rate)
        {
            if (copy.whole <= 0.0) return sound;
            bool same = Math.Abs((double)sound.Length / rate - copy.whole) < 0.02;
            if (!same && copy.needsPart)
            {
                Debug.LogWarning($"{PathOf(copy)} is new, and the game uses only a part of it for {copy.name}. Set that part in VoiceRecordings.cs.");
                return null;
            }
            return same ? Part(sound, (int)(copy.start * rate), (int)(copy.end * rate)) : sound;
        }
    }

    private static bool MakeCopy(string from, string path, string name, Func<double[], int, double[]> used, double loudness)
    {
        if (!File.Exists(from))
        {
            Debug.LogWarning($"The recording {from} is gone, so {name} stays as it was.");
            return false;
        }
        try
        {
            double[] sound = used(Read(from, out int rate), rate);
            if (sound == null) return false;
            byte[] made = Level(sound, rate, loudness);
            if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(made)) return false;
            File.WriteAllBytes(path, made);
        }
        catch (Exception problem) when (problem is IOException || problem is InvalidDataException)
        {
            Debug.LogWarning($"{from} can't be read, so {name} stays as it was. {problem.Message}");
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

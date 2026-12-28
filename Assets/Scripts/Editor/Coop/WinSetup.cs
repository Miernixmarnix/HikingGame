using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Paint = ArubaLayout.Paint;
using Random = System.Random;

// What the chat and the scene at the end of the climb need: the ledge, the sound of a message, how the song is loaded, and
// Assets/Resources/Hiking Together with all the settings. What was changed in there by hand stays.
public static class WinSetup
{
    private const string SettingsPath = "Assets/Resources/Hiking Together.asset", StagePath = "Assets/Prefabs/Story/Win Stage.prefab", MeshPath = "Assets/Models/Aruba/WinStage.asset";
    private const string SoundPath = "Assets/Audio/Menu/Chat Message.wav", SongPath = "Assets/Audio/Music/LatinCoffeeShopEnergetic.mp3";
    private const float CameraFar = 4.95f, CameraHigh = 1.1f, Apart = 1.02f; // meters

    public static void SetUpFiles()
    {
        AudioImporter song = (AudioImporter)AssetImporter.GetAtPath(SongPath);
        AudioImporterSampleSettings how = song.defaultSampleSettings;
        if (how.loadType != AudioClipLoadType.CompressedInMemory || how.preloadAudioData || !song.loadInBackground)
        {
            how.loadType = AudioClipLoadType.CompressedInMemory;
            how.preloadAudioData = false;
            song.defaultSampleSettings = how;
            song.loadInBackground = true;
            song.SaveAndReimport();
        }
        if (!File.Exists(SoundPath)) MakeSound();

        CoopSettings settings = AssetDatabase.LoadAssetAtPath<CoopSettings>(SettingsPath);
        if (settings == null) AssetDatabase.CreateAsset(settings = ScriptableObject.CreateInstance<CoopSettings>(), SettingsPath);
        if (settings.stage == null) settings.stage = AssetDatabase.LoadAssetAtPath<WinStage>(StagePath);
        if (settings.stage == null) settings.stage = BuildStage();
        if (settings.song == null) settings.song = AssetDatabase.LoadAssetAtPath<AudioClip>(SongPath);
        if (settings.chatSound == null) settings.chatSound = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundPath);
        if (settings.chatFont == null) settings.chatFont = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("Inter-Regular t:Font")[0]));
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
    }

    // Two soft low drops of water, half a tone of nothing more. Made here, so it has no license of somebody else.
    private static void MakeSound()
    {
        const int rate = 48000;
        const float length = 0.34f;
        short[] wave = new short[(int)(rate * length)];
        for (int i = 0; i < wave.Length; i++)
        {
            float t = i / (float)rate, sum = 0f;
            foreach ((float at, float tone, float loud) in new[] { (0f, 523.25f, 0.6f), (0.085f, 698.46f, 0.8f) })
            {
                float s = t - at;
                if (s < 0f) continue;
                sum += loud * Mathf.Min(s / 0.006f, 1f) * Mathf.Exp(-s * 19f) * (Mathf.Sin(s * tone * Mathf.PI * 2f) + 0.12f * Mathf.Sin(s * tone * Mathf.PI * 4f));
            }
            wave[i] = (short)(sum * Mathf.Clamp01((length - t) / 0.04f) * 0.6f * short.MaxValue);
        }
        using (BinaryWriter file = new BinaryWriter(File.Create(SoundPath)))
        {
            file.Write("RIFF".ToCharArray()); file.Write(36 + wave.Length * 2); file.Write("WAVEfmt ".ToCharArray()); file.Write(16);
            file.Write((short)1); file.Write((short)1); file.Write(rate); file.Write(rate * 2); file.Write((short)2); file.Write((short)16);
            file.Write("data".ToCharArray()); file.Write(wave.Length * 2);
            foreach (short one in wave) file.Write(one);
        }
        AssetDatabase.ImportAsset(SoundPath);
    }

    // Again from the start: what was changed by hand on the ledge, the camera or the lamps is gone.
    [MenuItem("Trailhead/Co-op/Build Win Stage")]
    private static void BuildAgain()
    {
        CoopSettings settings = AssetDatabase.LoadAssetAtPath<CoopSettings>(SettingsPath);
        settings.stage = BuildStage();
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
    }

    private static WinStage BuildStage()
    {
        Mesh mesh = Ledge().ToMesh("WinStage"), saved = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (saved == null) AssetDatabase.CreateAsset(saved = mesh, MeshPath);
        else
        {
            EditorUtility.CopySerialized(mesh, saved);
            UnityEngine.Object.DestroyImmediate(mesh);
        }

        WinStage stage = new GameObject("Win Stage").AddComponent<WinStage>();
        try
        {
            GameObject rocks = new GameObject("Ledge", typeof(MeshFilter), typeof(MeshRenderer));
            rocks.transform.SetParent(stage.transform, false);
            rocks.GetComponent<MeshFilter>().sharedMesh = saved;
            rocks.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_ArubaWorld.mat");

            Transform Spot(string name, Vector3 at, Quaternion turn)
            {
                Transform spot = new GameObject(name).transform;
                spot.SetParent(stage.transform, false);
                spot.SetLocalPositionAndRotation(at, turn);
                return spot;
            }
            Quaternion toCamera = Quaternion.Euler(0f, 180f, 0f);
            stage.view = Spot("View", new Vector3(0f, CameraHigh, -CameraFar), Quaternion.identity);
            stage.host = Spot("Host", new Vector3(-Apart, 0f, 0f), toCamera);
            stage.friend = Spot("Friend", new Vector3(Apart, 0f, 0f), toCamera);
            stage.alone = Spot("Alone", Vector3.zero, toCamera);

            // The sun is behind them. This is the light of the sky from the front, so a face isn't black.
            void Lamp(string name, Vector3 at, Color color, float strength, float range)
            {
                Light lamp = Spot(name, at, Quaternion.identity).gameObject.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.color = color;
                lamp.intensity = strength;
                lamp.range = range;
                lamp.shadows = LightShadows.None;
            }
            Lamp("Light Left", new Vector3(-2.6f, 2.6f, -3.6f), new Color(0.86f, 0.92f, 1f), 7f, 11f);
            Lamp("Light Right", new Vector3(2.6f, 2.6f, -3.6f), new Color(0.86f, 0.92f, 1f), 7f, 11f);
            Directory.CreateDirectory(Path.GetDirectoryName(StagePath));
            return PrefabUtility.SaveAsPrefabAsset(stage.gameObject, StagePath).GetComponent<WinStage>();
        }
        finally { UnityEngine.Object.DestroyImmediate(stage.gameObject); }
    }

    // A flat top where they dance, broken edges with nothing behind them, and a few boulders and a cactus at the sides.
    private static LowPoly Ledge()
    {
        Random random = new Random(20);
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        LowPoly shape = new LowPoly();
        const int wide = 17, deep = 7;
        const float left = -6.4f, right = 6.4f, front = -3f, back = 1.45f;
        Vector3[,] top = new Vector3[wide + 1, deep + 1];
        for (int x = 0; x <= wide; x++)
        {
            for (int z = 0; z <= deep; z++)
            {
                Vector3 at = new Vector3(Mathf.Lerp(left, right, x / (float)wide), 0f, Mathf.Lerp(front, back, z / (float)deep));
                at += new Vector3(R(-0.2f, 0.2f), 0f, R(-0.17f, 0.17f));
                bool dances = Mathf.Abs(at.x) < 2.5f && at.z > -1.3f && at.z < 1.1f;
                if (!dances) at.y = R(-0.07f, 0.05f);
                if (z == deep) at.z += R(-0.3f, 0.45f);
                if (z == deep) at.y = R(-0.14f, 0.0f);
                top[x, z] = at;
            }
        }
        Paint Ground() { double r = random.NextDouble(); return r < 0.4 ? Paint.RockLight : r < 0.8 ? Paint.SandLight : Paint.Rock; }
        Vector3 below = Vector3.down * 5f;
        for (int x = 0; x < wide; x++)
        {
            for (int z = 0; z < deep; z++)
            {
                shape.Facing(top[x, z], top[x + 1, z], top[x + 1, z + 1], below, Ground());
                shape.Facing(top[x, z], top[x + 1, z + 1], top[x, z + 1], below, Ground());
            }
            Vector3 a = top[x, deep], b = top[x + 1, deep], drop = new Vector3(0f, -1.6f, -0.3f);
            shape.Quad(a, b, b + drop, a + drop, below, Paint.Rock);
        }

        void Boulder(float x, float z, float size, float high) => shape.Blob(new Vector3(x, size * high * 0.28f, z), new Vector3(size * R(1.2f, 1.5f), size * high, size * R(1f, 1.3f)), 1, 0.12f, random, Paint.RockLight, Paint.Rock, Paint.RockDark);
        Boulder(-3.35f, 0.75f, 0.95f, 1f);
        Boulder(-2.75f, 0.95f, 0.42f, 0.9f);
        Boulder(-4.7f, 0.4f, 1.6f, 1.15f);
        Boulder(3.3f, 0.85f, 0.75f, 0.95f);
        Boulder(4.35f, 0.5f, 1.45f, 1.2f);
        Boulder(2.72f, 0.55f, 0.32f, 0.8f);
        Boulder(5.9f, 0.3f, 1.9f, 1.1f);
        Boulder(-6.2f, 0.2f, 1.9f, 1.2f);
        for (int i = 0; i < 16; i++)
        {
            float x = R(-4f, 4f), z = Mathf.Abs(x) < 2.3f ? R(1f, 1.35f) : R(-1.4f, 0.4f), size = R(0.06f, 0.15f);
            shape.Blob(new Vector3(x, size * 0.2f, z), new Vector3(size * 1.4f, size, size * 1.2f), 0, 0.15f, random, Paint.RockLight, Paint.Rock, Paint.RockDark);
        }

        void Cactus(float x, float z, float high, float thick)
        {
            Vector3 foot = new Vector3(x, -0.1f, z);
            Paint Green(int s) => s % 4 < 2 ? Paint.Cactus : s % 4 == 2 ? Paint.CactusLight : Paint.CactusDark;
            shape.Tube(new[] { foot, foot + Vector3.up * high * 0.5f, foot + new Vector3(0.02f, high, 0f) }, new[] { thick, thick * 1.08f, thick * 0.8f }, 10, Green, 0.24f, true);
        }
        Cactus(-3.05f, 1.15f, 1.55f, 0.1f);
        Cactus(-3.42f, 1.3f, 1.05f, 0.09f);
        Cactus(3.75f, 1.2f, 1.75f, 0.11f);
        return shape;
    }
}

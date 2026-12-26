using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The warm late-afternoon look of the day scene. Trailhead > Setup Day Mood adds it, together with
// the light shafts below this object, and Trailhead > Restore Old Day Look puts the old look back.
// It only lengthens the shadows while this scene is played, because every scene shares that setting.
// The rest of the look is in the Directional Light, DistantScenery and the Global Volume.
public class DayMood : MonoBehaviour
{
    [Tooltip("Meters from the camera up to which things cast a shadow. The low sun makes long ones.")]
    [Range(20f, 200f)] public float shadowDistance = 90f;

    [Tooltip("Meters from the camera up to which shadows are sharpest, so the player's own shadow is a clear person.")]
    [Range(2f, 20f)] public float sharpShadows = 4.5f;

    // How everything was before, for Restore Old Day Look.
    [HideInInspector] public Look oldLook;

    private UniversalRenderPipelineAsset pipeline;
    private float normalShadowDistance;
    private Vector3 normalSplit;
    private bool sharp;

    [Serializable]
    public class Look
    {
        public Quaternion sunRotation;
        public Color sunLight;
        public bool usesTemperature;
        public float temperature, sunIntensity, ambientIntensity;

        public Color fogColor, skyTop, skyHorizon, skySun, mountains;
        public float fogAmount, valleyFogAmount, horizonGlowHeight;

        public VolumeProfile profile;
    }

    private void OnEnable()
    {
        pipeline = UniversalRenderPipeline.asset;
        if (pipeline == null) return;
        normalShadowDistance = pipeline.shadowDistance;
        normalSplit = pipeline.cascade4Split;
        pipeline.shadowDistance = shadowDistance;
    }

    // Not in the start menu, which keeps its own look.
    private void Update()
    {
        if (sharp || pipeline == null || StartMenu.IsOpen) return;
        sharp = true;
        pipeline.cascade4Split = new Vector3(sharpShadows / shadowDistance, 0.2f, 0.5f);
    }

    private void OnDisable()
    {
        if (pipeline == null) return;
        pipeline.shadowDistance = normalShadowDistance;
        if (sharp) pipeline.cascade4Split = normalSplit;
        sharp = false;
    }
}

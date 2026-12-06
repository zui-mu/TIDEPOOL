using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SpiralBathhouseSteam : MonoBehaviour
{
    [Serializable]
    public struct Pocket
    {
        public Vector3 position;
        public Vector3 spread;
        public Vector2 size;
        public float rate;
        public float opacity;
    }

    [Serializable]
    public struct Shower
    {
        public Vector3 nozzle;
        public Vector3 landing;
        public float rate;
    }

    [SerializeField] private Transform heightSource;
    [SerializeField] private float lowerHeight;
    [SerializeField] private float upperHeight = 22.4f;
    [SerializeField] private Vector2 densityRange = new Vector2(.019f, .108f);
    [SerializeField] private Color lowerFog = new Color(.40f, .33f, .40f);
    [SerializeField] private Color upperFog = new Color(.61f, .48f, .58f);
    [SerializeField] private Material steamMaterial;
    [SerializeField] private Material showerMaterial;
    [SerializeField] private Pocket[] pockets = Array.Empty<Pocket>();
    [SerializeField] private Shower[] showers = Array.Empty<Shower>();

    private GameObject effects;
    private bool capturedFog;
    private bool previousFog;
    private FogMode previousMode;
    private Color previousColor;
    private float previousDensity;

    public void Configure(Transform player, float topHeight, Material steam, Material water,
        Pocket[] steamPockets, Shower[] runningShowers)
    {
        heightSource = player;
        upperHeight = topHeight;
        steamMaterial = steam;
        showerMaterial = water;
        pockets = steamPockets;
        showers = runningShowers;
    }

    private void Awake()
    {
        effects = SpiralBathhouseSteamEffects.Create(transform, steamMaterial, showerMaterial, pockets, showers);
    }

    private void OnEnable()
    {
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        if (effects && !effects.activeSelf)
        {
            effects.SetActive(true);
            foreach (var system in effects.GetComponentsInChildren<ParticleSystem>())
                system.Play(withChildren: false);
        }
        ApplyFog();
    }

    private void LateUpdate() => ApplyFog();

    private void OnActiveSceneChanged(Scene previous, Scene current)
    {
        if (current == gameObject.scene)
            ApplyFog();
    }

    private void ApplyFog()
    {
        if (!heightSource || SceneManager.GetActiveScene() != gameObject.scene)
            return;

        if (!capturedFog)
        {
            capturedFog = true;
            previousFog = RenderSettings.fog;
            previousMode = RenderSettings.fogMode;
            previousColor = RenderSettings.fogColor;
            previousDensity = RenderSettings.fogDensity;
        }

        float height = Mathf.InverseLerp(lowerHeight, upperHeight, heightSource.position.y);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = Mathf.Lerp(densityRange.x, densityRange.y, height);
        RenderSettings.fogColor = Color.Lerp(lowerFog, upperFog, height);
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        if (effects) effects.SetActive(false);
        if (capturedFog && SceneManager.GetActiveScene() == gameObject.scene)
        {
            RenderSettings.fog = previousFog;
            RenderSettings.fogMode = previousMode;
            RenderSettings.fogColor = previousColor;
            RenderSettings.fogDensity = previousDensity;
        }
        capturedFog = false;
    }
}

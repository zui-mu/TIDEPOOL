using System;
using UnityEngine;
using UnityEngine.SceneManagement;
//蒸汽、雾效与淋浴总控组件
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

    [SerializeField] private CharacterController playerBody;
    [SerializeField] private float lowerHeight;
    [SerializeField] private float upperHeight = 22.4f;
    [SerializeField] private Vector2 densityRange = new Vector2(.019f, .108f);
    [SerializeField] private Color lowerFog = new Color(.40f, .33f, .40f);
    [SerializeField] private Color upperFog = new Color(.61f, .48f, .58f);
    [SerializeField] private Material steamMaterial;
    [SerializeField] private Material showerMaterial;
    [SerializeField, Min(0f)] private float showerOpenDelay = .8f;
    [SerializeField] private Pocket[] pockets = Array.Empty<Pocket>();
    [SerializeField] private Shower[] showers = Array.Empty<Shower>();

    private GameObject effects;
    private SpiralBathhouseShowerFlow showerFlow;
    private bool capturedFog;
    private bool previousFog;
    private FogMode previousMode;
    private Color previousColor;
    private float previousDensity;

    public bool IsPlayerUnderWater => isActiveAndEnabled && playerBody && playerBody.enabled &&
        SceneManager.GetActiveScene() == gameObject.scene && showerFlow != null && showerFlow.IsWetting(playerBody.bounds);

    public void Configure(CharacterController player, float topHeight, Material steam, Material water,
        Pocket[] steamPockets, Shower[] runningShowers)
    {
        playerBody = player;
        upperHeight = topHeight;
        steamMaterial = steam;
        showerMaterial = water;
        pockets = steamPockets;
        showers = runningShowers;
    }

    private void Awake()
    {
        effects = SpiralBathhouseSteamEffects.CreatePockets(transform, steamMaterial, pockets);
        SpiralBathhouseSteamEffects.CreateCeilingCloud(effects.transform, steamMaterial, transform.position, upperHeight);
        Transform geometry = null;
        foreach (var root in gameObject.scene.GetRootGameObjects())
            if (root.name == "Spiral Bathhouse Geometry") { geometry = root.transform; break; }
        var treads = geometry ? geometry.Find("Spiral Stair Walk Surface").GetComponent<MeshCollider>() : null;
        var tiles = geometry ? geometry.Find("Spiral Stair Treads").GetComponent<Renderer>() : null;
        showerFlow = new SpiralBathhouseShowerFlow(transform, showerMaterial, showers, showerOpenDelay, treads, tiles);
    }

    private void OnEnable()
    {
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        SetEffectsVisible(SceneManager.GetActiveScene() == gameObject.scene);
        ApplyFog();
    }

    private void LateUpdate()
    {
        if (!playerBody || SceneManager.GetActiveScene() != gameObject.scene)
            return;
        ApplyFog();
        Bounds bounds = playerBody.bounds;
        showerFlow.Update(playerBody.enabled ? bounds.center - Vector3.up * bounds.extents.y : (Vector3?)null);
    }

    private void OnActiveSceneChanged(Scene previous, Scene current)
    {
        SetEffectsVisible(current == gameObject.scene);
        if (current == gameObject.scene) ApplyFog();
    }

    private void SetEffectsVisible(bool visible)
    {
        showerFlow?.SetVisible(visible);
        if (!effects || effects.activeSelf == visible) return;
        effects.SetActive(visible);
        if (visible)
            foreach (var system in effects.GetComponentsInChildren<ParticleSystem>())
                system.Play(withChildren: false);
    }

    private void ApplyFog()
    {
        if (!playerBody || SceneManager.GetActiveScene() != gameObject.scene)
            return;

        if (!capturedFog)
        {
            capturedFog = true;
            previousFog = RenderSettings.fog;
            previousMode = RenderSettings.fogMode;
            previousColor = RenderSettings.fogColor;
            previousDensity = RenderSettings.fogDensity;
        }

        float height = Mathf.InverseLerp(lowerHeight, upperHeight, playerBody.transform.position.y);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = Mathf.Lerp(densityRange.x, densityRange.y, height);
        RenderSettings.fogColor = Color.Lerp(lowerFog, upperFog, height);
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        SetEffectsVisible(false);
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

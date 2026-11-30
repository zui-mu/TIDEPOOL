using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace TidePool.MainMenu
{
    public sealed class MainMenuIntro : MonoBehaviour
    {
        private const string PoolPath = "Assets/_Game/Scenes/PoolHall_ArmLab_01.unity";
        [SerializeField] private MainMenuController controller;
        [SerializeField] private Camera fallbackCamera;
        [SerializeField] private GameObject fallbackBackground;
        [SerializeField] private GameObject fallbackRig;
        [SerializeField] private RectTransform form;
        [SerializeField] private RawImage wordmark;
        [SerializeField] private float openingHeight = .9f;
        [SerializeField] private float duration = 3.6f;
        private PoolOpeningSession pool;
        private Scene menu;
        private Pose openingCamera;
        private Transform steelFrame;
        private Transform wordmarkAnchor;
        private Light consoleLight;
        private CanvasGroup formGroup, titleGroup;
        private Material[] frameMaterials;
        private float gameplayFov;
        private bool loading, transitioning;
        public bool IsReady { get; private set; }

        public void Configure(MainMenuController controller, Camera camera, GameObject background, GameObject rig,
            RectTransform form, RawImage wordmark)
        {
            this.controller = controller;
            fallbackCamera = camera;
            fallbackBackground = background;
            fallbackRig = rig;
            this.form = form;
            this.wordmark = wordmark;
        }

        private void Start() => Retry();

        public void Retry()
        {
            if (loading || IsReady || transitioning) return;
            menu = gameObject.scene;
            int index = SceneUtility.GetBuildIndexByScenePath(PoolPath);
            if (index < 0)
            {
                controller.PresentationStatus("The pool hall is missing from the build.", true);
                return;
            }
            loading = true;
            controller.PresentationStatus("Opening the pool hall…", false);
            SceneManager.sceneLoaded += OnSceneLoaded;
            Scene existing = SceneManager.GetSceneByPath(PoolPath);
            if (existing.isLoaded)
                OnSceneLoaded(existing, LoadSceneMode.Additive);
            else if (!TryLoadPool(index))
            {
                loading = false;
                SceneManager.sceneLoaded -= OnSceneLoaded;
                controller.PresentationStatus("Could not open the pool hall. Try again.", true);
            }
        }

        private static bool TryLoadPool(int index)
        {
            try
            {
                return SceneManager.LoadSceneAsync(index, LoadSceneMode.Additive) != null;
            }
            catch (Exception error) when (error is ArgumentException || error is InvalidOperationException)
            {
                Debug.LogWarning("TidePool could not queue the pool scene: " + error.Message);
                return false;
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != PoolPath) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            pool = PoolOpeningSession.Open(scene, openingHeight);
            if (!pool)
            {
                StartCoroutine(UnloadFailedPool(scene));
                return;
            }

            openingCamera = FrameOpening(pool.FramedWrist.position);
            SceneManager.SetActiveScene(scene);
            gameplayFov = pool.View.fieldOfView;
            pool.View.fieldOfView = OpeningFov();
            pool.View.transform.SetPositionAndRotation(openingCamera.position, openingCamera.rotation);
            fallbackCamera.gameObject.SetActive(false);
            fallbackBackground.SetActive(false);
            PrepareConsole();
            PrepareTitle();
            StartCoroutine(WaitForView());
        }

        private IEnumerator WaitForView()
        {
            yield return null;
            loading = false;
            IsReady = true;
            controller.PresentationStatus("", false);
        }

        private IEnumerator UnloadFailedPool(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects()) root.SetActive(false);
            yield return SceneManager.UnloadSceneAsync(scene);
            loading = false;
            controller.PresentationStatus("Could not prepare the pool hall. Try again.", true);
        }
        private void LateUpdate()
        {
            if (IsReady && !transitioning && pool) pool.View.fieldOfView = OpeningFov();
        }

        private float OpeningFov()
        {
            const float wideAspect = 16f / 9f;
            const float verticalFov = 62f;
            float aspectScale = Mathf.Max(1f, wideAspect / pool.View.aspect);
            return 2f * Mathf.Atan(Mathf.Tan(verticalFov * .5f * Mathf.Deg2Rad) * aspectScale) * Mathf.Rad2Deg;
        }

        internal bool TryBegin()
        {
            if (!IsReady || transitioning || !pool) return false;
            transitioning = true;
            StartCoroutine(PlayOpening());
            return true;
        }

        private Pose FrameOpening(Vector3 wrist)
        {
            var position = new Vector3(wrist.x - 3.3f, Mathf.Max(openingHeight + 2.8f, wrist.y - 2.4f), wrist.z - 8.5f);
            var look = wrist + new Vector3(-5.55f, -2.5f, 3.55f);
            return new Pose(position, Quaternion.LookRotation(look - position, Vector3.up));
        }

        private void PrepareConsole()
        {
            steelFrame = new GameObject("Opening steel console").transform;
            SceneManager.MoveGameObjectToScene(steelFrame.gameObject, menu);
            Vector3 center = pool.FramedWrist.position + new Vector3(.12f, -2.7f, 3.72f);
            steelFrame.SetPositionAndRotation(center, Quaternion.LookRotation(center - openingCamera.position, Vector3.up));
            steelFrame.localScale = Vector3.one * 1.01f;
            var outer = fallbackRig.transform.Find("Brushed steel frame");
            var inset = fallbackRig.transform.Find("Deep teal inset");
            PlaceFramePart(outer, .1f);
            PlaceFramePart(inset, -.027f);
            fallbackRig.SetActive(false);
            frameMaterials = new[]
            {
                LightSteel(outer, new Color(.065f, .082f, .095f)),
                LightSteel(inset, new Color(.019f, .045f, .054f))
            };

            var key = consoleLight = new GameObject("Opening console light", typeof(Light)).GetComponent<Light>();
            key.transform.SetParent(steelFrame, false);
            key.transform.localPosition = new Vector3(-1.6f, 2.9f, -2.3f);
            key.transform.localRotation = Quaternion.LookRotation(-key.transform.localPosition);
            key.type = LightType.Spot;
            key.range = 8f;
            key.spotAngle = 75f;
            key.color = new Color(.7f, .86f, 1f);
            key.intensity = 8f;

            var surface = CreateWorldCanvas("Steel console controls", steelFrame, new Vector2(428, 458), .01f);
            surface.transform.localPosition = new Vector3(0f, 0f, -.115f);
            form.SetParent(surface.transform, false);
            form.anchoredPosition = new Vector2(50f, -76f);
            formGroup = surface.gameObject.AddComponent<CanvasGroup>();
        }

        private static Material LightSteel(Transform part, Color emission)
        {
            Material material = part.GetComponent<MeshRenderer>().material;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            return material;
        }

        private void PlaceFramePart(Transform part, float depth)
        {
            if (!part) return;
            part.SetParent(steelFrame, false);
            part.SetLocalPositionAndRotation(new Vector3(0f, 0f, depth), Quaternion.identity);
        }

        private void PrepareTitle()
        {
            var floatRoot = wordmarkAnchor = new GameObject("Waterline wordmark").transform;
            SceneManager.MoveGameObjectToScene(floatRoot.gameObject, menu);
            floatRoot.position = openingCamera.position + openingCamera.rotation * new Vector3(-2.9f, 0f, 7.5f);
            var floating = floatRoot.gameObject.AddComponent<FloatingMenuTitle>();
            floating.Water = pool.Water;
            floating.View = pool.View;
            floating.Wordmark = wordmark.rectTransform;
            floating.FacingYaw = openingCamera.rotation.eulerAngles.y;
            var seepage = pool.Water.seepage;
            if (seepage) floating.Volume = seepage.water;
            wordmark.rectTransform.anchorMin = wordmark.rectTransform.anchorMax = wordmark.rectTransform.pivot = new Vector2(.5f, .5f);
            titleGroup = wordmark.gameObject.AddComponent<CanvasGroup>();
        }

        private Canvas CreateWorldCanvas(string elementName, Transform parent, Vector2 size, float scale)
        {
            var canvasRoot = new GameObject(elementName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasRoot.transform.SetParent(parent, false);
            var rect = (RectTransform)canvasRoot.transform;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one * scale;
            var canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = pool.View;
            canvasRoot.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2;
            return canvas;
        }

        private IEnumerator PlayOpening()
        {
            formGroup.blocksRaycasts = false;
            formGroup.interactable = false;
            titleGroup.blocksRaycasts = false;
            if (UnityEngine.EventSystems.EventSystem.current)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            MakeFrameTranslucent();
            float startingFov = pool.View.fieldOfView;
            float keyIntensity = consoleLight.intensity;
            float elapsed = 0f;
            bool emitted = false;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float drain = Ease(elapsed, .12f, 2.7f);
                pool.Water.UpdateOpening(Mathf.Lerp(openingHeight, pool.Water.poolHeight, drain),
                    Mathf.Lerp(PoolOpeningSession.InitialIntensity, 0f, drain));
                float fade = 1f - Ease(elapsed, .4f, 1.55f);
                formGroup.alpha = titleGroup.alpha = fade;
                consoleLight.intensity = keyIntensity * fade;
                foreach (Material material in frameMaterials)
                {
                    Color color = material.color;
                    color.a = fade;
                    material.color = color;
                }
                if (!emitted && elapsed > .42f)
                {
                    EmitDrops(steelFrame, new Vector2(2.05f, 2.17f), 96);
                    EmitDrops(wordmarkAnchor, new Vector2(2.41f, .7f), 74);
                    emitted = true;
                }
                pool.MoveHand(Ease(elapsed, .16f, 1.28f), Ease(elapsed, 1.1f, 3.25f));
                float cameraProgress = Ease(elapsed, 1.12f, duration);
                pool.MoveCamera(openingCamera, cameraProgress);
                pool.View.fieldOfView = Mathf.Lerp(startingFov, gameplayFov, cameraProgress);
                yield return null;
            }
            pool.HandOff(menu);
        }

        private void MakeFrameTranslucent()
        {
            foreach (Material material in frameMaterials)
            {
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetFloat("_Surface", 1);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetShaderPassEnabled("ShadowCaster", false);
            }
        }

        private void EmitDrops(Transform bounds, Vector2 halfSize, int count)
        {
            var seepage = pool.Water.seepage;
            if (!seepage || !seepage.dropletsMaterial) return;
            var root = new GameObject("Steel and letter water droplets");
            SceneManager.MoveGameObjectToScene(root, menu);
            var particles = root.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.maxParticles = count;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.4f, 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(.022f, .062f);
            main.startSpeed = 0f;
            main.gravityModifier = .55f;
            var emission = particles.emission;
            emission.enabled = false;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = seepage.dropletsMaterial;
            particles.Play();
            for (int i = 0; i < count; i++)
            {
                float x = Random.Range(-halfSize.x, halfSize.x);
                float y = Random.Range(-halfSize.y, halfSize.y);
                if (i % 2 == 0) x = Mathf.Sign(x) * halfSize.x; else y = Mathf.Sign(y) * halfSize.y;
                var drop = new ParticleSystem.EmitParams
                {
                    position = bounds.TransformPoint(new Vector3(x, y, 0f)),
                    velocity = new Vector3(Random.Range(-.24f, .24f), -Random.Range(.15f, .48f), -.12f),
                    startColor = new Color(.61f, .83f, .94f, .85f)
                };
                particles.Emit(drop, 1);
            }
        }

        private static float Ease(float value, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (frameMaterials != null)
                foreach (Material material in frameMaterials) Destroy(material);
        }
    }
}

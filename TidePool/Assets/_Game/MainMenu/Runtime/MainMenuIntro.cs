using System;
using System.Collections;
using TidePool.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Random = UnityEngine.Random;

//主菜单泳池预载、开场演出与关卡交接
namespace TidePool.MainMenu
{
    public sealed class MainMenuIntro : MonoBehaviour
    {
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

        //绑定主菜单控制器、备用布景与界面控件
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

        //主菜单启动时预载第一关泳池
        private void Start() => Retry();

        //检查泳池是否已载入，必要时追加加载并显示状态或重试提示
        public void Retry()
        {
            if (loading || IsReady || transitioning) return;
            menu = gameObject.scene;
            int index = SceneUtility.GetBuildIndexByScenePath(GameScenes.Pool);
            if (index < 0)
            {
                controller.PresentationStatus("The pool hall is missing from the build.", true);
                return;
            }
            loading = true;
            controller.PresentationStatus("Opening the pool hall…", false);
            SceneManager.sceneLoaded += OnSceneLoaded;
            Scene existing = SceneManager.GetSceneByPath(GameScenes.Pool);
            if (existing.isLoaded)
                OnSceneLoaded(existing, LoadSceneMode.Additive);
            else if (!TryLoadPool(index))
            {
                loading = false;
                SceneManager.sceneLoaded -= OnSceneLoaded;
                controller.PresentationStatus("Could not open the pool hall. Try again.", true);
            }
        }

        //以追加方式异步载入泳池，保留主菜单场景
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

        //接管泳池的相机和开场水位，替换备用布景
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != GameScenes.Pool) return;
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

        //等一帧让界面就位，再标记开场已准备好
        private IEnumerator WaitForView()
        {
            yield return null;
            loading = false;
            IsReady = true;
            controller.PresentationStatus("", false);
        }

        //准备失败时卸载泳池，允许用户重试
        private IEnumerator UnloadFailedPool(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects()) root.SetActive(false);
            yield return SceneManager.UnloadSceneAsync(scene);
            loading = false;
            controller.PresentationStatus("Could not prepare the pool hall. Try again.", true);
        }
        //等待登录时按当前窗口比例更新开场视野
        private void LateUpdate()
        {
            if (IsReady && !transitioning && pool) pool.View.fieldOfView = OpeningFov();
        }

        //以 16:9 为基准，窄窗口时增大垂直视野以保留横向构图
        private float OpeningFov()
        {
            const float wideAspect = 16f / 9f;
            const float verticalFov = 52f;
            float aspectScale = Mathf.Max(1f, wideAspect / pool.View.aspect);
            return 2f * Mathf.Atan(Mathf.Tan(verticalFov * .5f * Mathf.Deg2Rad) * aspectScale) * Mathf.Rad2Deg;
        }

        //登录成功后启动开场转场，防止重复触发
        internal bool TryBegin()
        {
            if (!IsReady || transitioning || !pool) return false;
            transitioning = true;
            StartCoroutine(PlayOpening());
            return true;
        }

        //按巨手腕部的水平位置和开场水位确定镜头
        private Pose FrameOpening(Vector3 wrist)
        {
            var position = new Vector3(wrist.x - 2.6f, openingHeight + 1.75f, wrist.z - 5.25f);
            return new Pose(position, Quaternion.Euler(-10f, -7f, 0f));
        }

        //在巨手前搭建钢框控制台，并将登录表单挂到上面
        private void PrepareConsole()
        {
            steelFrame = new GameObject("Opening steel console").transform;
            SceneManager.MoveGameObjectToScene(steelFrame.gameObject, menu);
            Vector3 center = pool.FramedWrist.position + new Vector3(.12f, -2.7f, 3.72f);
            steelFrame.SetPositionAndRotation(center, Quaternion.Euler(0f, 12f, 0f));
            steelFrame.localScale = Vector3.one * 1.01f;
            var outer = fallbackRig.transform.Find("Brushed steel frame");
            var inset = fallbackRig.transform.Find("Deep teal inset");
            PlaceFramePart(outer, .1f);
            PlaceFramePart(inset, -.027f);
            fallbackRig.SetActive(false);
            frameMaterials = new[]
            {
                LightSteel(outer, new Color(.092f, .112f, .124f)),
                LightSteel(inset, new Color(.024f, .052f, .061f))
            };

            //给钢框和表单添加独立的开场聚光灯
            var key = consoleLight = new GameObject("Opening console light", typeof(Light)).GetComponent<Light>();
            key.transform.SetParent(steelFrame, false);
            key.transform.localPosition = new Vector3(-1.8f, 3.4f, -3.2f);
            key.transform.localRotation = Quaternion.LookRotation(-key.transform.localPosition);
            key.type = LightType.Spot;
            key.range = 8f;
            key.spotAngle = 82f;
            key.color = new Color(.7f, .86f, 1f);
            key.intensity = 11f;

            var surface = CreateWorldCanvas("Steel console controls", steelFrame, new Vector2(428, 458), .01f);
            surface.transform.localPosition = new Vector3(0f, 0f, -.115f);
            form.SetParent(surface.transform, false);
            form.anchoredPosition = new Vector2(50f, -76f);
            formGroup = surface.gameObject.AddComponent<CanvasGroup>();
        }

        //给钢框部件设置自发光材质
        private static Material LightSteel(Transform part, Color emission)
        {
            Material material = part.GetComponent<MeshRenderer>().material;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            return material;
        }

        //把备用布景的板件挂到新钢框上，并设置前后深度
        private void PlaceFramePart(Transform part, float depth)
        {
            if (!part) return;
            part.SetParent(steelFrame, false);
            part.SetLocalPositionAndRotation(new Vector3(0f, 0f, depth), Quaternion.identity);
        }

        //在水面上方创建字标锚点，将浮动效果同步给 UI 字标
        private void PrepareTitle()
        {
            var floatRoot = wordmarkAnchor = new GameObject("Waterline wordmark").transform;
            SceneManager.MoveGameObjectToScene(floatRoot.gameObject, menu);
            floatRoot.position = openingCamera.position + openingCamera.rotation * new Vector3(-2.32f, 0f, 6.6f);
            var floating = floatRoot.gameObject.AddComponent<FloatingMenuTitle>();
            floating.Water = pool.Water;
            floating.View = pool.View;
            floating.Wordmark = wordmark.rectTransform;
            floating.FacingYaw = openingCamera.rotation.eulerAngles.y;
            var seepage = pool.Water.seepage;
            if (seepage) floating.Volume = seepage.water;
            wordmark.rectTransform.anchorMin = wordmark.rectTransform.anchorMax = wordmark.rectTransform.pivot = new Vector2(.5f, .5f);
            wordmark.rectTransform.sizeDelta = new Vector2(928f, 310f);
            // The course menu's separate Exit link must fade with the title too.
            titleGroup = wordmark.transform.parent.gameObject.AddComponent<CanvasGroup>();
        }

        //创建控制台的世界空间画布，用泳池相机处理 UI 点击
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

        //关闭菜单输入，按同一时间轴推进退水、淡出和镜头交接
        private IEnumerator PlayOpening()
        {
            formGroup.blocksRaycasts = false;
            formGroup.interactable = false;
            titleGroup.blocksRaycasts = false;
            titleGroup.interactable = false;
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
                //让开场水位降到玩法水位，同时减弱开场水效
                float drain = Ease(elapsed, .12f, 2.7f);
                pool.Water.UpdateOpening(Mathf.Lerp(openingHeight, pool.Water.poolHeight, drain),
                    Mathf.Lerp(PoolOpeningSession.InitialIntensity, 0f, drain));
                if (!emitted && elapsed >= .18f)
                {
                    EmitDrops(steelFrame, new Vector2(2.05f, 2.17f), 96);
                    EmitDrops(wordmarkAnchor, new Vector2(3.3f, .93f), 74);
                    emitted = true;
                }
                // 镜头在 1.12 秒开始移动。在此之前关掉实体，避免透明材质的反光残留。
                if (steelFrame.gameObject.activeSelf)
                {
                    float fade = 1f - Ease(elapsed, .14f, .9f);
                    formGroup.alpha = titleGroup.alpha = fade;
                    consoleLight.intensity = keyIntensity * fade;
                    foreach (Material material in frameMaterials)
                    {
                        Color color = material.color;
                        color.a = fade;
                        material.color = color;
                    }
                    if (fade <= 0f)
                    {
                        steelFrame.gameObject.SetActive(false);
                        wordmarkAnchor.gameObject.SetActive(false);
                        titleGroup.gameObject.SetActive(false);
                    }
                }
                //推进巨手动作，将相机和视野过渡到玩法状态
                pool.MoveHand(Ease(elapsed, .16f, 1.28f), Ease(elapsed, 1.1f, 3.25f));
                float cameraProgress = Ease(elapsed, 1.12f, duration);
                pool.MoveCamera(openingCamera, cameraProgress);
                pool.View.fieldOfView = Mathf.Lerp(startingFov, gameplayFov, cameraProgress);
                yield return null;
            }
            //演出结束后把控制权交给泳池关卡
            pool.HandOff(menu);
        }

        //把钢框材质切到透明渲染，让淡出时的透明度生效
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

        //沿钢框或字标的矩形边缘一次性发射下落水滴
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

        //将指定时间段映射成从 0 到 1 的平滑进度
        private static float Ease(float value, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

        //销毁菜单时解除场景加载监听，并清理临时材质
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (frameMaterials != null)
                foreach (Material material in frameMaterials) Destroy(material);
        }
    }
}

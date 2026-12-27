using System;
using System.Collections.Generic;
using TidePool.Settings;
using UnityEngine;
using UnityEngine.UI;

//关卡的终幕
namespace TidePool.Bathhouse
{
    //不允许重复挂载、不允许被继承的终幕控制器
    [DisallowMultipleComponent]
    public sealed class BathhouseFinale : MonoBehaviour
    {
        private const float CloseSeconds = .43f;
        private const float ClosedSeconds = .24f;
        private const float OpenSeconds = .88f;
        private const float TitleDelay = 3.1f;
        private const float PromptBeat = .36f;
        private const float PromptDuration = 5.5f;
        private const float LandingFieldOfView = 78f;
        private const string PendantPrefix = "WallEye pendant ";
        [SerializeField] private PoolLetterPickup letter;
        [SerializeField] private PlayerMovement player;
        [SerializeField] private CharacterController body;
        [SerializeField] private CameraFollow cameraFollow;
        [SerializeField] private BathhouseWaterJet water;
        [SerializeField] private MeshCollider landing;
        [SerializeField] private MeshCollider floor;
        [SerializeField] private float extensionRadius;
        [SerializeField] private Text counter;
        [SerializeField] private GameObject ending;

        //追踪玩家是不是从高处延伸平台边缘跳下去的
        private bool leftPlatform;
        private bool wasOnExtension;
        private int lastHits = -1;
        public bool HasEnded { get; private set; }

        private BathhouseCeilingTears tearRain;
        private BathhouseFinaleCameraTrigger cameraTrigger;
        private Vector3 cloud;
        private Vector3 landingViewpoint;
        private readonly List<(Transform globe, SpiralEyeGaze gaze, Quaternion rest)> finaleEyes = new();
        private RectTransform upperLid, lowerLid;
        private GameObject jumpPrompts;
        private Text[] jumpWords;
        private bool cameraTriggered;
        private float promptTime;
        private Text endTitle;
        private float endingTime;
        private int rainHits = -1;
        private bool lyingDown;
        private SettingsHost settings;

        private void Awake()
        {
            counter.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            //拿到高处平台的包围盒范围
            var platformBounds = landing.bounds;
            //在场景里自动安装一个相机区域触发器，一旦摄像机进入平台提示范围，就回调 OnCameraInPromptArea
            cameraTrigger = BathhouseFinaleCameraTrigger.Install(gameObject.scene, cameraFollow.transform, platformBounds, OnCameraInPromptArea);
            CreateJumpPrompts();
            cloud = floor.transform.position;
            cloud.y = landing.bounds.max.y + 2.14f;
            if (water.TearTemplate) tearRain = new BathhouseCeilingTears(floor.transform, cloud, water.TearTemplate);
            ending.GetComponent<Image>().enabled = false;
            endTitle = ending.GetComponentInChildren<Text>(true);
            var titleRect = endTitle.rectTransform;
            titleRect.anchorMin = new Vector2(0f, .10f);
            titleRect.anchorMax = new Vector2(1f, .23f);
            //创建上下两片黑色眼皮遮罩
            upperLid = CreateLid("Upper eyelid");
            lowerLid = CreateLid("Lower eyelid");
        }

        //搜罗全场景吊灯眼球
        private void Start()
        {
            settings = SettingsHost.FindInScene<SettingsHost>(gameObject.scene);
            Transform chandelier = null;
            //建一个临时字典 gazeByGlobe，遍历场景里所有顶层物体
            var gazeByGlobe = new Dictionary<Transform, SpiralEyeGaze>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name == "Eye Tear Chandelier") chandelier = root.transform;
                foreach (var gaze in root.GetComponentsInChildren<SpiralEyeGaze>())
                    if (gaze.Globe) gazeByGlobe[gaze.Globe] = gaze;
            }
            if (!chandelier) return;

            foreach (Transform globe in chandelier)
            {
                if (!globe.name.StartsWith(PendantPrefix, StringComparison.Ordinal) || !globe.TryGetComponent<MeshRenderer>(out _))
                    continue;
                gazeByGlobe.TryGetValue(globe, out var gaze);
                finaleEyes.Add((globe, gaze, globe.localRotation));
            }
        }

        //禁用时复位眼球
        private void OnDisable()
        {
            if (!cameraTriggered) return;

            foreach (var eye in finaleEyes)
            {
                if (eye.gaze) eye.gaze.EndFinaleLook();
                else if (eye.globe) eye.globe.localRotation = eye.rest;
            }
            if (jumpPrompts) jumpPrompts.SetActive(false);
        }

        //销毁动态资源
        private void OnDestroy()
        {
            if (cameraTrigger) Destroy(cameraTrigger.gameObject);
            tearRain?.Dispose();
        }

        //当摄像机撞进提示触发区时被调用
        private void OnCameraInPromptArea()
        {
            if (isActiveAndEnabled && !HasEnded && cameraFollow.isActiveAndEnabled &&
                letter.PickedUp && !letter.IsReading && !SettingsHost.BlocksGameplayInput)
                cameraTriggered = true;
        }

        public void Configure(PoolLetterPickup endingLetter, PlayerMovement movement, CameraFollow view,
            MeshCollider platform, MeshCollider shaftFloor, float radius, Text score, GameObject endScreen)
        {
            letter = endingLetter;
            player = movement;
            body = movement.GetComponent<CharacterController>();
            cameraFollow = view;
            water = movement.GetComponent<BathhouseWaterJet>();
            landing = platform;
            floor = shaftFloor;
            extensionRadius = radius;
            counter = score;
            ending = endScreen;
        }

        //放在 LateUpdate（普通 Update 之后）执行，是为了等角色移动、物理落脚点和常规眼球动画都算完之后，再做终幕覆盖和判定。
        private void LateUpdate()
        {
            //击中的眼球数变了，就立刻通知tearRain.SetRain调整泪雨密度。
            if (rainHits != water.TargetHits)
            {
                rainHits = water.TargetHits;
                tearRain?.SetRain(rainHits, HasEnded);
            }
            //如果已经进入结局
            if (HasEnded)
            {
                //每帧让所有眼球持续盯着玩家倒地后的视角点
                LookWithAllEyes(landingViewpoint);
                //推进闭眼/睁眼/标题动画
                UpdateEnding();
                return;
            }

            //判断是否已读完信
            bool read = letter.PickedUp && !letter.IsReading;
            bool showCounter = !SettingsHost.BlocksGameplayInput && !(settings && settings.IsReadingLetter);
            counter.gameObject.SetActive(showCounter);
            if (showCounter && lastHits != water.TargetHits)
            {
                lastHits = water.TargetHits;
                counter.text = $"Eyes hit  {lastHits} / {water.TargetCount}";
            }
            UpdateJumpPrompts(read && showCounter);
            if (cameraTriggered)
            {
                Bounds capsule = body.bounds;
                LookWithAllEyes(new Vector3(capsule.center.x, capsule.max.y - .15f, capsule.center.z));
            }
            if (!read || !showCounter || !body.enabled || !player.HasMotionSample) return;

            Bounds bounds = body.bounds;
            Vector3 feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            Ray support = new Ray(feet + Vector3.up * .15f, Vector3.down);
            Vector3 local = landing.transform.InverseTransformPoint(feet);
            bool insideExtension = new Vector2(local.x, local.z).sqrMagnitude < extensionRadius * extensionRadius;
            if (!player.IsGrounded)
            {
                leftPlatform |= wasOnExtension && insideExtension;
                return;
            }

            if (leftPlatform && floor.Raycast(support, out _, .32f))
            {
                BeginEnding();
                return;
            }

            if (landing.Raycast(support, out _, .32f))
            {
                wasOnExtension = insideExtension;
                leftPlatform = false;
            }
            else if (!insideExtension)
            {
                // A capsule can still be grounded on the inner lip after its centre passes the slab edge.
                wasOnExtension = leftPlatform = false;
            }
        }

        private void BeginEnding()
        {
            HasEnded = true;
            Bounds capsule = body.bounds;
            landingViewpoint = new Vector3(capsule.center.x, capsule.min.y + .32f, capsule.center.z);
            player.enabled = false;
            cameraFollow.enabled = false;
            counter.gameObject.SetActive(false);
            jumpPrompts.SetActive(false);
            var health = SettingsHost.FindInScene<BathhousePlayerHealth>(gameObject.scene);
            if (health) health.gameObject.SetActive(false);
            if (settings) settings.HideGameplayEntry();
            tearRain?.SetRain(water.TargetHits, true);
            endTitle.canvasRenderer.SetAlpha(0f);
            SetClosure(0f);
            ending.SetActive(true);
        }

        private void LookWithAllEyes(Vector3 target)
        {
            foreach (var eye in finaleEyes)
            {
                if (!eye.globe) continue;
                if (eye.gaze) eye.gaze.LookForFinale(target);
                else SpiralEyeGaze.RotateForFinale(eye.globe, target);
            }
        }

        private void CreateJumpPrompts()
        {
            jumpPrompts = new GameObject("Jump prompts", typeof(RectTransform));
            var layer = (RectTransform)jumpPrompts.transform;
            layer.SetParent(transform, false);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            layer.SetSiblingIndex(ending.transform.GetSiblingIndex());
            jumpWords = new[]
            {
                CreateJumpWord("Jump down.", new Vector2(.19f, .72f), 36, 8f),
                CreateJumpWord("Come on. Jump.", new Vector2(.79f, .38f), 37, -9f),
                CreateJumpWord("Jump. Now.", new Vector2(.36f, .17f), 30, 6f),
                CreateJumpWord("Jump down.", new Vector2(.64f, .82f), 36, -10f),
                CreateJumpWord("Come on. Jump.", new Vector2(.29f, .45f), 37, 11f),
                CreateJumpWord("Jump down.", new Vector2(.69f, .23f), 46, -5f),
                CreateJumpWord("Jump. Now.", new Vector2(.42f, .74f), 34, -5f),
                CreateJumpWord("Jump down.", new Vector2(.80f, .61f), 38, 12f),
                CreateJumpWord("Come on. Jump.", new Vector2(.43f, .35f), 47, 7f),
                CreateJumpWord("Jump. Now.", new Vector2(.58f, .56f), 56, -8f),
                CreateJumpWord("Jump down.", new Vector2(.27f, .27f), 31, -12f),
                CreateJumpWord("Come on. Jump.", new Vector2(.71f, .74f), 42, 5f),
                CreateJumpWord("Jump down.", new Vector2(.51f, .15f), 39, -7f),
                CreateJumpWord("Jump. Now.", new Vector2(.24f, .57f), 40, -8f),
                CreateJumpWord("Come on. Jump.", new Vector2(.61f, .38f), 48, 10f),
                CreateJumpWord("Jump down.", new Vector2(.40f, .56f), 43, -6f)
            };
            jumpPrompts.SetActive(false);
        }

        private Text CreateJumpWord(string words, Vector2 position, int size, float angle)
        {
            var text = new GameObject(words, typeof(RectTransform), typeof(Text), typeof(Shadow)).GetComponent<Text>();
            var rect = text.rectTransform;
            rect.SetParent(jumpPrompts.transform, false);
            rect.anchorMin = rect.anchorMax = position;
            rect.sizeDelta = new Vector2(size * 9.5f, size * 1.6f);
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
            text.font = counter.font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Italic;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(1f, .91f, .96f);
            text.raycastTarget = false;
            text.text = words;
            text.GetComponent<Shadow>().effectColor = new Color(.12f, .04f, .085f, .85f);
            return text;
        }

        private void UpdateJumpPrompts(bool canShow)
        {
            bool show = canShow && cameraTriggered;
            jumpPrompts.SetActive(show);
            if (!show) return;

            promptTime += Time.deltaTime;
            float repeat = PromptBeat * jumpWords.Length;
            for (int i = 0; i < jumpWords.Length; i++)
            {
                float elapsed = promptTime - PromptBeat * i;
                float age = Mathf.Repeat(Mathf.Max(0f, elapsed), repeat);
                float fadeIn = Mathf.SmoothStep(0f, 1f, age / .38f);
                float fadeOut = Mathf.SmoothStep(1f, 0f, (age - 1.25f) / (PromptDuration - 1.25f));
                float peak = i % 3 == 0 ? .94f : .74f;
                jumpWords[i].canvasRenderer.SetAlpha(peak * fadeIn * fadeOut);
            }
        }

        private void UpdateEnding()
        {
            endingTime += Time.deltaTime;
            if (endingTime < CloseSeconds)
            {
                SetClosure(Mathf.SmoothStep(0, 1, endingTime / CloseSeconds));
                return;
            }
            if (!lyingDown)
            {
                SetClosure(1f);
                var view = cameraFollow.GetComponent<Camera>();
                Vector3 up = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
                if (up.sqrMagnitude < .01f) up = Vector3.forward;
                view.transform.SetPositionAndRotation(landingViewpoint, Quaternion.LookRotation(cloud - landingViewpoint, up));
                view.fieldOfView = LandingFieldOfView;
                foreach (var renderer in player.GetComponentsInChildren<Renderer>())
                    renderer.forceRenderingOff = true;
                lyingDown = true;
                // Keep the camera cut entirely behind an opaque frame even if the editor skips frames.
                endingTime = CloseSeconds;
                return;
            }
            float fromOpening = endingTime - CloseSeconds - ClosedSeconds;
            if (fromOpening < OpenSeconds)
            {
                SetClosure(1f - Mathf.SmoothStep(0, 1, Mathf.Clamp01(fromOpening / OpenSeconds)));
                return;
            }
            SetClosure(0f);
            endTitle.canvasRenderer.SetAlpha(Mathf.SmoothStep(0, .88f, (fromOpening - OpenSeconds - TitleDelay) / .85f));
        }

        private RectTransform CreateLid(string name)
        {
            var lid = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            lid.transform.SetParent(ending.transform, false);
            lid.color = Color.black;
            lid.raycastTarget = false;
            var rect = lid.rectTransform;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private void SetClosure(float amount)
        {
            const float half = .501f;
            upperLid.anchorMin = new Vector2(0f, 1f - amount * half);
            upperLid.anchorMax = Vector2.one;
            lowerLid.anchorMin = Vector2.zero;
            lowerLid.anchorMax = new Vector2(1f, amount * half);
        }
    }
}

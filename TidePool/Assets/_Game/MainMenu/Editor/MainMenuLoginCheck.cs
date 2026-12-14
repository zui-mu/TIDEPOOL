using System;
using System.Collections;
using System.Linq;
using System.Threading;
using TidePool.Accounts;
using TidePool.GiantHand;
using TidePool.MainMenu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

//主菜单登录、账号管理与开场交接回归测试
[InitializeOnLoad]
public static class MainMenuLoginCheck
{
    const string Marker = "TidePool.MainMenuLoginCheck";
    const string Menu = "Assets/_Game/Scenes/MainMenu.unity";
    const string Pool = "Assets/_Game/Scenes/PoolHall_ArmLab_01.unity";
    const string Spiral = "Assets/_Game/Scenes/Bathhouse_Spiral_03.unity";
    static IEnumerator flow;
    static double deadline;
    static int lastFrame;

    static MainMenuLoginCheck() => EditorApplication.playModeStateChanged += PlayModeChanged;

    //检查主菜单和两关的构建顺序，再进入 Play 模式
    public static void RunBatch()
    {
        try
        {
            Check(Application.isBatchMode, "Run this check in a batch editor.");
            Check(SceneUtility.GetBuildIndexByScenePath(Menu) == 0, "MainMenu must be the enabled startup scene.");
            Check(SceneUtility.GetBuildIndexByScenePath(Pool) == 1, "The deep pool must be level one.");
            Check(SceneUtility.GetBuildIndexByScenePath(Spiral) == 2, "The spiral bathhouse must be level two.");
            EditorSceneManager.OpenScene(Menu);
            SessionState.SetInt(Marker, 1);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    //进入 Play 后启动测试，回到编辑模式后返回退出码
    static void PlayModeChanged(PlayModeStateChange state)
    {
        int result = SessionState.GetInt(Marker, 0);
        if (result == 0) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            flow = Exercise();
            lastFrame = -1;
            deadline = EditorApplication.timeSinceStartup + 120;
            EditorApplication.update += Tick;
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseInt(Marker);
            EditorApplication.Exit(result == 2 ? 0 : 1);
        }
    }

    //逐帧推进测试，记录通过、异常或超时结果
    static void Tick()
    {
        try
        {
            Check(EditorApplication.timeSinceStartup < deadline, "Main menu smoke regression timed out.");
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            if (flow.MoveNext()) return;
            SessionState.SetInt(Marker, 2);
            Debug.Log("Main menu login flow passed");
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            SessionState.SetInt(Marker, 3);
        }
        EditorApplication.update -= Tick;
        (flow as IDisposable)?.Dispose();
        EditorApplication.ExitPlaymode();
    }

    static IEnumerator Exercise()
    {
        //等待主菜单和泳池开场准备就绪
        MainMenuIntro intro;
        while (!(intro = Object.FindAnyObjectByType<MainMenuIntro>()) || !intro.IsReady)
            yield return null;

        //确认登录前已加载真实泳池，并检查巨手的腕部误差和骨长
        var session = Object.FindAnyObjectByType<PoolOpeningSession>();
        Scene pool = SceneManager.GetSceneByPath(Pool);
        Check(pool.isLoaded && session && session.gameObject.scene == pool, "The live pool must load before login.");
        var camera = session.View;
        var water = session.Water;
        var player = water.player.GetComponent<PlayerMovement>();
        var arm = Object.FindAnyObjectByType<GiantHandCircularArmDriver>();
        Check(arm && arm.IsSolved && arm.WristError < .02f && arm.MaxBoneLengthError < .02f,
            "The real arm must hold its opening pose without changing the link lengths.");
        //确认开场接管相机、水位和移动，并暂停水位与信件交互
        float heldHeight = water.WaterHeight;
        Check(Mathf.Abs(heldHeight - .9f) < .01f && heldHeight > water.poolHeight &&
            Camera.main == camera && water.IsPresentingOpening && player.IsMovementLockedBy(session),
            "The menu must own the real camera, partially raised water and movement.");
        water.Advance(60f);
        Check(!water.TryInteract() && !water.BeginFloodFromLetter() && !water.letter.PickedUp &&
            Mathf.Abs(water.WaterHeight - heldHeight) < .01f, "The menu must not advance the gameplay water or letter.");
        Check(!Object.FindObjectsByType<Button>(FindObjectsInactive.Include)
            .Any(button => button.name == "Play" && button.gameObject.scene.path == Menu), "The menu must have no Play button.");

        //获取菜单控件，生成本轮专用的测试账号
        var username = Control<InputField>("Username");
        var password = Control<InputField>("Password");
        var nickname = Control<InputField>("Nickname");
        var status = Control<Text>("Status");
        var login = Control<Button>("Login");
        var register = Control<Button>("Register");
        var save = Control<Button>("SaveNickname");
        var delete = Control<Button>("DeleteAccount");
        var logout = Control<Button>("Logout");
        var openRegistration = Control<Button>("OpenRegistration");
        var returnToLogin = Control<Button>("ReturnToLogin");
        var openManagement = Control<Button>("OpenManagement");
        var returnFromManagement = Control<Button>("ReturnFromManagement");
        string testName = "qa_" + Guid.NewGuid().ToString("N").Substring(0, 14);
        const string testPassword = "TemporaryTestP4ssword!";

        //检查密码掩码和昵称字段，再验证登录、注册和账号管理页的切换
        Check(password.contentType == InputField.ContentType.Password && !nickname.gameObject.activeInHierarchy,
            "Login must mask the password and hide the nickname field.");
        openRegistration.onClick.Invoke();
        Check(nickname.gameObject.activeInHierarchy && register.gameObject.activeInHierarchy, "Registration must expose the nickname.");
        returnToLogin.onClick.Invoke();
        Check(!nickname.gameObject.activeInHierarchy && login.gameObject.activeInHierarchy, "Back restores the login form.");
        openManagement.onClick.Invoke();
        Check(returnFromManagement.gameObject.activeInHierarchy, "Account management needs a separate entry.");
        returnFromManagement.onClick.Invoke();

        //检查 UI 输入模块，并在 16:9 下验证控制台和标题的构图
        var eventSystem = EventSystem.current;
        Check(eventSystem && eventSystem.currentInputModule, "The menu needs an active UI input module.");
        var field = (RectTransform)username.transform;
        var title = GameObject.Find("Waterline wordmark").transform;
        var wordmark = Control<RawImage>("TIDEPOOL wordmark").rectTransform;
        var console = (RectTransform)GameObject.Find("Steel console controls").transform;
        camera.aspect = 16f / 9f;
        yield return null;
        Vector2 lowerLeft = camera.WorldToViewportPoint(console.TransformPoint(console.rect.min));
        Vector2 upperRight = camera.WorldToViewportPoint(console.TransformPoint(console.rect.max));
        Vector2 coverage = upperRight - lowerLeft;
        Check(coverage.x >= .28f && coverage.x <= .36f && coverage.y >= .46f && coverage.y <= .59f &&
            upperRight.x <= .96f && lowerLeft.x >= .56f,
            "The foreground console should occupy approximately one third of the width and half the height. Actual: " + coverage);
        var layout = (RectTransform)wordmark.parent;
        Vector3 titleProjection = camera.WorldToViewportPoint(title.position);
        Check(wordmark.rect.width / layout.rect.width >= .53f &&
            titleProjection.x > .27f && titleProjection.x < .32f && titleProjection.y > .42f && titleProjection.y < .59f,
            "The large wordmark needs to sit on the middle-left of the frame.");
        //检查拇指和小指是否分别落在控制台两侧边缘
        var steel = console.parent;
        var thumb = GameObject.Find("Finger_Thumb_Anchor").GetComponent<FingerLineView>();
        var little = GameObject.Find("Finger_Little_Anchor").GetComponent<FingerLineView>();
        Vector3 thumbTip = steel.InverseTransformPoint(thumb.tip.position);
        Vector3 littleTip = steel.InverseTransformPoint(little.tip.position);
        Check(Mathf.Abs(thumbTip.x - 2.14f) < .25f && Mathf.Abs(littleTip.x + 2.14f) < .25f &&
            Mathf.Abs(thumbTip.z) < .27f && Mathf.Abs(littleTip.z) < .27f,
            $"The outer digits must rest at opposite rims. Thumb: {thumbTip}, little finger: {littleTip}");
        //切换到 4:3，检查控制台、输入框和标题是否仍在画面内
        camera.aspect = 4f / 3f;
        yield return null;
        Vector3 narrowLeft = camera.WorldToViewportPoint(console.TransformPoint(console.rect.min));
        Vector3 narrowRight = camera.WorldToViewportPoint(console.TransformPoint(console.rect.max));
        Check(narrowLeft.x > .04f && narrowLeft.y > .04f && narrowRight.x < .96f && narrowRight.y < .96f,
            "The full console must remain visible in a 4:3 window.");
        foreach (Vector3 position in new[] { field.TransformPoint(field.rect.center), title.position })
        {
            var center = camera.WorldToViewportPoint(position);
            Check(center.z > 0 && center.x > .05f && center.x < .95f && center.y > .05f && center.y < .95f,
                "The form and title need to stay in the frame at 4:3.");
        }
        camera.ResetAspect();
        yield return null;
        //模拟点击三维面板中的用户名框，再验证键盘输入
        var pointer = new PointerEventData(eventSystem)
        {
            button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(camera, field.TransformPoint(field.rect.center))
        };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        eventSystem.RaycastAll(pointer, hits);
        Check(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<InputField>() == username,
            "The live 3D panel must accept pointer hits on the form.");
        ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        for (int frame = 0; frame < 8 && !username.isFocused; frame++) yield return null;
        Check(username.isFocused, "Clicking the username field must activate text entry.");
        username.ProcessEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Q, character = 'q' });
        Check(username.text == "q", "A keyboard character must reach the focused username field.");
        eventSystem.SetSelectedGameObject(null);

        //通过注册表单提交临时账号
        openRegistration.onClick.Invoke();
        username.text = testName;
        nickname.text = "Temporary QA";
        password.text = testPassword;
        register.onClick.Invoke();
        while (register.gameObject.activeInHierarchy && !register.IsInteractable()) yield return null;
        //确认注册成功后清空密码并停留在主菜单
        Check(AccountService.Shared.Current == null && !session.Playing && password.text.Length == 0 &&
            status.text.StartsWith("Account created.", StringComparison.Ordinal),
            "Registration must create the row, clear the password and stay in the menu. Status: " + status.text);

        openRegistration.onClick.Invoke();
        password.text = testPassword;
        register.onClick.Invoke();
        while (register.gameObject.activeInHierarchy && !register.IsInteractable()) yield return null;
        //确认系统拒绝重复用户名
        Check(status.text == "That username is already registered.", "Duplicate registration must be rejected.");
        returnToLogin.onClick.Invoke();

        //用错误密码登录，确认开场保持原状
        password.text = "IncorrectP4ssword!";
        login.onClick.Invoke();
        while (!login.IsInteractable()) yield return null;
        Check(AccountService.Shared.Current == null && !session.Playing && water.IsPresentingOpening,
            "Incorrect credentials must leave the opening in place.");

        openManagement.onClick.Invoke();
        password.text = testPassword;
        login.onClick.Invoke();
        while (login.gameObject.activeInHierarchy && !login.IsInteractable()) yield return null;
        //从账号管理入口登录，确认仍停留在开场
        Check(save.gameObject.activeInHierarchy && water.IsPresentingOpening, "Management login must stay on the opening.");
        //修改昵称并重新登录，验证数据库保存了新昵称
        nickname.text = "QA 玫瑰";
        save.onClick.Invoke();
        while (!save.IsInteractable()) yield return null;
        logout.onClick.Invoke();
        openManagement.onClick.Invoke();
        password.text = testPassword;
        login.onClick.Invoke();
        while (login.gameObject.activeInHierarchy && !login.IsInteractable()) yield return null;
        Check(nickname.text == "QA 玫瑰", "Nickname update must survive a fresh MySQL lookup.");

        delete.onClick.Invoke();
        //检查删除前要求确认密码，删除后清除登录状态
        Check(status.text.StartsWith("Enter your password", StringComparison.Ordinal), "Deletion must confirm the password.");
        password.text = testPassword;
        delete.onClick.Invoke();
        while (delete.gameObject.activeInHierarchy && !delete.IsInteractable()) yield return null;
        Check(AccountService.Shared.Current == null && login.gameObject.activeInHierarchy, "Deletion must sign the player out.");
        returnFromManagement.onClick.Invoke();
        username.text = testName;
        password.text = testPassword;
        login.onClick.Invoke();
        while (!login.IsInteractable()) yield return null;
        //用已删除的账号登录，确认无法进入关卡
        Check(AccountService.Shared.Current == null && !session.Playing, "A deleted account must not sign in.");

        openRegistration.onClick.Invoke();
        nickname.text = "Temporary QA";
        password.text = testPassword;
        register.onClick.Invoke();
        while (register.gameObject.activeInHierarchy && !register.IsInteractable()) yield return null;
        //确认已删除的用户名可以重新注册
        Check(status.text.StartsWith("Account created.", StringComparison.Ordinal), "A deleted username must be reusable.");

        password.text = testPassword;
        login.onClick.Invoke();
        //正常登录后跟踪退水，检查交接期间的相机高度与操作锁
        bool sawDraining = false;
        while (!session.Playing)
        {
            Check(camera.transform.position.y > water.WaterHeight,
                "The gameplay camera must remain above the water during the handoff.");
            Check(player.IsMovementLockedBy(session) && !camera.GetComponent<CameraFollow>().enabled &&
                water.IsPresentingOpening && !water.TryInteract(),
                "Water interaction, camera follow and movement must stay locked through menu teardown.");
            if (water.IsPresentingOpening && water.WaterHeight < heldHeight - .05f && water.WaterHeight > water.poolHeight + .05f)
            {
                sawDraining = true;
            }
            yield return null;
        }
        //确认沿用原泳池和相机，卸载菜单并恢复初始玩法状态
        Check(sawDraining, "Successful normal login must gradually drain the same water.");
        Check(SceneManager.GetActiveScene() == pool && !SceneManager.GetSceneByPath(Menu).isLoaded &&
            Camera.main == camera && camera.GetComponent<CameraFollow>().enabled, "Gameplay must reuse the pool and its camera.");
        Check(!water.IsPresentingOpening && water.CurrentPhase == PoolWaterCycle.Phase.Pool &&
            Mathf.Abs(water.WaterHeight - water.poolHeight) < .01f && !player.IsMovementLocked && !water.letter.PickedUp,
            "Handoff must restore initial water, letter and controls.");
        //检查进入关卡后可以正常触发排水
        Check(water.TryInteract() && water.CurrentPhase == PoolWaterCycle.Phase.Draining,
            "Normal pool interaction must work after the opening.");

        //测试通过后删除临时账号
        var cleanup = AccountService.Shared.DeleteAsync(testPassword, CancellationToken.None);
        while (!cleanup.IsCompleted) yield return null;
        cleanup.GetAwaiter().GetResult();
        Check(AccountService.Shared.Current == null, "The test account must be cleaned up.");
    }

    //按名称查找指定类型的菜单控件，包括隐藏控件
    static T Control<T>(string name) where T : Component
    {
        var component = Object.FindObjectsByType<T>(FindObjectsInactive.Include)
            .FirstOrDefault(value => value.name == name);
        Check(component, "Menu control missing: " + name);
        return component;
    }

    //断言失败时抛出异常并报告检查项
    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
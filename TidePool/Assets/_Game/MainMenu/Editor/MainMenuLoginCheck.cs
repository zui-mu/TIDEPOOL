using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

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
        yield return null;
        var username = Control<InputField>("Username");
        var password = Control<InputField>("Password");
        var nickname = Control<InputField>("Nickname");
        var status = Control<Text>("Status");
        var login = Control<Button>("Login");
        var register = Control<Button>("Register");
        var play = Control<Button>("Play");
        var save = Control<Button>("SaveNickname");
        var delete = Control<Button>("DeleteAccount");
        var logout = Control<Button>("Logout");
        string testName = "qa_" + Guid.NewGuid().ToString("N").Substring(0, 14);
        const string testPassword = "TemporaryTestP4ssword!";

        Check(!play.IsInteractable(), "Play must be locked while signed out.");
        Check(password.contentType == InputField.ContentType.Password, "Password field must mask input.");
        Check(!nickname.gameObject.activeInHierarchy, "Login must start with only username and password visible.");
        var openRegistration = Control<Button>("OpenRegistration");
        var returnToLogin = Control<Button>("ReturnToLogin");
        openRegistration.onClick.Invoke();
        Check(nickname.gameObject.activeInHierarchy && register.gameObject.activeInHierarchy, "Registration must expose the nickname.");
        returnToLogin.onClick.Invoke();
        Check(!nickname.gameObject.activeInHierarchy && login.gameObject.activeInHierarchy, "Returning restores the login form.");

        var eventSystem = EventSystem.current;
        Check(eventSystem && eventSystem.currentInputModule, "MainMenu must have an active UI input module.");
        ExecuteEvents.Execute(username.gameObject, new PointerEventData(eventSystem)
        {
            button = PointerEventData.InputButton.Left
        }, ExecuteEvents.pointerClickHandler);
        for (int frame = 0; frame < 8 && !username.isFocused; frame++) yield return null;
        Check(username.isFocused, "A click on the username field must activate text entry.");
        username.ProcessEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Q, character = 'q' });
        Check(username.text == "q", "A keyboard character must reach the focused username field.");
        eventSystem.SetSelectedGameObject(null);

        openRegistration.onClick.Invoke();
        username.text = testName;
        nickname.text = "Temporary QA";
        password.text = testPassword;
        register.onClick.Invoke();
        while (register.gameObject.activeInHierarchy && !register.IsInteractable()) yield return null;
        Check(!play.IsInteractable(), "Register must not bypass login.");
        Check(password.text.Length == 0, "Register must clear the entered password.");
        Check(status.text.StartsWith("Account created.", StringComparison.Ordinal),
            "Initial registration did not create the account. Menu status: " + status.text);

        openRegistration.onClick.Invoke();
        password.text = testPassword;
        register.onClick.Invoke();
        while (register.gameObject.activeInHierarchy && !register.IsInteractable()) yield return null;
        Check(status.text == "That username is already registered." && !play.IsInteractable(),
            "Duplicate registration must be rejected. Menu status: " + status.text);
        returnToLogin.onClick.Invoke();

        password.text = "IncorrectP4ssword!";
        login.onClick.Invoke();
        while (!login.IsInteractable()) yield return null;
        Check(!play.IsInteractable(), "Incorrect password must leave the player signed out.");
        password.text = testPassword;
        login.onClick.Invoke();
        while (login.gameObject.activeInHierarchy && !login.IsInteractable()) yield return null;
        Check(play.IsInteractable() && save.gameObject.activeInHierarchy,
            "MySQL login must unlock Play and account controls. Menu status: " + status.text);

        nickname.text = "QA 玫瑰";
        save.onClick.Invoke();
        while (!save.IsInteractable()) yield return null;
        logout.onClick.Invoke();
        Check(!play.IsInteractable(), "Sign out must lock Play again.");
        password.text = testPassword;
        login.onClick.Invoke();
        while (login.gameObject.activeInHierarchy && !login.IsInteractable()) yield return null;
        Check(nickname.text == "QA 玫瑰", "Nickname update must survive a fresh MySQL lookup.");

        password.text = testPassword;
        delete.onClick.Invoke();
        if (delete.IsInteractable() && delete.gameObject.activeInHierarchy)
        {
            password.text = testPassword;
            delete.onClick.Invoke();
        }
        while (delete.gameObject.activeInHierarchy && !delete.IsInteractable()) yield return null;
        Check(!play.IsInteractable() && login.gameObject.activeInHierarchy, "Successful deletion must sign the player out.");
        username.text = testName;
        password.text = testPassword;
        login.onClick.Invoke();
        while (!login.IsInteractable()) yield return null;
        Check(!play.IsInteractable(), "A deleted account must not be able to sign in.");

        openRegistration.onClick.Invoke();
        nickname.text = "Temporary QA";
        password.text = testPassword;
        register.onClick.Invoke();
        while (register.gameObject.activeInHierarchy && !register.IsInteractable()) yield return null;
        password.text = testPassword;
        login.onClick.Invoke();
        while (login.gameObject.activeInHierarchy && !login.IsInteractable()) yield return null;
        Check(play.IsInteractable(), "Recreation confirms the previous unique row was actually removed.");

        play.onClick.Invoke();
        while (SceneManager.GetActiveScene().path == Menu) yield return null;
        yield return null;
        Check(SceneManager.GetActiveScene().path == Pool, "Play must enter the actual deep pool.");
        Check(Camera.main && Object.FindAnyObjectByType<PoolWaterCycle>(), "The pool starts with its real camera and water controller.");

        // Return independently of the future pause UI and remove this run's test account.
        SceneManager.LoadScene(0);
        yield return null;
        yield return null;
        delete = Control<Button>("DeleteAccount");
        password = Control<InputField>("Password");
        Check(Control<Button>("Play").IsInteractable(), "The signed-in profile survives a scene change within this session.");
        password.text = testPassword;
        delete.onClick.Invoke();
        if (delete.IsInteractable() && delete.gameObject.activeInHierarchy)
        {
            password.text = testPassword;
            delete.onClick.Invoke();
        }
        while (delete.gameObject.activeInHierarchy && !delete.IsInteractable()) yield return null;
        Check(!Control<Button>("Play").IsInteractable(), "Test account was removed.");
    }

    static T Control<T>(string name) where T : Component
    {
        var component = Object.FindObjectsByType<T>(FindObjectsInactive.Include)
            .FirstOrDefault(value => value.name == name);
        Check(component, "Menu control missing: " + name);
        return component;
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

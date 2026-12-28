using System;
using System.Threading;
using System.Threading.Tasks;
using TidePool.Accounts;
using TidePool.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

//主菜单账号操作、表单切换与进场控制
namespace TidePool.MainMenu
{
    [DisallowMultipleComponent]
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private InputField username;
        [SerializeField] private InputField password;
        [SerializeField] private InputField nickname;
        [SerializeField] private Text status;
        [SerializeField] private Text accountLabel;
        [SerializeField] private Text heading;
        [SerializeField] private GameObject formPanel;
        [SerializeField] private GameObject registrationPanel;
        [SerializeField] private GameObject accountPanel;
        [SerializeField] private Button openRegistration;
        [SerializeField] private Button returnToLogin;
        [SerializeField] private Button login;
        [SerializeField] private Button register;
        [SerializeField] private Button saveNickname;
        [SerializeField] private Button deleteAccount;
        [SerializeField] private Button logout;
        [SerializeField] private MainMenuIntro intro;
        [SerializeField] private Button openManagement;
        [SerializeField] private Button returnFromManagement;
        [SerializeField] private Button retryPresentation;

        private AccountService Accounts => AccountService.Shared;
        private CancellationTokenSource lifetime;
        private Text deleteLabel;
        private bool busy;
        private bool creatingAccount;
        private bool managingAccount;
        private bool confirmingDelete;
        private bool loading;
        private bool settingsOpen;
        private Button offlineExit;
        private string presentationMessage = "";

        //账号请求和进场期间禁止打开设置
        public bool CanOpenSettings => !busy && !loading;

        //设置面板开关时刷新账号控件的可用状态
        public void SetSettingsOpen(bool open)
        {
            settingsOpen = open;
            ApplyControlState();
        }

        //绑定账号表单、状态文字和操作按钮
        public void Configure(InputField username, InputField password, InputField nickname, Text status,
            Text accountLabel, GameObject formPanel, GameObject accountPanel, Button login, Button register,
            Button saveNickname, Button deleteAccount, Button logout)
        {
            this.username = username;
            this.password = password;
            this.nickname = nickname;
            this.status = status;
            this.accountLabel = accountLabel;
            this.formPanel = formPanel;
            this.accountPanel = accountPanel;
            this.login = login;
            this.register = register;
            this.saveNickname = saveNickname;
            this.deleteAccount = deleteAccount;
            this.logout = logout;
        }

        //绑定注册页和返回登录的入口
        public void ConfigurePages(Text heading, GameObject registrationPanel, Button openRegistration, Button returnToLogin)
        {
            this.heading = heading;
            this.registrationPanel = registrationPanel;
            this.openRegistration = openRegistration;
            this.returnToLogin = returnToLogin;
        }

        //绑定开场控制器、账号管理入口和重试按钮
        public void ConfigureIntro(MainMenuIntro intro, Button openManagement, Button returnFromManagement,
            Button retryPresentation)
        {
            this.intro = intro;
            this.openManagement = openManagement;
            this.returnFromManagement = returnFromManagement;
            this.retryPresentation = retryPresentation;
        }

        //显示鼠标、绑定按钮事件，并初始化登录界面
        private void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            retryPresentation.onClick.AddListener(intro.Retry);
            if (GameEdition.IsOffline) return;

            lifetime = new CancellationTokenSource();
            deleteLabel = deleteAccount.GetComponentInChildren<Text>(true);
            accountLabel.supportRichText = false;
            login.onClick.AddListener(Login);
            register.onClick.AddListener(Register);
            openRegistration.onClick.AddListener(() => ShowRegistration(true));
            returnToLogin.onClick.AddListener(() => ShowRegistration(false));
            openManagement.onClick.AddListener(() => ShowManagement(true));
            returnFromManagement.onClick.AddListener(() => ShowManagement(false));
            saveNickname.onClick.AddListener(SaveNickname);
            deleteAccount.onClick.AddListener(DeleteAccount);
            logout.onClick.AddListener(Logout);

            Accounts.Logout();
            ShowProfile();
        }

        // Reuse the three authored buttons, including their settings and exit callbacks.
        internal void PrepareOfflineMenu(Button settings, EventSystem events)
        {
            var panel = formPanel.transform.parent;
            offlineExit = panel.parent.Find("Exit").GetComponent<Button>();
            foreach (Transform child in panel)
                if (child != status.transform) child.gameObject.SetActive(false);

            login.name = "Play";
            var label = login.GetComponentInChildren<Text>(true);
            label.text = "Play";
            label.fontSize = 30;
            Place(login, 28, 52);
            login.onClick.AddListener(PlayOffline);

            Place(settings, 126, 54);
            settings.GetComponentInChildren<Text>(true).fontSize = 26;
            Place(offlineExit, 215, 52);
            offlineExit.GetComponent<Text>().fontSize = 25;
            if (offlineExit.transform.Find("Underline") is RectTransform line)
            {
                line.anchorMin = line.anchorMax = line.pivot = new Vector2(.5f, 0);
                line.anchoredPosition = new Vector2(0, 5);
            }
            status.alignment = TextAnchor.MiddleCenter;
            events.firstSelectedGameObject = login.gameObject;
            ApplyControlState();

            void Place(Button button, float top, float height)
            {
                var rect = (RectTransform)button.transform;
                rect.SetParent(panel, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                rect.anchoredPosition = new Vector2(0, -top);
                rect.sizeDelta = new Vector2(328, height);
                button.gameObject.SetActive(true);
            }
        }

        private void PlayOffline()
        {
            if (loading || settingsOpen || !intro.IsReady) return;
            loading = intro.TryBegin();
            if (!loading) status.text = "The pool hall could not be opened. Try again.";
            ApplyControlState();
        }

        //菜单销毁时取消尚未完成的账号请求
        private void OnDestroy()
        {
            if (lifetime == null) return;
            lifetime.Cancel();
            lifetime.Dispose();
        }

        //提交登录请求，区分普通登录和账号管理登录
        private async void Login()
        {
            if (busy || loading || (!managingAccount && !intro.IsReady) || creatingAccount || Accounts.Current != null)
                return;
            string loginName = username.text;
            string secret = TakePassword();
            if (!await Submit("Signing in…", managingAccount ? "Signed in." : "Entering the pool hall…",
                    token => Accounts.LoginAsync(loginName, secret, token)) || !this || managingAccount)
                return;

            //普通登录成功后启动泳池开场，启动失败则清除登录状态
            loading = intro.TryBegin();
            if (loading)
                username.text = "";
            else
            {
                Accounts.Logout();
                status.text = "The pool hall could not be opened. Try again.";
            }
            ShowProfile();
        }

        //提交用户名、昵称和密码，注册成功后返回登录表单
        private async void Register()
        {
            if (busy || !creatingAccount || Accounts.Current != null) return;
            string loginName = username.text;
            string displayName = nickname.text;
            string secret = TakePassword();
            if (await Submit("Creating account…", "Account created. Enter your password to sign in.",
                token => Accounts.RegisterAsync(loginName, secret, displayName, token)) && this)
            {
                creatingAccount = false;
                ShowProfile();
            }
        }

        //切换注册页，并清空密码输入
        private void ShowRegistration(bool visible)
        {
            if (busy || loading || Accounts.Current != null) return;
            creatingAccount = visible;
            TakePassword();
            status.text = presentationMessage;
            ShowProfile();
        }

        //切换账号管理入口，并清除注册状态和密码输入
        private void ShowManagement(bool visible)
        {
            if (busy || loading || Accounts.Current != null) return;
            managingAccount = visible;
            creatingAccount = false;
            TakePassword();
            status.text = presentationMessage;
            ShowProfile();
        }

        //提交当前登录账号的新昵称
        private async void SaveNickname()
        {
            if (busy || loading || Accounts.Current == null) return;
            SetDeleteConfirmation(false);
            string displayName = nickname.text;
            TakePassword();
            await Submit("Saving…", "Nickname saved.", token => Accounts.UpdateNicknameAsync(displayName, token));
        }

        //第一次点击提示确认，再次点击时提交密码并删除账号
        private async void DeleteAccount()
        {
            if (busy || loading || Accounts.Current == null) return;
            if (!confirmingDelete)
            {
                SetDeleteConfirmation(true);
                status.text = "Enter your password and select Confirm delete.";
                if (EventSystem.current) EventSystem.current.SetSelectedGameObject(password.gameObject);
                return;
            }

            SetDeleteConfirmation(false);
            string secret = TakePassword();
            await Submit("Deleting account…", "Account deleted.", token => Accounts.DeleteAsync(secret, token));
            if (this && Accounts.Current == null)
            {
                username.text = "";
                nickname.text = "";
            }
        }

        //退出账号管理，清理表单并将焦点交回用户名框
        private void Logout()
        {
            if (busy || loading) return;
            Accounts.Logout();
            managingAccount = false;
            SetDeleteConfirmation(false);
            TakePassword();
            nickname.text = "";
            ShowProfile();
            status.text = "Signed out.";
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(username.gameObject);
        }

        //更新开场状态和重试按钮，保留已有的账号操作提示
        internal void PresentationStatus(string message, bool showRetry)
        {
            if (!busy && (status.text.Length == 0 || status.text == presentationMessage))
                status.text = message;
            presentationMessage = message;
            retryPresentation.gameObject.SetActive(showRetry);
            ApplyControlState();
        }

        public void Exit() => Application.Quit();

        //统一处理异步请求、状态提示、错误反馈和控件恢复
        private async Task<bool> Submit(string pendingMessage, string successMessage, Func<CancellationToken, Task> request)
        {
            busy = true;
            ApplyControlState();
            status.text = pendingMessage;
            try
            {
                await request(lifetime.Token);
                if (this) status.text = successMessage;
                return true;
            }
            catch (AccountException error)
            {
                if (this) status.text = error.Message;
            }
            catch (OperationCanceledException)
            {
                if (this && !lifetime.IsCancellationRequested) status.text = "Request cancelled. Try again.";
            }
            catch (Exception error)
            {
                if (this)
                {
                    status.text = "The account request failed. Try again.";
                    Debug.LogWarning("TidePool account request failed (" + error.GetType().Name + ").");
                }
            }
            finally
            {
                if (this)
                {
                    busy = false;
                    ShowProfile();
                }
            }
            return false;
        }

        //读取本次操作的密码，并立即清空输入框
        private string TakePassword()
        {
            string value = password.text;
            password.text = "";
            return value;
        }

        //根据页面和登录状态切换表单，并显示当前账号信息
        private void ShowProfile()
        {
            AccountProfile profile = Accounts.Current;
            bool signedIn = managingAccount && profile != null;
            formPanel.SetActive(!signedIn && !creatingAccount);
            registrationPanel.SetActive(!signedIn && creatingAccount);
            accountPanel.SetActive(signedIn);
            nickname.gameObject.SetActive(signedIn || creatingAccount);
            openRegistration.gameObject.SetActive(!managingAccount);
            openManagement.gameObject.SetActive(!managingAccount);
            returnFromManagement.gameObject.SetActive(managingAccount);
            heading.text = creatingAccount ? "Create account" : managingAccount ? "Manage account" : "Log in";
            accountLabel.text = signedIn ? "Signed in as " + profile.Username : "";
            if (signedIn)
            {
                username.text = profile.Username;
                nickname.text = profile.Nickname;
            }
            ApplyControlState();
        }

        //根据请求、设置面板、开场和登录状态控制哪些控件可操作
        private void ApplyControlState()
        {
            bool available = CanOpenSettings && !settingsOpen;
            if (GameEdition.IsOffline)
            {
                login.interactable = available && intro.IsReady;
                offlineExit.interactable = available;
                return;
            }
            bool signedIn = Accounts.Current != null;
            username.interactable = available && !signedIn;
            password.interactable = available;
            nickname.interactable = available;
            login.interactable = available && (managingAccount || intro.IsReady) && !signedIn && !creatingAccount;
            register.interactable = available && !signedIn && creatingAccount;
            openRegistration.interactable = available && !signedIn;
            returnToLogin.interactable = available && !signedIn;
            openManagement.interactable = available && !signedIn;
            returnFromManagement.interactable = available && !signedIn;
            saveNickname.interactable = available && signedIn;
            deleteAccount.interactable = available && signedIn;
            logout.interactable = available && signedIn;
        }

        //切换删除确认状态和按钮文字
        private void SetDeleteConfirmation(bool value)
        {
            confirmingDelete = value;
            if (deleteLabel) deleteLabel.text = value ? "Confirm delete" : "Delete account";
        }
    }
}

using System;
using System.Threading;
using System.Threading.Tasks;
using TidePool.Accounts;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
        private string presentationMessage = "";

        public bool CanOpenSettings => !busy && !loading;

        public void SetSettingsOpen(bool open)
        {
            settingsOpen = open;
            ApplyControlState();
        }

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

        public void ConfigurePages(Text heading, GameObject registrationPanel, Button openRegistration, Button returnToLogin)
        {
            this.heading = heading;
            this.registrationPanel = registrationPanel;
            this.openRegistration = openRegistration;
            this.returnToLogin = returnToLogin;
        }

        public void ConfigureIntro(MainMenuIntro intro, Button openManagement, Button returnFromManagement,
            Button retryPresentation)
        {
            this.intro = intro;
            this.openManagement = openManagement;
            this.returnFromManagement = returnFromManagement;
            this.retryPresentation = retryPresentation;
        }

        private void Awake()
        {
            lifetime = new CancellationTokenSource();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            deleteLabel = deleteAccount.GetComponentInChildren<Text>(true);
            accountLabel.supportRichText = false;
            login.onClick.AddListener(Login);
            register.onClick.AddListener(Register);
            openRegistration.onClick.AddListener(() => ShowRegistration(true));
            returnToLogin.onClick.AddListener(() => ShowRegistration(false));
            openManagement.onClick.AddListener(() => ShowManagement(true));
            returnFromManagement.onClick.AddListener(() => ShowManagement(false));
            retryPresentation.onClick.AddListener(intro.Retry);
            saveNickname.onClick.AddListener(SaveNickname);
            deleteAccount.onClick.AddListener(DeleteAccount);
            logout.onClick.AddListener(Logout);

            Accounts.Logout();
            ShowProfile();
        }

        private void OnDestroy()
        {
            if (lifetime == null) return;
            lifetime.Cancel();
            lifetime.Dispose();
        }

        private async void Login()
        {
            if (busy || loading || (!managingAccount && !intro.IsReady) || creatingAccount || Accounts.Current != null)
                return;
            string loginName = username.text;
            string secret = TakePassword();
            if (!await Submit("Signing in…", managingAccount ? "Signed in." : "Entering the pool hall…",
                    token => Accounts.LoginAsync(loginName, secret, token)) || !this || managingAccount)
                return;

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

        private void ShowRegistration(bool visible)
        {
            if (busy || loading || Accounts.Current != null) return;
            creatingAccount = visible;
            TakePassword();
            status.text = presentationMessage;
            ShowProfile();
        }

        private void ShowManagement(bool visible)
        {
            if (busy || loading || Accounts.Current != null) return;
            managingAccount = visible;
            creatingAccount = false;
            TakePassword();
            status.text = presentationMessage;
            ShowProfile();
        }

        private async void SaveNickname()
        {
            if (busy || loading || Accounts.Current == null) return;
            SetDeleteConfirmation(false);
            string displayName = nickname.text;
            TakePassword();
            await Submit("Saving…", "Nickname saved.", token => Accounts.UpdateNicknameAsync(displayName, token));
        }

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

        internal void PresentationStatus(string message, bool showRetry)
        {
            if (!busy && (status.text.Length == 0 || status.text == presentationMessage))
                status.text = message;
            presentationMessage = message;
            retryPresentation.gameObject.SetActive(showRetry);
            ApplyControlState();
        }

        public void Exit() => Application.Quit();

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

        private string TakePassword()
        {
            string value = password.text;
            password.text = "";
            return value;
        }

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

        private void ApplyControlState()
        {
            bool available = CanOpenSettings && !settingsOpen;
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

        private void SetDeleteConfirmation(bool value)
        {
            confirmingDelete = value;
            if (deleteLabel) deleteLabel.text = value ? "Confirm delete" : "Delete account";
        }
    }
}

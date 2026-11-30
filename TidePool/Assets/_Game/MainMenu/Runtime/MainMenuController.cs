using System;
using System.Threading;
using System.Threading.Tasks;
using TidePool.Accounts;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TidePool.MainMenu
{
    [DisallowMultipleComponent]
    public sealed class MainMenuController : MonoBehaviour
    {
        private const string PoolPath = "Assets/_Game/Scenes/PoolHall_ArmLab_01.unity";

        [SerializeField] private InputField username;
        [SerializeField] private InputField password;
        [SerializeField] private InputField nickname;
        [SerializeField] private Text status;
        [SerializeField] private Text accountLabel;
        [SerializeField] private GameObject formPanel;
        [SerializeField] private GameObject accountPanel;
        [SerializeField] private Button login;
        [SerializeField] private Button register;
        [SerializeField] private Button play;
        [SerializeField] private Button saveNickname;
        [SerializeField] private Button deleteAccount;
        [SerializeField] private Button logout;

        private AccountService Accounts => AccountService.Shared;
        private CancellationTokenSource lifetime;
        private Text deleteLabel;
        private bool busy;
        private bool confirmingDelete;
        private bool loading;

        public void Configure(InputField username, InputField password, InputField nickname, Text status,
            Text accountLabel, GameObject formPanel, GameObject accountPanel, Button login, Button register,
            Button play, Button saveNickname, Button deleteAccount, Button logout)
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
            this.play = play;
            this.saveNickname = saveNickname;
            this.deleteAccount = deleteAccount;
            this.logout = logout;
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
            play.onClick.AddListener(Play);
            saveNickname.onClick.AddListener(SaveNickname);
            deleteAccount.onClick.AddListener(DeleteAccount);
            logout.onClick.AddListener(Logout);

            ShowProfile();
            status.text = Accounts.Current == null ? "Sign in or create a new account." : "Ready to enter the pool hall.";
        }

        private void OnDestroy()
        {
            if (lifetime == null) return;
            lifetime.Cancel();
            lifetime.Dispose();
        }

        private async void Login()
        {
            if (busy || Accounts.Current != null) return;
            string loginName = username.text;
            string secret = TakePassword();
            await Submit("Signing in…", "Ready to enter the pool hall.",
                token => Accounts.LoginAsync(loginName, secret, token));
        }

        private async void Register()
        {
            if (busy || Accounts.Current != null) return;
            string loginName = username.text;
            string displayName = nickname.text;
            string secret = TakePassword();
            await Submit("Creating account…", "Account created. Enter your password to sign in.",
                token => Accounts.RegisterAsync(loginName, secret, displayName, token));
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
            SetDeleteConfirmation(false);
            TakePassword();
            nickname.text = "";
            ShowProfile();
            status.text = "Signed out.";
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(username.gameObject);
        }

        private void Play()
        {
            if (busy || loading || Accounts.Current == null) return;
            int index = SceneUtility.GetBuildIndexByScenePath(PoolPath);
            if (index < 0)
            {
                status.text = "The pool hall is missing from the build.";
                return;
            }

            SetDeleteConfirmation(false);
            TakePassword();
            loading = true;
            ApplyControlState();
            status.text = "Entering the pool hall…";
            try
            {
                if (SceneManager.LoadSceneAsync(index, LoadSceneMode.Single) != null) return;
            }
            catch (InvalidOperationException)
            {
                // Keep the menu usable if the scene is unavailable.
            }
            loading = false;
            ApplyControlState();
            status.text = "The pool hall could not be opened. Try again.";
        }

        public void Exit() => Application.Quit();

        private async Task Submit(string pendingMessage, string successMessage, Func<CancellationToken, Task> request)
        {
            busy = true;
            ApplyControlState();
            status.text = pendingMessage;
            try
            {
                await request(lifetime.Token);
                if (this) status.text = successMessage;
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
            bool signedIn = profile != null;
            formPanel.SetActive(!signedIn);
            accountPanel.SetActive(signedIn);
            accountLabel.text = signedIn ? "Signed in as " + profile.Username : "Player account";
            if (signedIn)
            {
                username.text = profile.Username;
                nickname.text = profile.Nickname;
            }
            ApplyControlState();
        }

        private void ApplyControlState()
        {
            bool available = !busy && !loading;
            bool signedIn = Accounts.Current != null;
            username.interactable = available && !signedIn;
            password.interactable = available;
            nickname.interactable = available;
            login.interactable = available && !signedIn;
            register.interactable = available && !signedIn;
            play.interactable = available && signedIn;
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

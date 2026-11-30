using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace TidePool.Accounts
{
    public sealed class AccountProfile
    {
        public long Id { get; }
        public string Username { get; }
        public string Nickname { get; }

        internal AccountProfile(long id, string username, string nickname)
        {
            Id = id;
            Username = username;
            Nickname = nickname;
        }
    }

    public sealed class AccountException : Exception
    {
        internal AccountException(string message) : base(message) { }
    }

    public sealed class AccountService
    {
        private sealed class Session
        {
            internal MySqlUserStore Store { get; }
            internal AccountProfile Profile { get; }

            internal Session(MySqlUserStore store, AccountProfile profile)
            {
                Store = store;
                Profile = profile;
            }
        }

        public static AccountService Shared { get; } = new AccountService();

        private readonly object sessionLock = new object();
        private readonly SemaphoreSlim operation = new SemaphoreSlim(1, 1);
        private Session session;
        private int loginGeneration;

        public AccountProfile Current
        {
            get
            {
                lock (sessionLock)
                    return session?.Profile;
            }
        }

        public Task RegisterAsync(string username, string password, string nickname, CancellationToken token)
        {
            return RunAsync(async () =>
            {
                username = NormalizeUsername(username);
                nickname = ValidateNickname(nickname);
                if (string.IsNullOrWhiteSpace(password) || password.Length < 8 || password.Length > 128)
                    throw new AccountException("Use a password of 8 to 128 characters.");

                var store = await MySqlUserStore.FromLocalConfigurationAsync(token).ConfigureAwait(false);
                string hash = await Task.Run(() => PasswordHasher.Hash(password), token).ConfigureAwait(false);
                await store.InsertAsync(username, nickname, hash, token).ConfigureAwait(false);
            }, token);
        }

        public Task LoginAsync(string username, string password, CancellationToken token)
        {
            return RunAsync(async () =>
            {
                username = NormalizeUsername(username);
                ValidateEnteredPassword(password);
                int generation;
                lock (sessionLock)
                    generation = loginGeneration;

                var store = await MySqlUserStore.FromLocalConfigurationAsync(token).ConfigureAwait(false);
                var row = await store.FindByUsernameAsync(username, token).ConfigureAwait(false);
                bool matched = await Task.Run(() => PasswordHasher.Verify(password, row?.PasswordHash), token)
                    .ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (!matched)
                    throw new AccountException("The username or password is incorrect.");

                lock (sessionLock)
                {
                    if (generation != loginGeneration)
                        throw new AccountException("Sign-in was cancelled. Please try again.");
                    session = new Session(store, row.Profile);
                }
            }, token);
        }

        public Task UpdateNicknameAsync(string nickname, CancellationToken token)
        {
            return RunAsync(async () =>
            {
                nickname = ValidateNickname(nickname);
                var current = RequireSession();
                var profile = current.Profile;
                int updated = await current.Store.UpdateNicknameAsync(profile.Id, nickname, token).ConfigureAwait(false);
                if (updated == 0)
                {
                    ReplaceSession(current, null);
                    throw new AccountException("This account no longer exists. Sign in with another account.");
                }
                ReplaceSession(current, new Session(current.Store, new AccountProfile(profile.Id, profile.Username, nickname)));
            }, token);
        }

        public Task DeleteAsync(string password, CancellationToken token)
        {
            return RunAsync(async () =>
            {
                ValidateEnteredPassword(password);
                var current = RequireSession();
                var row = await current.Store.FindByIdAsync(current.Profile.Id, token).ConfigureAwait(false);
                if (row == null)
                {
                    ReplaceSession(current, null);
                    throw new AccountException("This account no longer exists. Sign in with another account.");
                }

                bool matched = await Task.Run(() => PasswordHasher.Verify(password, row.PasswordHash), token)
                    .ConfigureAwait(false);
                if (!matched)
                    throw new AccountException("The password is incorrect.");
                if (!ReferenceEquals(current, RequireSession()))
                    throw new AccountException("Deletion was cancelled. Please sign in again.");

                int deleted = await current.Store.DeleteAsync(current.Profile.Id, row.PasswordHash, token).ConfigureAwait(false);
                if (deleted == 0)
                    throw new AccountException("The account changed. Sign in again before retrying.");
                ReplaceSession(current, null);
            }, token);
        }

        public void Logout()
        {
            lock (sessionLock)
            {
                loginGeneration++;
                session = null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlaySession() => Shared.Logout();

        private Session RequireSession()
        {
            lock (sessionLock)
                return session ?? throw new AccountException("Please sign in first.");
        }

        private void ReplaceSession(Session previous, Session next)
        {
            lock (sessionLock)
            {
                if (ReferenceEquals(session, previous))
                    session = next;
            }
        }

        private async Task RunAsync(Func<Task> request, CancellationToken token)
        {
            if (!await operation.WaitAsync(0, token).ConfigureAwait(false))
                throw new AccountException("An account request is still in progress.");
            try
            {
                await request().ConfigureAwait(false);
            }
            finally
            {
                operation.Release();
            }
        }

        private static string NormalizeUsername(string username)
        {
            const string invalid = "Use 3 to 32 letters, digits, or underscores for the username.";
            username = username?.Trim();
            if (username == null || username.Length < 3 || username.Length > 32)
                throw new AccountException(invalid);
            foreach (char character in username)
            {
                if ((character < 'a' || character > 'z') && (character < 'A' || character > 'Z') &&
                    (character < '0' || character > '9') && character != '_')
                    throw new AccountException(invalid);
            }
            return username.ToLowerInvariant();
        }

        private static string ValidateNickname(string nickname)
        {
            const string invalid = "Use 1 to 48 displayable characters for the nickname.";
            nickname = nickname?.Trim();
            if (string.IsNullOrEmpty(nickname) || nickname.Length > 48)
                throw new AccountException(invalid);
            foreach (char character in nickname)
            {
                if (char.IsControl(character))
                    throw new AccountException(invalid);
            }
            return nickname;
        }

        private static void ValidateEnteredPassword(string password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length > 128)
                throw new AccountException("Enter a valid password.");
        }
    }
}

using System;
using System.Data;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MySqlConnector;
using UnityEngine;

namespace TidePool.Accounts
{
    internal sealed class MySqlUserStore
    {
        internal sealed class UserRecord
        {
            internal AccountProfile Profile { get; }
            internal string PasswordHash { get; }

            internal UserRecord(AccountProfile profile, string passwordHash)
            {
                Profile = profile;
                PasswordHash = passwordHash;
            }
        }

        [Serializable]
        private sealed class Configuration
        {
            public string host = null;
            public int port = 0;
            public string database = null;
            public string user = null;
            public string password = null;
        }

        private const string SelectUser = "SELECT id, username, nickname, password_hash FROM users WHERE ";
        private readonly string connectionString;

        private MySqlUserStore(string connectionString)
        {
            this.connectionString = connectionString;
        }

        internal static async Task<MySqlUserStore> FromLocalConfigurationAsync(CancellationToken token)
        {
            string path = Environment.GetEnvironmentVariable("TIDEPOOL_MYSQL_CONFIG");
            if (string.IsNullOrWhiteSpace(path))
                path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TidePool", "mysql.json");

            Configuration config;
            try
            {
                string json = await File.ReadAllTextAsync(path, token).ConfigureAwait(false);
                config = JsonUtility.FromJson<Configuration>(json);
            }
            catch (FileNotFoundException)
            {
                throw new AccountException("The local MySQL connection has not been configured.");
            }
            catch (DirectoryNotFoundException)
            {
                throw new AccountException("The local MySQL connection has not been configured.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                throw new AccountException("Check that the local MySQL settings file is readable and contains valid JSON.");
            }

            if (config == null || string.IsNullOrWhiteSpace(config.database) ||
                string.IsNullOrWhiteSpace(config.user) || string.IsNullOrEmpty(config.password) ||
                config.port < 0 || config.port > 65535)
                throw new AccountException("Check the database name, credentials, and port in the local MySQL settings.");

            string host = config.host?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(host) || host == "localhost")
                host = "127.0.0.1";
            if (host != "127.0.0.1" && host != "::1")
                throw new AccountException("This demo connects only to MySQL on this computer.");

            var builder = new MySqlConnectionStringBuilder
            {
                Server = host,
                Port = config.port == 0 ? 3317u : (uint)config.port,
                Database = config.database,
                UserID = config.user,
                Password = config.password,
                // Required encrypts loopback traffic and accepts MySQL's locally generated certificate.
                SslMode = MySqlSslMode.Required,
                TlsVersion = "TLSv1.2", // Unity's Windows Mono handshake needs TLS 1.2 with MySQL 8.4.
                ConnectionTimeout = 4,
                DefaultCommandTimeout = 5,
                CancellationTimeout = 2,
                UseAffectedRows = false,
            };
            return new MySqlUserStore(builder.ConnectionString);
        }

        internal Task<int> InsertAsync(string username, string nickname, string passwordHash, CancellationToken token)
        {
            return ExecuteAsync(
                "INSERT INTO users (username, nickname, password_hash) VALUES (@username, @nickname, @hash)",
                p =>
                {
                    p.AddWithValue("@username", username);
                    p.AddWithValue("@nickname", nickname);
                    p.AddWithValue("@hash", passwordHash);
                },
                (command, cancellation) => command.ExecuteNonQueryAsync(cancellation), token);
        }

        internal Task<UserRecord> FindByUsernameAsync(string username, CancellationToken token)
        {
            return FindAsync("username = @username", "@username", username, token);
        }

        internal Task<UserRecord> FindByIdAsync(long id, CancellationToken token)
        {
            return FindAsync("id = @id", "@id", id, token);
        }

        internal Task<int> UpdateNicknameAsync(long id, string nickname, CancellationToken token)
        {
            return ExecuteAsync("UPDATE users SET nickname = @nickname WHERE id = @id",
                p =>
                {
                    p.AddWithValue("@nickname", nickname);
                    p.AddWithValue("@id", id);
                },
                (command, cancellation) => command.ExecuteNonQueryAsync(cancellation), token);
        }

        internal Task<int> DeleteAsync(long id, string expectedHash, CancellationToken token)
        {
            return ExecuteAsync("DELETE FROM users WHERE id = @id AND password_hash = @hash",
                p =>
                {
                    p.AddWithValue("@id", id);
                    p.AddWithValue("@hash", expectedHash);
                },
                (command, cancellation) => command.ExecuteNonQueryAsync(cancellation), token);
        }

        private Task<UserRecord> FindAsync(string filter, string parameter, object value, CancellationToken token)
        {
            return ExecuteAsync(SelectUser + filter, p => p.AddWithValue(parameter, value),
                async (command, cancellation) =>
                {
                    using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellation).ConfigureAwait(false);
                    if (!await reader.ReadAsync(cancellation).ConfigureAwait(false))
                        return null;

                    var profile = new AccountProfile(reader.GetInt64(0), reader.GetString(1), reader.GetString(2));
                    return new UserRecord(profile, reader.GetString(3));
                }, token);
        }

        private async Task<T> ExecuteAsync<T>(string sql, Action<MySqlParameterCollection> bind,
            Func<MySqlCommand, CancellationToken, Task<T>> operation, CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(12));
            try
            {
                using var connection = new MySqlConnection(connectionString);
                await connection.OpenAsync(timeout.Token).ConfigureAwait(false);
                using var command = new MySqlCommand(sql, connection);
                bind(command.Parameters);
                return await operation(command, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                throw new AccountException("The database request timed out. Please try again.");
            }
            catch (MySqlException e)
            {
                token.ThrowIfCancellationRequested();
                throw new AccountException(e.ErrorCode switch
                {
                    MySqlErrorCode.DuplicateKeyEntry => "That username is already registered.",
                    MySqlErrorCode.CommandTimeoutExpired => "The database request timed out. Please try again.",
                    MySqlErrorCode.AccessDenied or MySqlErrorCode.DatabaseAccessDenied => "MySQL rejected the connection. Check the local database credentials.",
                    MySqlErrorCode.UnknownDatabase or MySqlErrorCode.NoSuchTable => "The account database has not been initialized.",
                    MySqlErrorCode.TableAccessDenied => "The database user lacks permission to access the accounts table.",
                    _ => "The local database is unavailable. Check that MySQL is running and try again.",
                });
            }
        }
    }
}

using System;
using System.Globalization;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace Zelda.Client
{
    /// <summary>外围 HTTPS 请求与当前内存会话，由客户端启动入口持有。</summary>
    public sealed partial class LobbyClient : IDisposable
    {
        public const string DefaultBaseUrl = "https://47.122.106.128:5288";

        private readonly string baseUrl;
        private readonly int timeoutSeconds;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly CancellationToken lifetimeToken;
        private bool disposed;

        public LobbySession Session { get; private set; }

        public LobbyClient(string baseUrl = DefaultBaseUrl, int timeoutSeconds = 15)
        {
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri address)
                || address.Scheme != Uri.UriSchemeHttps || string.IsNullOrEmpty(address.Host)
                || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
                throw new ArgumentException("外围服地址必须是无凭据、查询参数和片段的 HTTPS 地址。", nameof(baseUrl));
            if (timeoutSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));

            this.baseUrl = address.AbsoluteUri.TrimEnd('/');
            this.timeoutSeconds = timeoutSeconds;
            lifetimeToken = lifetime.Token;
        }

        public async UniTask<LobbyAccount> RegisterAsync(string username, string password,
            CancellationToken cancellationToken = default)
        {
            try
            {
                string json = await SendAsync("/auth/register", "POST", 201,
                    new AuthRequest { username = username, password = password }, null, cancellationToken);
                return ReadAccount(json);
            }
            catch (LobbyApiException error) when (error.StatusCode == 0 || error.StatusCode >= 500)
            {
                throw new LobbyApiException(error.StatusCode, error.Code,
                    "注册结果未知，请用相同账号和密码尝试登录，或稍后重试。", error.RetryAfterSeconds);
            }
        }

        public async UniTask<LobbySession> LoginAsync(string username, string password,
            CancellationToken cancellationToken = default)
        {
            string json = await SendAsync("/auth/login", "POST", 200,
                new AuthRequest { username = username, password = password }, null, cancellationToken);
            LobbySession session = ReadJson<LobbySession>(json);
            if (session == null || session.accountId <= 0 || string.IsNullOrWhiteSpace(session.username)
                || string.IsNullOrWhiteSpace(session.accessToken)
                || !DateTimeOffset.TryParse(session.expiresAtUtc, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTimeOffset expiresAt) || expiresAt.Offset != TimeSpan.Zero)
                throw InvalidResponse();

            lifetimeToken.ThrowIfCancellationRequested();
            cancellationToken.ThrowIfCancellationRequested();
            Session = session;
            return session;
        }

        public async UniTask<LobbyAccount> GetMeAsync(CancellationToken cancellationToken = default)
        {
            LobbySession session = RequireSession();
            string json = await SendAsync("/auth/me", "GET", 200, null, session.accessToken, cancellationToken);
            return ReadAccount(json);
        }

        public async UniTask LogoutAsync(CancellationToken cancellationToken = default)
        {
            LobbySession session = RequireSession();
            await SendAsync("/auth/logout", "POST", 204, null, session.accessToken, cancellationToken);
            if (ReferenceEquals(Session, session)) Session = null;
        }

        private async UniTask<string> SendAsync(string path, string method, long expectedStatus,
            object body, string accessToken, CancellationToken cancellationToken)
        {
            if (disposed) throw new ObjectDisposedException(nameof(LobbyClient));
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetimeToken, cancellationToken))
            using (var request = new UnityWebRequest(baseUrl + path, method))
            {
                linked.Token.ThrowIfCancellationRequested();
                request.timeout = timeoutSeconds;
                request.redirectLimit = 0;
                request.downloadHandler = new DownloadHandlerBuffer();
                if (body != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                if (accessToken != null) request.SetRequestHeader("Authorization", "Bearer " + accessToken);

                try
                {
                    await request.SendWebRequest().WithCancellation(linked.Token);
                }
                catch (UnityWebRequestException)
                {
                    // UniTask 也会为 HTTP 400/401 等抛出异常；继续读取约定的 ProblemDetails。
                }

                linked.Token.ThrowIfCancellationRequested();
                if (request.result == UnityWebRequest.Result.ConnectionError)
                    throw new LobbyApiException(0, "network_error", "网络连接失败或请求超时，请检查网络后重试。");
                if (request.result == UnityWebRequest.Result.DataProcessingError) throw InvalidResponse();
                if (request.responseCode != expectedStatus)
                {
                    if (request.responseCode == 401 && accessToken != null && Session?.accessToken == accessToken)
                        Session = null;
                    throw ReadProblem(request, path);
                }
                if (expectedStatus == 204) return string.Empty;

                string contentType = request.GetResponseHeader("Content-Type") ?? string.Empty;
                if (!contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
                    throw InvalidResponse();
                return request.downloadHandler.text;
            }
        }

        private LobbySession RequireSession()
        {
            if (disposed) throw new ObjectDisposedException(nameof(LobbyClient));
            return Session ?? throw new LobbyApiException(401, "unauthorized", "请先登录。");
        }

        private static LobbyAccount ReadAccount(string json)
        {
            LobbyAccount account = ReadJson<LobbyAccount>(json);
            if (account == null || account.accountId <= 0 || string.IsNullOrWhiteSpace(account.username))
                throw InvalidResponse();
            return account;
        }

        private static T ReadJson<T>(string json)
        {
            try
            {
                // HTTP DTO 有可空嵌套对象；JsonUtility 会将 room:null 变成空对象。
                return JsonConvert.DeserializeObject<T>(json);
            }
            catch (JsonException)
            {
                throw InvalidResponse();
            }
        }

        private static LobbyApiException ReadProblem(UnityWebRequest request, string path)
        {
            long status = request.responseCode;
            string code;
            string message;
            switch (status)
            {
                case 400: code = "validation_failed"; message = "请求参数不合法，请检查输入。"; break;
                case 401:
                    code = path == "/auth/login" ? "invalid_credentials" : "unauthorized";
                    message = path == "/auth/login" ? "账号或密码错误。" : "登录已失效，请重新登录。";
                    break;
                case 403: code = "forbidden"; message = "当前账号没有执行此操作的权限。"; break;
                case 404: code = "not_found"; message = "请求的房间或资源不存在，请刷新后重试。"; break;
                case 409:
                    code = path == "/auth/register" ? "account_exists" : "conflict";
                    message = path == "/auth/register"
                        ? "账号已存在，请使用其他账号，或返回登录。"
                        : "房间状态已变化，请刷新后重试。";
                    break;
                case 429: code = "rate_limited"; message = "请求过于频繁，请稍后重试。"; break;
                case 503: code = "service_unavailable"; message = "服务暂不可用，请稍后重试。"; break;
                case 500: code = "internal_error"; message = "服务器暂时无法完成请求，请稍后重试。"; break;
                default: code = "http_error"; message = "暂时无法完成请求，请稍后重试。"; break;
            }

            string contentType = request.GetResponseHeader("Content-Type") ?? string.Empty;
            if (contentType.StartsWith("application/problem+json", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Problem problem = JsonUtility.FromJson<Problem>(request.downloadHandler.text);
                    if (problem != null && !string.IsNullOrWhiteSpace(problem.code))
                    {
                        code = problem.code;
                        if (!string.IsNullOrWhiteSpace(problem.title))
                        {
                            message = problem.title;
                            if (!string.IsNullOrWhiteSpace(problem.detail) && problem.detail != problem.title)
                                message += "\n" + problem.detail;
                        }
                        else if (!string.IsNullOrWhiteSpace(problem.detail)) message = problem.detail;
                    }
                }
                catch (ArgumentException)
                {
                    // 非协议响应只显示客户端安全提示，不展示 HTML 或原始异常。
                }
            }
            int.TryParse(request.GetResponseHeader("Retry-After"), NumberStyles.None,
                CultureInfo.InvariantCulture, out int retryAfter);
            return new LobbyApiException(status, code, message, Math.Max(0, retryAfter));
        }

        private static LobbyApiException InvalidResponse() =>
            new LobbyApiException(502, "invalid_response", "服务器响应异常，请稍后重试。");

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            lifetime.Cancel();
            lifetime.Dispose();
            Session = null;
        }

        [Serializable]
        private sealed class AuthRequest
        {
            public string username;
            public string password;
        }

        [Serializable]
        private sealed class Problem
        {
            public string code = string.Empty;
            public string title = string.Empty;
            public string detail = string.Empty;
        }
    }

    [Serializable]
    public sealed class LobbyAccount
    {
        public long accountId;
        public string username;
    }

    [Serializable]
    public sealed class LobbySession
    {
        public long accountId;
        public string username;
        public string accessToken;
        public string expiresAtUtc;
    }

    public sealed class LobbyApiException : Exception
    {
        public long StatusCode { get; }
        public string Code { get; }
        public int RetryAfterSeconds { get; }

        public LobbyApiException(long statusCode, string code, string message, int retryAfterSeconds = 0)
            : base(message)
        {
            StatusCode = statusCode;
            Code = code;
            RetryAfterSeconds = retryAfterSeconds;
        }
    }
}

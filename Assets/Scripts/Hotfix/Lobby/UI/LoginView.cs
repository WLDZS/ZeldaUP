using System;
using System.Threading;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Zelda.Client
{
    /// <summary>账号表单、本地校验与外围账号请求的交互反馈。</summary>
    [DisallowMultipleComponent]
    public sealed class LoginView : MonoBehaviour
    {
        [SerializeField] private TMP_InputField usernameInput;
        [SerializeField] private TMP_InputField passwordInput;
        [SerializeField] private UnityEngine.UI.Button loginButton;
        [SerializeField] private TMP_Text feedback;
        [SerializeField] private GameObject loginForm;
        [SerializeField] private GameObject registrationForm;
        [SerializeField] private UnityEngine.UI.Button openRegistrationButton;
        [SerializeField] private UnityEngine.UI.Button backToLoginButton;
        [SerializeField] private TMP_InputField registerUsernameInput;
        [SerializeField] private TMP_InputField registerPasswordInput;
        [SerializeField] private TMP_InputField confirmPasswordInput;
        [SerializeField] private UnityEngine.UI.Button registerButton;
        [SerializeField] private TMP_Text registerFeedback;

        private ClientGameFlow flow;
        private LobbyClient lobby;
        private Func<UniTask> enterLobby;
        private CancellationTokenSource bindingLifetime;
        private TMP_Text loginButtonLabel;
        private TMP_Text registrationButtonLabel;
        private string loginCaption;
        private string registrationCaption;
        private bool busy;
        private readonly MobileKeyboardAvoider keyboard = new MobileKeyboardAvoider();

        private void Start()
        {
            if (flow == null && ClientBootstrap.Instance == null)
                SceneManager.LoadSceneAsync(SceneUtility.GetBuildIndexByScenePath(ClientContent.BootScenePath));
        }

        public void Bind(ClientGameFlow gameFlow, LobbyClient lobbyClient, Func<UniTask> enterLobby)
        {
            if (gameFlow == null) throw new ArgumentNullException(nameof(gameFlow));
            if (lobbyClient == null) throw new ArgumentNullException(nameof(lobbyClient));
            if (enterLobby == null) throw new ArgumentNullException(nameof(enterLobby));
            if (usernameInput == null || passwordInput == null || loginButton == null || feedback == null
                || loginForm == null || registrationForm == null || openRegistrationButton == null
                || backToLoginButton == null || registerUsernameInput == null || registerPasswordInput == null
                || confirmPasswordInput == null || registerButton == null || registerFeedback == null)
                throw new InvalidOperationException("登录界面必须绑定登录与注册表单。");
            var primaryLabel = loginButton.GetComponentInChildren<TMP_Text>(true);
            var secondaryLabel = openRegistrationButton.GetComponentInChildren<TMP_Text>(true);
            if (primaryLabel == null || secondaryLabel == null)
                throw new InvalidOperationException("账号操作按钮必须绑定文字标签。");
            if (ReferenceEquals(flow, gameFlow) && ReferenceEquals(lobby, lobbyClient)) return;

            Unbind();
            if (Application.isMobilePlatform)
            {
                usernameInput.restoreOriginalTextOnEscape = passwordInput.restoreOriginalTextOnEscape =
                    registerUsernameInput.restoreOriginalTextOnEscape = registerPasswordInput.restoreOriginalTextOnEscape =
                    confirmPasswordInput.restoreOriginalTextOnEscape = false;
            }
            flow = gameFlow;
            lobby = lobbyClient;
            this.enterLobby = enterLobby;
            bindingLifetime = new CancellationTokenSource();
            loginButtonLabel = primaryLabel;
            registrationButtonLabel = secondaryLabel;
            loginCaption = primaryLabel.text;
            registrationCaption = secondaryLabel.text;
            flow.StageChanged += OnStageChanged;
            loginButton.onClick.AddListener(Submit);
            openRegistrationButton.onClick.AddListener(OpenRegistration);
            backToLoginButton.onClick.AddListener(BackToLogin);
            registerButton.onClick.AddListener(SubmitRegistration);
            ResetForm();
        }

        public void Unbind()
        {
            if (flow == null) return;
            keyboard.Restore();
            bindingLifetime.Cancel();
            bindingLifetime.Dispose();
            flow.StageChanged -= OnStageChanged;
            if (loginButton != null) loginButton.onClick.RemoveListener(Submit);
            if (openRegistrationButton != null) openRegistrationButton.onClick.RemoveListener(OpenRegistration);
            if (backToLoginButton != null) backToLoginButton.onClick.RemoveListener(BackToLogin);
            if (registerButton != null) registerButton.onClick.RemoveListener(SubmitRegistration);
            if (loginButtonLabel != null) loginButtonLabel.text = loginCaption;
            if (registrationButtonLabel != null) registrationButtonLabel.text = registrationCaption;
            flow = null;
            lobby = null;
            enterLobby = null;
            busy = false;
            SetInteractable(false);
        }

        private bool CanSubmit => flow != null && flow.Stage == ClientStage.Login && !busy;

        private void OnStageChanged(ClientStage previous, ClientStage current) => ResetForm();

        private void ResetForm()
        {
            ShowRegistration(false);
            Refresh(true);
        }

        private void Refresh(bool resetFeedback = false)
        {
            bool loginStage = flow.Stage == ClientStage.Login;
            bool authenticated = lobby.Session != null;
            bool available = loginStage && !busy;
            SetInteractable(available);
            usernameInput.interactable = passwordInput.interactable = available && !authenticated;
            loginButtonLabel.text = authenticated ? "进入大厅" : loginCaption;
            registrationButtonLabel.text = authenticated ? "退出登录" : registrationCaption;
            if (resetFeedback)
                feedback.text = registerFeedback.text = string.Empty;
        }

        private void SetInteractable(bool value)
        {
            if (usernameInput != null) usernameInput.interactable = value;
            if (passwordInput != null) passwordInput.interactable = value;
            if (loginButton != null) loginButton.interactable = value;
            if (openRegistrationButton != null) openRegistrationButton.interactable = value;
            if (backToLoginButton != null) backToLoginButton.interactable = value;
            if (registerUsernameInput != null) registerUsernameInput.interactable = value;
            if (registerPasswordInput != null) registerPasswordInput.interactable = value;
            if (confirmPasswordInput != null) confirmPasswordInput.interactable = value;
            if (registerButton != null) registerButton.interactable = value;
        }

        private void OpenRegistration()
        {
            if (!CanSubmit) return;
            if (lobby.Session != null)
            {
                ExecuteAsync(async token =>
                {
                    await lobby.LogoutAsync(token);
                    passwordInput.text = string.Empty;
                    feedback.text = "已退出登录。";
                }, feedback, "正在退出登录…").Forget();
                return;
            }
            registerUsernameInput.text = usernameInput.text;
            ShowRegistration(true);
            Refresh(true);
        }

        private void BackToLogin()
        {
            if (!CanSubmit) return;
            usernameInput.text = registerUsernameInput.text;
            ShowRegistration(false);
            Refresh(true);
        }

        private void ShowRegistration(bool value)
        {
            keyboard.Restore();
            usernameInput.DeactivateInputField();
            passwordInput.DeactivateInputField();
            registerUsernameInput.DeactivateInputField();
            registerPasswordInput.DeactivateInputField();
            confirmPasswordInput.DeactivateInputField();
            passwordInput.text = registerPasswordInput.text = confirmPasswordInput.text = string.Empty;
            loginForm.SetActive(!value);
            registrationForm.SetActive(value);
        }

        private void LateUpdate()
        {
            if (Application.isMobilePlatform && flow != null)
                keyboard.Update(loginForm.activeSelf ? loginForm : registrationForm);
        }

        private void OnDisable() => keyboard.Restore();

        private void OnApplicationPause(bool paused)
        {
            if (paused) keyboard.Restore();
        }

        private void SubmitRegistration()
        {
            if (!CanSubmit) return;
            if (!Regex.IsMatch(registerUsernameInput.text, @"\A[A-Za-z0-9_]{3,32}\z"))
            {
                registerFeedback.text = "账号为3-32位字母、数字或下划线。";
                registerUsernameInput.ActivateInputField();
                return;
            }
            string password = registerPasswordInput.text;
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8 || password.Length > 128)
            {
                registerFeedback.text = "密码为8-128位且不能全为空白。";
                registerPasswordInput.ActivateInputField();
                return;
            }
            if (string.IsNullOrEmpty(confirmPasswordInput.text))
            {
                registerFeedback.text = "请再次输入密码。";
                confirmPasswordInput.ActivateInputField();
                return;
            }
            if (!string.Equals(password, confirmPasswordInput.text, StringComparison.Ordinal))
            {
                registerFeedback.text = "两次输入的密码不一致。";
                confirmPasswordInput.ActivateInputField();
                return;
            }

            string username = registerUsernameInput.text;
            ExecuteAsync(async token =>
            {
                var account = await lobby.RegisterAsync(username, password, token);
                usernameInput.text = account.username;
                ShowRegistration(false);
                feedback.text = "注册成功，请登录。";
            }, registerFeedback, "正在注册…").Forget();
        }

        private void Submit()
        {
            if (!CanSubmit) return;
            if (lobby.Session != null)
            {
                ExecuteAsync(_ => enterLobby(), feedback, "正在进入大厅…").Forget();
                return;
            }
            if (string.IsNullOrWhiteSpace(usernameInput.text))
            {
                feedback.text = "请输入账号。";
                usernameInput.ActivateInputField();
                return;
            }
            if (string.IsNullOrEmpty(passwordInput.text))
            {
                feedback.text = "请输入密码。";
                passwordInput.ActivateInputField();
                return;
            }

            string username = usernameInput.text;
            string password = passwordInput.text;
            ExecuteAsync(async token =>
            {
                var session = await lobby.LoginAsync(username, password, token);
                usernameInput.text = session.username;
                passwordInput.text = string.Empty;
                feedback.text = "正在进入大厅…";
                await enterLobby();
            }, feedback, "正在登录…").Forget();
        }

        private async UniTask ExecuteAsync(Func<CancellationToken, UniTask> action, TMP_Text response, string pending)
        {
            CancellationToken token = bindingLifetime.Token;
            busy = true;
            Refresh();
            response.text = pending;
            try
            {
                await action(token);
            }
            catch (OperationCanceledException)
            {
                // 界面解绑时取消请求，不再更新已释放或重新绑定的界面。
            }
            catch (Exception error)
            {
                if (token.IsCancellationRequested) return;
                if (error is LobbyApiException apiError)
                {
                    response.text = apiError.RetryAfterSeconds > 0
                        ? "请求过于频繁，请等待 " + apiError.RetryAfterSeconds + " 秒后重试。"
                        : apiError.Message;
                }
                else
                {
                    response.text = "暂时无法完成操作，请稍后重试。";
                    Debug.LogError("账号操作异常：" + error.GetType().Name, this);
                }
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    busy = false;
                    Refresh();
                }
            }
        }

        public void ShowMessage(string message) => feedback.text = message;

        private void OnDestroy() => Unbind();
    }
}

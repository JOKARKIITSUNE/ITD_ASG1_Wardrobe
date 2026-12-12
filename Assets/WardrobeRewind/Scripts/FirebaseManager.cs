using System;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using UnityEngine;

/// <summary>Initializes Firebase, exposes authentication actions, and reports useful status.</summary>
public class FirebaseManager : MonoBehaviour
{
    public static FirebaseManager Instance { get; private set; }

    public FirebaseAuth Auth { get; private set; }
    public FirebaseDatabase Database { get; private set; }
    public FirebaseUser CurrentUser => Auth?.CurrentUser;
    public string UserId => CurrentUser?.UserId;
    public bool FirebaseInitialized { get; private set; }
    public bool HasCompletedAuthInitialization { get; private set; }
    public FirebaseUser InitialUser { get; private set; }
    public bool IsDatabaseReady => FirebaseInitialized && Database != null;
    public bool IsSignedIn => CurrentUser != null;
    // Gen-AI (Claude): true for Play as Guest (anonymous) accounts
    public bool IsGuest => CurrentUser != null && CurrentUser.IsAnonymous;
    public string LastError { get; private set; }

    [Header("Firebase Realtime Database")]
    [SerializeField, Tooltip("Paste the Realtime Database URL from Firebase Console.")]
    private string realtimeDatabaseUrl;

    [SerializeField, Tooltip("Enable only when this app needs offline database caching.")]
    private bool enableOfflinePersistence;

    public event Action<string> StatusChanged;
    public event Action<FirebaseUser> AuthStateChanged;
    public event Action<FirebaseUser> AuthInitializationCompleted;
    public event Action<string> ErrorChanged;

    private bool persistenceConfigured;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        InitializeFirebase();
    }

    private void InitializeFirebase()
    {
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                SetError("Firebase dependency check failed. See the Unity Console for details.", task.Exception);
                return;
            }
            if (task.Result != DependencyStatus.Available)
            {
                SetError("Firebase dependencies are unavailable: " + task.Result);
                return;
            }

            try
            {
                FirebaseApp app = FirebaseApp.DefaultInstance;
                Auth = FirebaseAuth.GetAuth(app);
                Auth.StateChanged += HandleAuthStateChanged;

                if (string.IsNullOrWhiteSpace(realtimeDatabaseUrl))
                {
                    FirebaseInitialized = true;
                    SetStatus("Firebase Auth is ready. Add the Realtime Database URL in the Inspector to enable cloud data.");
                    AuthStateChanged?.Invoke(CurrentUser);
                    CompleteAuthInitialization();
                    return;
                }

                Database = FirebaseDatabase.GetInstance(app, realtimeDatabaseUrl.Trim());
                if (enableOfflinePersistence && !persistenceConfigured)
                {
                    Database.SetPersistenceEnabled(true);
                    persistenceConfigured = true;
                }

                FirebaseInitialized = true;
                LastError = null;
                SetStatus("Firebase is ready. Choose guest sign-in or email sign-in.");
                AuthStateChanged?.Invoke(CurrentUser);
                CompleteAuthInitialization();
            }
            catch (Exception exception)
            {
                SetError("Firebase setup failed: " + exception.Message, exception);
            }
        });
    }

    private void CompleteAuthInitialization()
    {
        InitialUser = CurrentUser;
        HasCompletedAuthInitialization = true;
        AuthInitializationCompleted?.Invoke(InitialUser);
    }

    public async Task ContinueAsGuestAsync()
    {
        EnsureAuthReady();
        // Already a guest on this device: carry on with the same guest save
        if (CurrentUser != null && CurrentUser.IsAnonymous) return;
        // Someone is logged in with email: sign them out so the guest gets
        // their own save instead of playing on that account
        if (CurrentUser != null) Auth.SignOut();
        try
        {
            await Auth.SignInAnonymouslyAsync();
            SetStatus("Signed in as a guest.");
        }
        catch (Exception exception) { throw ReportAuthError("Guest sign-in", exception); }
    }

    /// <summary>Creates an email account, or links email/password to the current guest UID.</summary>
    public async Task RegisterOrUpgradeGuestAsync(string email, string password)
    {
        EnsureAuthReady();
        ValidateCredentials(email, password);
        try
        {
            FirebaseUser user = CurrentUser;
            if (user != null && user.IsAnonymous)
                await user.LinkWithCredentialAsync(EmailAuthProvider.GetCredential(email.Trim(), password));
            else
                await Auth.CreateUserWithEmailAndPasswordAsync(email.Trim(), password);
            SetStatus("Email account is ready.");
        }
        catch (Exception exception) { throw ReportAuthError("Account creation", exception); }
    }

    public async Task SignInWithEmailAsync(string email, string password)
    {
        EnsureAuthReady();
        ValidateCredentials(email, password, checkPasswordLength: false);
        try
        {
            await Auth.SignInWithEmailAndPasswordAsync(email.Trim(), password);
            SetStatus("Signed in.");
        }
        catch (Exception exception) { throw ReportAuthError("Sign-in", exception); }
    }

    public async Task SendPasswordResetEmailAsync(string email)
    {
        EnsureAuthReady();
        if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException("Enter your email address.");
        try
        {
            await Auth.SendPasswordResetEmailAsync(email.Trim());
            SetStatus("Password reset email sent.");
        }
        catch (Exception exception) { throw ReportAuthError("Password reset", exception); }
    }

    public void SignOut()
    {
        EnsureAuthReady();
        Auth.SignOut();
        SetStatus("Signed out.");
    }

    private void HandleAuthStateChanged(object sender, EventArgs args)
    {
        AuthStateChanged?.Invoke(CurrentUser);
        if (CurrentUser != null)
            Debug.Log("Firebase user active: " + UserId, this);
    }

    private void EnsureAuthReady()
    {
        if (!FirebaseInitialized || Auth == null)
            throw new InvalidOperationException("Firebase Auth is still initializing. Try again in a moment.");
    }

    private static void ValidateCredentials(string email, string password, bool checkPasswordLength = true)
    {
        if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException("Enter your email address.");
        if (password == null || (checkPasswordLength && password.Length < 6))
            throw new ArgumentException("Password must be at least 6 characters.");
    }

    private Exception ReportAuthError(string action, Exception exception)
    {
        string message = action + " failed: " + FriendlyAuthError(exception);
        SetError(message, exception);
        return new InvalidOperationException(message, exception);
    }

    private static string FriendlyAuthError(Exception exception)
    {
        FirebaseException firebaseException = exception as FirebaseException;
        AggregateException aggregate = exception as AggregateException;
        if (firebaseException == null && aggregate != null)
            firebaseException = aggregate.Flatten().InnerException as FirebaseException;
        if (firebaseException == null) return exception.GetBaseException().Message;

        switch ((AuthError)firebaseException.ErrorCode)
        {
            case AuthError.InvalidEmail: return "That email address is not valid.";
            case AuthError.WeakPassword: return "Choose a stronger password (at least 6 characters).";
            case AuthError.EmailAlreadyInUse: return "An account already uses that email. Try signing in.";
            case AuthError.WrongPassword: return "The password is incorrect.";
            case AuthError.UserNotFound: return "No account was found for that email.";
            case AuthError.NetworkRequestFailed: return "Network connection failed. Check your internet and retry.";
            case AuthError.TooManyRequests: return "Too many attempts. Wait a bit and try again.";
            case AuthError.OperationNotAllowed: return "Enable this sign-in method in Firebase Console.";
            case AuthError.UserDisabled: return "This account is disabled.";
            default: return exception.GetBaseException().Message;
        }
    }

    private void SetStatus(string message)
    {
        Debug.Log(message, this);
        StatusChanged?.Invoke(message);
    }

    private void SetError(string message, Exception exception = null)
    {
        LastError = message;
        if (exception != null) Debug.LogException(exception, this);
        Debug.LogError(message, this);
        ErrorChanged?.Invoke(message);
        StatusChanged?.Invoke(message);
    }

    private void OnDestroy()
    {
        if (Auth != null) Auth.StateChanged -= HandleAuthStateChanged;
        if (Instance == this) Instance = null;
    }
}

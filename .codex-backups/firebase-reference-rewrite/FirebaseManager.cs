using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using System;
using UnityEngine;

public class FirebaseManager : MonoBehaviour
{
    public static FirebaseManager Instance { get; private set; }

    public FirebaseAuth Auth { get; private set; }
    public FirebaseDatabase Database { get; private set; }
    public string UserId => Auth?.CurrentUser?.UserId;
    public bool IsReady { get; private set; }
    public string LastError { get; private set; }

    [Header("Firebase Realtime Database")]
    [Tooltip("Copy the URL shown on the Realtime Database page in Firebase Console.")]
    [SerializeField] private string realtimeDatabaseUrl;

    public event Action<bool, string> InitializationChanged;

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        FirebaseApp.CheckAndFixDependenciesAsync()
            .ContinueWithOnMainThread(checkTask =>
            {
                if (checkTask.IsCanceled || checkTask.IsFaulted)
                {
                    SetFailed("Firebase dependency check failed: " + checkTask.Exception);
                    return;
                }

                if (checkTask.Result != DependencyStatus.Available)
                {
                    SetFailed("Firebase dependencies are unavailable: " + checkTask.Result);
                    return;
                }

                Auth = FirebaseAuth.DefaultInstance;
                if (string.IsNullOrWhiteSpace(realtimeDatabaseUrl))
                {
                    SetFailed("Paste your Realtime Database URL into Firebase Manager in the Inspector.");
                    return;
                }

                try
                {
                    Database = FirebaseDatabase.GetInstance(
                        FirebaseApp.DefaultInstance,
                        realtimeDatabaseUrl.Trim());
                }
                catch (Exception exception)
                {
                    SetFailed("Could not connect to the Realtime Database URL: " + exception.Message);
                    return;
                }

                if (Auth.CurrentUser != null)
                {
                    SetReady("Firebase ready. User: " + UserId);
                    return;
                }

                Auth.SignInAnonymouslyAsync()
                    .ContinueWithOnMainThread(signInTask =>
                    {
                        if (signInTask.IsFaulted || signInTask.IsCanceled)
                        {
                            SetFailed("Guest sign-in failed: " + signInTask.Exception);
                            return;
                        }

                        SetReady("Guest signed in. User: " + UserId);
                    });
            });
    }

    private void SetReady(string message)
    {
        IsReady = true;
        LastError = null;
        Debug.Log(message, this);
        InitializationChanged?.Invoke(true, message);
    }

    private void SetFailed(string message)
    {
        IsReady = false;
        LastError = message;
        Debug.LogError(message, this);
        InitializationChanged?.Invoke(false, message);
    }
}

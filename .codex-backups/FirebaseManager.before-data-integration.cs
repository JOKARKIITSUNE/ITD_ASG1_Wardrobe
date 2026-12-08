using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using UnityEngine;

public class FirebaseManager : MonoBehaviour
{
    public static FirebaseManager Instance { get; private set; }

    public FirebaseAuth Auth { get; private set; }
    public FirebaseDatabase Database { get; private set; }
    public string UserId => Auth?.CurrentUser?.UserId;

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
                if (checkTask.IsFaulted ||
                    checkTask.Result != DependencyStatus.Available)
                {
                    Debug.LogError("Firebase dependencies are unavailable.");
                    return;
                }

                Auth = FirebaseAuth.DefaultInstance;
                Database = FirebaseDatabase.DefaultInstance;

                if (Auth.CurrentUser != null)
                {
                    Debug.Log("Firebase ready. User: " + UserId);
                    return;
                }

                Auth.SignInAnonymouslyAsync()
                    .ContinueWithOnMainThread(signInTask =>
                    {
                        if (signInTask.IsFaulted || signInTask.IsCanceled)
                        {
                            Debug.LogError("Guest sign-in failed: " + signInTask.Exception);
                            return;
                        }

                        Debug.Log("Guest signed in. User: " + UserId);
                    });
            });
    }
}

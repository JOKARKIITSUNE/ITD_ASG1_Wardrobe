using System;
using System.Collections.Generic;
using Firebase.Database;
using UnityEngine;

/// <summary>
/// Listens for live challenge edits at /occasions.
/// Subscribe to OccasionsChanged from your challenge UI after Firebase is ready.
/// </summary>
public class FirebaseOccasionFeed : MonoBehaviour
{
    public event Action<List<OccasionData>> OccasionsChanged;
    public event Action<string> ListenFailed;

    private FirebaseManager manager;
    private DatabaseReference occasionsReference;
    private bool isListening;

    private void Awake()
    {
        manager = FirebaseManager.Instance;
    }

    public void StartListening()
    {
        if (isListening)
            return;

        if (manager == null)
            manager = FirebaseManager.Instance;

        if (manager == null || !manager.IsDatabaseReady || !manager.IsSignedIn || manager.Database == null)
        {
            ListenFailed?.Invoke("Firebase Database is not ready. Configure its URL and sign in first.");
            return;
        }

        occasionsReference = manager.Database.GetReference("occasions");
        occasionsReference.ValueChanged += HandleOccasionsChanged;
        isListening = true;
    }

    public void StopListening()
    {
        if (!isListening || occasionsReference == null)
            return;

        occasionsReference.ValueChanged -= HandleOccasionsChanged;
        occasionsReference = null;
        isListening = false;
    }

    private void HandleOccasionsChanged(object sender, ValueChangedEventArgs args)
    {
        if (args.DatabaseError != null)
        {
            ListenFailed?.Invoke(args.DatabaseError.Message);
            return;
        }

        List<OccasionData> occasions = new List<OccasionData>();
        foreach (DataSnapshot child in args.Snapshot.Children)
        {
            if (!child.Exists || child.GetRawJsonValue() == "null")
                continue;

            OccasionData occasion = JsonUtility.FromJson<OccasionData>(child.GetRawJsonValue());
            if (occasion == null)
                continue;

            if (string.IsNullOrWhiteSpace(occasion.cardId))
                occasion.cardId = child.Key;

            occasions.Add(occasion);
        }

        OccasionsChanged?.Invoke(occasions);
    }

    private void OnDisable()
    {
        StopListening();
    }
}

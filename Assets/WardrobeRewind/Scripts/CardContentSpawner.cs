using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class CardContentSpawner : MonoBehaviour
{
    [Serializable]
    public class CardPrefab
    {
        public string imageName;
        public GameObject prefab;
    }

    [SerializeField] private ARTrackedImageManager trackedImageManager;
    [SerializeField] private CardPrefab[] cardPrefabs;

    private readonly Dictionary<string, GameObject> prefabByImageName = new();
    private readonly Dictionary<TrackableId, GameObject> spawnedByTrackableId = new();

    private void Awake()
    {
        prefabByImageName.Clear();

        foreach (CardPrefab entry in cardPrefabs)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.imageName) || entry.prefab == null)
                continue;

            prefabByImageName[entry.imageName.Trim()] = entry.prefab;
        }
    }

    private void OnEnable()
    {
        if (trackedImageManager != null)
            trackedImageManager.trackablesChanged.AddListener(OnTrackablesChanged);
    }

    private void OnDisable()
    {
        if (trackedImageManager != null)
            trackedImageManager.trackablesChanged.RemoveListener(OnTrackablesChanged);
    }

    private void OnTrackablesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> changes)
    {
        foreach (ARTrackedImage image in changes.added)
            CreateContent(image);

        foreach (ARTrackedImage image in changes.updated)
            UpdateContent(image);

        foreach (var removed in changes.removed)
        {
            TrackableId id = removed.Key;
            if (spawnedByTrackableId.TryGetValue(id, out GameObject content))
            {
                Destroy(content);
                spawnedByTrackableId.Remove(id);
            }
        }
    }

    private void CreateContent(ARTrackedImage image)
    {
        string imageName = image.referenceImage.name;

        if (!prefabByImageName.TryGetValue(imageName, out GameObject prefab))
        {
            Debug.LogWarning($"No prefab assigned for tracked image '{imageName}'.", this);
            return;
        }

        // Parent the content to the tracked image so it follows the card.
        GameObject content = Instantiate(prefab, image.transform);
        content.transform.localPosition = Vector3.zero;
        content.transform.localRotation = Quaternion.identity;

        spawnedByTrackableId[image.trackableId] = content;
        UpdateContent(image);
    }

    private void UpdateContent(ARTrackedImage image)
    {
        if (spawnedByTrackableId.TryGetValue(image.trackableId, out GameObject content))
        {
            content.SetActive(image.trackingState == TrackingState.Tracking);
        }
    }
}

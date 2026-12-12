using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;


public class ImageTracker : MonoBehaviour
{
    [SerializeField]
    private ARTrackedImageManager trackedImageManager;

    [SerializeField]
    private GameObject[] placeablePrefabs;

    private Dictionary<string, GameObject> spawnedPrefabs = new Dictionary<string, GameObject>();

    private Dictionary<GameObject, GameObject> spawnedObjects = new Dictionary<GameObject, GameObject>();

    private string[] someArray = new string[]{"Image1", "Image2", "Image3"};

    private void Start()
    {
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.AddListener(OnImageChanged);
            SetupPrefabs();
        }
    }

    void SetupPrefabs()
    {
        foreach (GameObject prefab in placeablePrefabs)
        {
            GameObject newPrefab = Instantiate(prefab);
            newPrefab.name = prefab.name;
            newPrefab.SetActive(false);
            spawnedPrefabs.Add(prefab.name, newPrefab);
            spawnedObjects.Add(newPrefab, prefab);
        }
    }

    void OnImageChanged(ARTrackablesChangedEventArgs<ARTrackedImage> eventArgs)
    {
        foreach (ARTrackedImage trackedImage in eventArgs.added)
        {
            UpdateImage(trackedImage);
        }

        foreach (ARTrackedImage trackedImage in eventArgs.updated)
        {
            UpdateImage(trackedImage);
        }

        foreach (KeyValuePair<TrackableId, ARTrackedImage> lostObj in eventArgs.removed)
        {
            // Card removed for good: hide its content
            if (lostObj.Value != null && !string.IsNullOrEmpty(lostObj.Value.referenceImage.name) && spawnedPrefabs.TryGetValue(lostObj.Value.referenceImage.name, out GameObject content))
            {
                content.transform.SetParent(null);
                content.SetActive(false);
            }
        }
    }

    void UpdateImage(ARTrackedImage trackedImage)
    {
        // A card with no content set up (not in Placeable Prefabs): ignore it
        if (trackedImage == null || string.IsNullOrEmpty(trackedImage.referenceImage.name) || !spawnedPrefabs.ContainsKey(trackedImage.referenceImage.name))
        {
            return;
        }

        if(trackedImage != null)
        {
            // Limited = the card is just out of view, so keep its content (and the
            // buddy's clothes) where they are. Only hide it when tracking is gone.
            // (AR Foundation docs: images out of view usually go to Limited, not removed)
            if (trackedImage.trackingState == TrackingState.None)
            {
                //Disable the associated content
                spawnedPrefabs[trackedImage.referenceImage.name].transform.SetParent(null);
                spawnedPrefabs[trackedImage.referenceImage.name].SetActive(false);
            }
            else if (trackedImage.trackingState == TrackingState.Tracking)
            {
                Debug.Log(trackedImage.gameObject.name + " is being tracked.");
                //Enable the associated content
                if(spawnedPrefabs[trackedImage.referenceImage.name].transform.parent != trackedImage.transform)
                {
                    Debug.Log("Enabling associated content: " + spawnedPrefabs[trackedImage.referenceImage.name].name);
                    spawnedPrefabs[trackedImage.referenceImage.name].transform.SetParent(trackedImage.transform);
                    spawnedPrefabs[trackedImage.referenceImage.name].transform.localPosition = spawnedObjects[spawnedPrefabs[trackedImage.referenceImage.name]].transform.localPosition;
                    spawnedPrefabs[trackedImage.referenceImage.name].transform.localRotation = spawnedObjects[spawnedPrefabs[trackedImage.referenceImage.name]].transform.localRotation;

                    spawnedPrefabs[trackedImage.referenceImage.name].SetActive(true);
                }
            }
        }
    }
}

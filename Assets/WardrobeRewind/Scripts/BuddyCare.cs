// Gen-AI code (Claude, Anthropic): sits on the Home card so its buttons can
// reach the player's save (prefabs can't link to scene objects directly).
// Pet gives the buddy a little happiness.
using UnityEngine;


public class BuddyCare : MonoBehaviour
{
    // Pet button
    public void Pet()
    {
        if (CloudSave.Instance != null)
        {
            CloudSave.Instance.Pet();
        }
    }
}

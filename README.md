# ITD x DDA ASG 1

# Project by: Muhammad Zakir, Joshua Loke

# Wardrobe Rewind

Wardrobe Rewind is a mobile AR style-care game. Players raise a buddy, scan printed cards, dress the buddy in garments inspired by their own wardrobe, and complete a five-day Style Week.

## Project status

- Unity Editor: 6000.3.13f1.
- Android is the target platform; `WardrobeRewind` is enabled in the build scene list.
- AR Foundation image tracking is set up in `Assets/WardrobeRewind/Scenes/WardrobeRewind.unity` with an 11-image reference library.
- The project includes buddy and garment models, card and UI prefabs, animations, and the Style Week HUD flow.
- Firebase Unity SDK 14.2.0 and Firebase scripts are present. Firebase still needs to be connected in the scene and configured with a Realtime Database URL before cloud saves can work.

## Open and run

1. Open this folder with Unity 6000.3.13f1.
2. Open `Assets/WardrobeRewind/Scenes/WardrobeRewind.unity`.
3. In **Edit > Project Settings > XR Plug-in Management**, select Android and enable ARCore.
4. Build to an ARCore-compatible Android device. Image tracking requires the printed cards or their exact images to be visible to the camera.

## Firebase setup

The Android app ID is `DDA.ASG1.Wardrobe`. Keep it identical in **Player Settings > Android > Other Settings > Package Name** and in the Firebase Console registration. The Android Firebase configuration file belongs at `Assets/google-services.json`.

1. In Firebase Console, enable **Authentication > Anonymous**.
2. Create a **Realtime Database** in locked mode and copy its database URL.
3. In the `WardrobeRewind` scene, add a persistent GameObject named `FirebaseServices` with these components:
   - `FirebaseManager`
   - `WardrobeFirebaseData`
   - `FirebaseDemoActions` (temporary save/load buttons for setup)
4. Paste the database URL into the **Realtime Database Url** field on `FirebaseManager`.
5. Publish Realtime Database rules that restrict `/users/{uid}` to that signed-in user. Keep occasion writes disabled until a trusted admin flow is implemented.
6. Connect UI buttons to `FirebaseDemoActions.SaveStarterProfile`, `SaveSampleTop`, and `LoadAndShowSummary` to verify the connection.

`FirebaseOccasionFeed` can listen for live data at `/occasions` after Firebase initialization. Occasion administration should use a trusted backend; never put an Admin SDK service account key in the Unity app or a hosted web page.

## Main folders

- `Assets/WardrobeRewind/Cards` - the 11 distinct tracking card images.
- `Assets/WardrobeRewind/ReferenceImageLibrary.asset` - AR Foundation reference images and physical sizes.
- `Assets/WardrobeRewind/Models` and `Prefabs` - buddy and garment assets.
- `Assets/WardrobeRewind/Scenes` - the Wardrobe Rewind scene.
- `Assets/WardrobeRewind/Scripts` - AR tracking, Style Week, and Firebase scripts.
- `Assets/WardrobeRewind/UI` - interface art and assets.

## Credits

### Generative AI code assistance

- Claude (Anthropic): `WeekProgress.cs`, `SnapBackToCard.cs` and `CloudSave.cs` (creates, loads and saves the player's profile, buddy coins/Style Points and Style Week progress in the Realtime Database; draws a random weighted event each day from the live `/occasions` pool and scores the outfit 1–3 stars against the event's tags) `OccasionCardView.cs` (the occasion card in AR: ROLL / REROLL slot-machine reveal of today's event).
- OpenAI Codex: `FirebaseManager.cs`, `WardrobeFirebaseData.cs`, `FirebaseOccasionFeed.cs`, and `FirebaseDemoActions.cs`.

### Inspiration

Mechanics inspired by the AR card feature in *Nintendogs + Cats* (Nintendo, 2011). No Nintendo characters or artwork are used.

# ITD x DDA Assignment 1

**Project:** Wardrobe Rewind
**Project team:** Muhammad Zakir and Joshua Loke

## Project overview

Wardrobe Rewind is an Android augmented-reality (AR) style-care game. Players raise a virtual buddy, scan printed cards to view AR content, dress the buddy using a digital wardrobe, and complete a five-day Style Week. A companion web admin panel is built to manage event data and player support actions through the same Firebase project.

### Intended users and purpose

The app is designed for mobile players who enjoy casual virtual-pet, dress-up, and collection games. Printed image cards connect the physical play space with the game's digital buddy, wardrobe, daily challenges, and rewards.

### Content shown in the app

- **Home card:** mystery box, buddy, buddy needs, and Pet, Feed, and Play controls.
- **Wardrobe card:** hanger categories for Tops, Bottoms, Outerwear, and Shoes. Players select items, capture or choose garment colours, and put clothes on the buddy.
- **Occasion card:** event title, story, requirements, and a roll action for the daily challenge.
- **Style Week:** five daily outfit challenges with event tag scoring, stars, rewards, day stories, and a weekly summary.
- **Fetch minigame:** swipe to throw a ball for the buddy; score and rewards are saved as player progress.
- **Account and buddy screens:** authentication, buddy identity, needs, and care actions.
- **Web admin panel:** live occasion management, player and wardrobe views, gifts and supported player edits, and summary statistics.

## Game flow and wireframe reference

1. Launch the app and sign in with email, create an account, or continue as a guest.
2. Scan the **Home** card and open the mystery box to receive a buddy. Pet or feed the buddy to care for it.
3. Scan **Hanger_Wardrobe**. Browse the clothing categories and choose or colour items to dress the buddy.
4. Scan **Occ_Mon** and roll an event. The event is loaded from Firebase at `/occasions`.
5. Choose an outfit and tap **Ready**. The app scores its tags against the event, updates the buddy and week, and shows the story and rewards.
6. Repeat through five days, then view the weekly summary. Fetch is available from the Play tab.

The Figma app mockup and screen designs are in `Assets/Figma/Wardrobe-Rewind---App-Mockup`. The numbered flow above documents the main screens and player journey for this README/PDF.

## AR implementation and current status

The Unity scene is `Assets/WardrobeRewind/Scenes/WardrobeRewind.unity`. The current AR Foundation reference image library contains three targets: `Home`, `Hanger_Wardrobe`, and `Occ_Mon`. Other card images exist in `Assets/WardrobeRewind/Cards`, but are not active image-tracking targets until they are added to the reference image library and assigned content.

The active scene uses `ImageTracker.cs`. Buddy reactions are implemented in `BuddyCardReactions.cs`; the buddy can notice tracked cards, look toward them, hop, speak, and move toward a nearby hanger card. The AR rig also has plane detection enabled.

**Known AR issue to verify on the target phone:** the scene currently assigns `ARFeatheredOcclusionPlane` as the AR Plane Manager's plane prefab. Its shader writes depth without drawing visible colour. A detected plane can therefore hide virtual content that is behind it, which may be the cause of the reported card-content clipping. Check the final Android build after changing this assignment or using a non-occluding plane visualizer.

**Known AR limitation:** `ImageTracker.cs` stores one content object per reference-image name. It does not give each simultaneously visible copy of the same printed image its own object. `CardContentSpawner.cs` uses trackable IDs, but it is not the active tracker in the scene.

## DDA: Firebase design and interactions

The Unity scene contains an active `FirebaseServices` object with `FirebaseManager`, `WardrobeFirebaseData`, `FirebaseOccasionFeed`, and `FirebaseDemoActions`. The Firebase Manager has a Realtime Database URL configured. The Android app ID is `DDA.ASG1.Wardrobe`; the Firebase project alias used by the web app is `asg1-dda-wardrobe`.

Player-owned data is stored under the authenticated Firebase UID. Occasion definitions are shared between Unity and the admin panel.

| Realtime Database path | Purpose |
| --- | --- |
| `/admins/{uid}` | Admin allow-list. A value of `true` permits the web panel's admin features. |
| `/occasions/{occasionId}` | Event title, story, requirements, rewards, stat changes, twists, and day-scene selection. |
| `/users/{uid}/profile` | Player and buddy names, buddy selection, and timestamps. |
| `/users/{uid}/buddy` | Level, Style Points, coins, needs, and Fetch records. |
| `/users/{uid}/progress/current` | Current Style Week day, event, worn items, stars, story highlights, and completion state. |
| `/users/{uid}/wardrobe/{itemId}` | Garment name, slot, template, colour, tags, and wear state. |
| `/users/{uid}/inventory` | Food and snack quantities. |
| `/users/{uid}/purchases/{purchaseId}` | Shop purchase history. |
| `/users/{uid}/inbox/{entryId}` | Gifts and supported admin edits waiting for the game to apply. |

### How Unity and the web panel use Firebase

- Unity authentication supports anonymous guest play and email/password registration and sign-in. The account screen also supports sign-out and password reset.
- `CloudSave` loads and saves each player's profile, buddy, wardrobe, inventory, and week below that player's UID. It clears account-specific memory on account changes and ignores stale asynchronous loads from a previous account.
- `FirebaseOccasionFeed` listens for changes at `/occasions`; the occasion and Style Week features use this event data.
- `GiftInbox` listens below the signed-in user's inbox, applies new entries once, and marks them claimed.
- The web panel uses Firebase email/password authentication and checks `/admins/{uid}`. It listens for live changes and writes occasion edits and admin actions to Realtime Database. The game can receive supported web actions through the inbox.
- `Web/database.rules.json` contains the local security rules and query indexes. The rules restrict player data by UID and reserve admin operations for authorized accounts.

`Firebase/occasions.json` contains sample occasion records for `/occasions`. It is not a complete database export. The DDA database deliverable should be a JSON export of the database root with sample data in the required nodes; use test data and remove any real personal player information.

The repository contains Firebase Hosting configuration, but the local files do not prove the current website or database rules are deployed. Confirm deployment in Firebase Console before recording the DDA demo.

## Web admin panel

The web app is under `Web/public/`. It has admin sign-in, live Overview, Events, Players, and Gifts panels. Admins can manage occasions, inspect player/wardrobe data, send gifts, and apply supported edits through inbox records. Responsive layout rules are included in `Web/public/css/style.css`.

`Web/firebase.json` configures Hosting to serve `Web/public/`; `Web/.firebaserc` selects the `asg1-dda-wardrobe` project. `Web/public/js/firebase-config.js` configures the Firebase web SDK. Opening `index.html` directly through `file://` will not run its module-based Firebase code; serve it through a web server or open the deployed Hosting site.

## Setup and run

### Unity Android app

1. Open the repository in **Unity 6000.3.13f1** and open `Assets/WardrobeRewind/Scenes/WardrobeRewind.unity`.
2. Select Android as the build platform and enable ARCore in **Project Settings > XR Plug-in Management**.
3. Confirm `Assets/google-services.json` belongs to the same Firebase project and keep the Android package ID `DDA.ASG1.Wardrobe` registered in Firebase.
4. In Firebase Console, enable the authentication providers used by the app, deploy the rules from `Web/database.rules.json`, and ensure the sample `/occasions` data and authorized `/admins/{uid}` record are present.
5. Build and run on an ARCore-compatible Android phone. Camera permission, good lighting, and a clearly visible target image are required for image tracking.

### Web admin panel (https://asg1-dda-wardrobe.web.app) email and password in DDA web readme.

1. Use the Firebase project selected by `Web/.firebaserc` and the web configuration in `Web/public/js/firebase-config.js`.
2. Enable email/password authentication and add the intended admin's UID at `/admins/{uid}` with value `true`.
3. From the `Web` folder, an authorized Firebase CLI user can deploy the configured site and rules with `firebase deploy --only hosting,database`.
4. Open the hosted site or serve `Web/public/` through a local web server. Do not open the HTML file directly as a local `file://` URL.

Never include a Firebase Admin SDK service-account key in Unity, the web client, or the repository. Client configuration does not replace restrictive database rules.

## Requirements, limitations, and verification

- The AR app targets Android devices supported by ARCore. The project currently sets the Android minimum SDK to API 34.
- The active image library contains three cards. Other artwork in the Cards folder is not automatically tracked.
- Multiple simultaneous copies of the same target are not independently supported by the active `ImageTracker` component.
- The current plane prefab uses depth-only occlusion and may hide AR content; validate its setting and the final build on the phone.
- Firebase offline persistence is disabled in the scene's `FirebaseManager`; Firebase actions need a working network connection.
- Hosting and database-rule deployment must be checked in Firebase Console. A local Hosting config is not proof of a live deployment.
- Before the DDA demo, test a sign-in, an in-game save, a live occasion update, a web-to-game inbox action, and account switching with test accounts.

## Assets, libraries, research, and credits

### Project and original work

- The project concept and game flow are by Muhammad Zakir and Joshua Loke.
- The team drew the original six day-scene locations in Figma, as documented in `REFERENCES.md`.
- The project Figma app mockup is in `Assets/Figma/Wardrobe-Rewind---App-Mockup`.
- Additional day-scene locations, the Fetch ball, and the Play/Fetch UI layout were generated with Claude (Anthropic), as documented in `REFERENCES.md`.
- The AR card mechanic was inspired by *Nintendogs + Cats* (Nintendo, 2011). No Nintendo characters or artwork are used.

### Software and code references

- Unity 6000.3.13f1; AR Foundation 6.5.0; ARCore XR Plugin 6.5.0; XR Interaction Toolkit 3.5.1; Input System 1.19.0; Universal Render Pipeline 17.3.0.
- Firebase Unity SDK 14.2.0; Firebase JavaScript SDK 10.12.2 (Firebase App, Authentication, and Realtime Database modules).
- `REFERENCES.md` lists per-script AI assistance, tutorials, API documentation, and web-panel layout inspiration. Claude (Anthropic) generated or assisted with the scripts identified in that file; OpenAI Codex assisted with Firebase setup scripts.
- Key research: [AR Foundation image tracking](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.3/manual/features/image-tracking/artrackedimagemanager.html), [Firebase Authentication for Unity](https://firebase.google.com/docs/auth/unity/start), [Firebase Realtime Database for Unity](https://firebase.google.com/docs/database/unity/start), [Realtime Database security rules](https://firebase.google.com/docs/database/security), [Firebase Authentication for web](https://firebase.google.com/docs/auth/web/start), [Realtime Database read/write on web](https://firebase.google.com/docs/database/web/read-and-write), and [Firebase Hosting](https://firebase.google.com/docs/hosting/quickstart).

### Third-party asset attribution to finish

The repository contains buddy and garment FBX models, fonts, music, sound effects, and textures, but their creator/source and license are not all recorded in the project documentation. Before submitting the PDF, confirm whether each of these assets is team-made or imported, then add the creator/source and license here. Do not label an asset as original unless its authorship is confirmed. The complete credits should also travel with the project repository.

## Main folders

- `Assets/WardrobeRewind/Cards/` - printed card artwork.
- `Assets/WardrobeRewind/ReferenceImageLibrary.asset` - active AR target images and sizes.
- `Assets/WardrobeRewind/Models/` and `Assets/WardrobeRewind/Prefabs/` - models and prefab content.
- `Assets/WardrobeRewind/Scenes/` - Unity scenes.
- `Assets/WardrobeRewind/Scripts/` - AR, game, authentication, and Firebase scripts.
- `Assets/WardrobeRewind/UI/`, `Fonts/`, and `Audio/` - interface, type, and sound assets.
- `Firebase/occasions.json` - sample occasion data.
- `Web/` - Firebase rules, Hosting configuration, and admin app.
- `REFERENCES.md` - per-script research sources and Gen-AI credits.

## DDA submission checklist

- `DDA_Asg1_GithubLink.txt` - GitHub repository link; include the hosted web link if available.
- `DDA_Asg1_WardrobeRewind_Web.zip` - web app files.
- `DDA_Asg1_WardrobeRewind_Video.mp4` - demo of real-time database interactions between the app and Firebase.
- `DDA_Asg1_WardrobeRewind_Database.json` - complete sample database export.
- `DDA_Asg1_Readme.pdf` - export this document to PDF after completing third-party asset credits and deployment details.
- `DDA_Asg1_FeatureChecklist.pdf` - completed Brightspace DDA checklist.

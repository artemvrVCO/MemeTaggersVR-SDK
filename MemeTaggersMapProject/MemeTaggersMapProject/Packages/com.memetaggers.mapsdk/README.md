# MemeTaggers Map SDK

Make your own maps for **MemeTaggers VR** and publish them on **mod.io**. Players pick them in game from the menu (**MAPS**), and everyone in the room goes to the map together.

## 1. Set up a Unity project

1. Install **Unity 2022.3.55f1** from Unity Hub, with these modules:
   - **Android Build Support**, needed for Quest players.
   - **Windows Build Support (Mono)**, needed for PC players and testing. It's usually installed already.
2. Create a new project with the **3D (Built-in Render Pipeline)** template. URP and HDRP don't work.
3. Unzip the SDK somewhere permanent. In Unity, open **Window > Package Manager**, click **+ > Add package from disk...**, and pick `com.memetaggers.mapsdk/package.json`.

A **MemeTaggers Map SDK** menu now appears at the top of Unity.

## 2. Make a map

1. Open or create a scene and save it (**File > Save As**).
2. Click **MemeTaggers Map SDK > Create Map in Current Scene**. This adds:
   - **Map**, with a *Map Descriptor*: name, author, description, version and respawn height.
   - A **Spawn Point**, where players appear. The blue arrow shows the way they face.
   - A floor, a wall to climb, and a sun.
3. Build your map. Everything goes in this one scene.

### Rules
- **Colliders are what you can touch and climb.** Players climb any collider with Gorilla arms, so add Box or Mesh Colliders to floors and walls.
- **No custom scripts.** Maps can't run code. Use Unity's built-in components (lights, particles, audio, animations, materials) and the SDK components below.
- **Use Built-in pipeline shaders**, such as *Standard*, *Unlit* or *Mobile*.
- **Keep it Quest-friendly:**
  - Under about 150,000 triangles.
  - Textures 2048 or smaller.
  - One realtime light; bake the rest (**Window > Rendering > Lighting > Generate Lighting**). Baked lighting is kept in the map.
- **Lighting, sky and fog** come from your scene's Lighting settings.
- Cameras and Audio Listeners in your scene are switched off in game.

### SDK components (Add Component > MemeTaggers Map SDK)

| Component | What it does |
|---|---|
| **Map Descriptor** | One per map. Holds the name, author, version and **respawn height**: players who fall below it respawn. |
| **Spawn Point** | Where players appear. If there are several, each player gets a random one. |
| **Surface** | Put it on an object with a collider to make it slippery for climbing (0 = grippy, 1 = ice). |
| **Teleporter** | When a player walks into its collider (set *Is Trigger*), they're sent to the *Destination*. **MemeTaggers Map SDK > Add Teleporter** sets one up. |

## 3. Build and upload

Open **MemeTaggers Map SDK > Map Builder**.

1. **Checks:** fix any red errors. Yellow warnings are performance tips; read them.
2. **Build Map** makes `MapBuilds/<name>/<name>_<version>.zip` in your project folder. The first build for Android can take a few minutes.
3. **Upload:**
   1. Sign in on mod.io. Open **https://mod.io/me/access** (or test.mod.io/me/access if the game is still on the test server). Under *OAuth 2 Management*, create an access token with **read + write**.
   2. Paste the token into **Access token**. It's saved on your PC only, never in the project or the map. Don't share it.
   3. Click **Build + Upload**. The first upload creates the map on mod.io and remembers its ID in the Map Descriptor. Later uploads update the same map.
4. mod.io scans new files before they can be downloaded. That takes a few minutes, then the map shows up in the game's **MAPS** menu.

**Updating a map:** raise **Version** in the Map Descriptor (for example `1.0.1`), write what changed, and upload again. To publish the scene as a separate new map, clear *Modio Mod Id*.

The thumbnail is a screenshot from the first spawn point. Set **Thumbnail** on the Map Descriptor to use your own 16:9 picture, at least 512x288.

## Troubleshooting

- **"Maps must be built with Unity 2022.3.55f1"**: maps only load in the Unity version the game uses. Install that version and open your project in it.
- **"Quest players can't play your map"**: install Android Build Support in Unity Hub (**Installs > ⚙ > Add modules**).
- **Pink objects in game**: the material uses a shader the game doesn't have, such as a URP shader. Switch it to *Standard*.
- **"Your mod.io token is missing, wrong or expired"**: make a new token at mod.io/me/access.
- **Map not in the game yet**: wait for the mod.io scan, and make sure the map is *Public* (the toggle in Map Builder).

# MemeTaggers VR – Custom Map Project

This is a Unity project for making custom maps for **MemeTaggers VR**. The Map SDK is already installed, and there's an example map to learn from.

## Quick start

1. Install **Unity 2022.3.55f1** with Unity Hub, with these modules:
   - **Android Build Support**, so Quest players can play your map.
   - **Windows Build Support (Mono)**, for PC players and testing. It's usually installed already.
2. Unzip this folder somewhere permanent. In Unity Hub, click **Add > Add project from disk** and pick the `MemeTaggersMapProject` folder. The first time it opens, Unity takes a few minutes to import everything.
3. Open **Assets/Maps/ExampleMap.unity** to see a finished map: an arena with a climbing tower, an ice ramp and a teleporter.
4. To make your own map:
   1. Click **File > New Scene** (Basic Built-in), then save it in `Assets/Maps`.
   2. Click **MemeTaggers Map SDK > Create Map in Current Scene**.
   3. Build your map.
5. Open **MemeTaggers Map SDK > Map Builder**. Fix any red errors, then click **Build + Upload**.

To upload, you need your own mod.io access token. Create one at **https://test.mod.io/me/access**: under OAuth 2 Management, make a token with read + write access, then paste it into the Map Builder. It's saved on your PC only; never share it.

The full guide (rules, components, troubleshooting) is in **Packages/com.memetaggers.mapsdk/README.md**, or in Unity under **MemeTaggers Map SDK > Read Me**.

## Rules in short
- Colliders are what players can touch and climb.
- No custom scripts: use Unity components and the Map SDK components (Map Descriptor, Spawn Point, Surface, Teleporter).
- Use Built-in pipeline shaders (Standard, Unlit, Mobile).
- Keep it light for Quest: under about 150k triangles, textures 2048 or smaller, and baked lighting.

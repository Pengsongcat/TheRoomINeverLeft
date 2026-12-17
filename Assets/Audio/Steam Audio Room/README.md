# Steam Audio Room

This folder holds the shared room geometry for Steam Audio reflections. Tweak the room in the test scene, export it to `Steam Audio Room Geometry.asset` (see **Export to apply** below), and the main scene (`TRINL - Main - No Setup.unity`) will pick up the changes automatically.

> **Note:** The current room size and reflection settings are intentionally exaggerated just to verify that the geometry reflections are working. Feel free to dial them back to whatever fits the piece.

- **Edit & test here:** `Assets/Scenes/Testing Scenes/test Steam Audio Room - Scene1.1.unity` (Scene 1.1 only).
- **In Play Mode:** Click the Game view to move with **WASD** and look with the mouse. Press **R** to toggle the room on/off and A/B the reflections (~1 s); the blue preview box hides automatically in Play.

## Editing the room

1. **Resize or reshape** (stop Play first):
   Always edit `Steam Audio Room/Room Size` (not the root `Steam Audio Room`, which must stay at scale `1`). Change its **Scale** in metres (currently `(10, 3, 10)`, a 10 × 10 m floor and 3 m ceiling). You can also move the individual wall/floor/ceiling slabs or add more children with a `Steam Audio Geometry` component.
2. **Change materials:**
   Edit `Room Walls`, `Room Ceiling` (Plaster), or `Room Floor` (Wood) in this folder, or duplicate another built-in preset (search `t:SteamAudioMaterial`) into this folder and assign it.
3. **Export to apply (important):**
   Geometry and material changes will **not** be heard until you re-export and restart Play:
   1. **Stop Play.**
   2. Select `Steam Audio Room` and click **Export Dynamic Object** (on its `Steam Audio Dynamic Object` component).
   3. **Save the scene**, then enter **Play** again to hear the changes.

## Tuning reflections (Wwise & Unity)

- **Echo loudness (Wwise):** Controlled in Wwise by `Reflections Mix Level` on the `Steam_HRTF` ShareSet (currently `0.7`). Override the Spatializer effect in Wwise if a specific sound or Actor-Mixer needs its own level, then regenerate SoundBanks.
- **Turning reflections off per sound:** Reflections are on by default for most sounds (off for Guiding Sound). You can disable them in Wwise, or untick `SteamAudioSource > Reflections` on the sound's **prefab** (e.g. `Scene1.1 Sound.prefab`) so it applies to the main scene too.
- **Tail length (`Real Time Bounces`, optional note):** Just as an extra note, `Steam Audio > Settings > Real Time Bounces` is currently `4` (~0.15 s tail). You can raise it live in Play (e.g. `16` gives ~0.4 s), though it applies globally and uses more CPU.

## A few quick heads-ups

- **Don't rename or move `Steam Audio Room Geometry.asset`** because the main scene links directly to it.
- **Don't open the test scene and main scene additively at the same time.** Wwise only allows one `AkInitializer` and will drop it from whichever scene opened second.
- **32-source cap:** Steam Audio simulates up to `32` reflection sources at once (`Real Time Max Sources` in `Steam Audio > Settings`). If the Console warns about hitting the limit, untick `Reflections` on sounds that don't need it or raise that cap.

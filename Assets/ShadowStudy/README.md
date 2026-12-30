# Shadow study

Open `Assets/ShadowStudy/ShadowStudy.unity` in Unity 6000.3.6f1. Use the desktop Game view. The scene uses one ordinary realtime spot light, the active desktop URP pipeline and a horizontal floor. Neither XR nor audio is required for the study.

1. In Edit Mode, disable the sample branch and drop a model under **Shadow Casters**. Keep it inside the cone, between the lamp and the floor. The sample is about 80 cm across. The overhead camera sees 1.72 m vertically.
2. Press Play. Meshes become shadow-only for the duration of Play Mode. For models added during playback, use **Refresh casters in Play Mode** on the Shadow Study component.
3. Select **Shadow Style**. Switch **Style** to compare Original (solid silhouette), Fragmented (cutouts), Diffused (cutouts with soft edges), and Textured (adds erosion and grain). Move Spotlight to change shadow direction. Rotate it to move the illuminated pool.
4. Exit Play Mode before saving permanent adjustments to the scene. Values edited while playing are temporary.

Fragmentation raises the cutoff in a 3D noise field. Higher values remove more surface. Fragment Scale controls patch size in approximate metres. Seed changes the pattern. Density controls darkness after Original. Softness sets the radius of a floor-space filter in metres. Erosion jitters the sample position in metres. Grain concentrates near partial shadow. For a clean baseline keep the light on Hard Shadows.

This is a visual test. The cutouts affect the shadow pass only. The shader treats mesh surfaces as opaque before cutting them, ignoring original material transparency and vertex effects. Use MeshRenderers or SkinnedMeshRenderers. Disable static batching for test objects. The softening radius is uniform across the floor and does not model blocker height. The 32-sample filter is intended for desktop comparison. Use one spot with additional-light shadows enabled in URP.

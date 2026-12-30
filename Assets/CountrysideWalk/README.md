# Countryside walk

Open CountrysideWalk.unity and press Play in the Game tab. The initial view is overhead at the bridge with PCSS and Long Reach. Press L to alternate between Long Reach and the original saved lamp. B switches shadow styles without changing lamps. For the three survey columns use saved lamp with PCSS, Long Reach with PCSS, then Long Reach with C4 Atmospheric. Press H for a clean view.

Long Reach uses a 0.90 m lamp offset 12 cm to the right, a 75° tilt from vertical and a 45° beam. The centre and corona fade with incidence and distance. There is no added peripheral spill. The shadow sampling area extends to about 10 m. The overhead camera leads the visitor by 1.95 m. The original saved lamp retains its own framing.

 V switches between visitor and overhead at the same position. Right drag to turn and look up or down. Eye height starts at 1.6 m with a 59° downward gaze and a 68° vertical field of view. Looking down changes only the camera. Lamp height and beam tilt remain independent. M toggles a world-aligned 1 m grid. The orange marker and zoom are overhead only. Press B to compare PCSS and C4 Atmospheric while keeping the lamp and viewpoint fixed. G switches between the flashlight and global directional light. The sun casts across all landmarks, with elevation above horizontal and shadow direction clockwise from +Z. Lower View zoom for a wider area. H also hides the heading marker with PCSS and the saved flashlight. Scene view uses a placeholder floor before Play. This scene shares meshes with Countryside and calls LightLab.Closed for procedural rod caps.

Walk with WASD, hold left Shift for faster travel and turn with Q/E or right drag. R returns to the most recent landmark. H hides the panel. The marker hides with the panel. View zoom changes framing only.

1. Fence
2. Bridge
3. Trees
4. Wildflower by the path
5. Village
6. Field
7. Reeds
8. Poles
9. Hills

P switches to the flashlight and reveals local shadows on pale ground. F pauses movement for the original wildflower under parallel light at 75°, 25° or 6° above horizontal. F returns to the same spot. The flashlight tilt is measured from vertical.

The projection flattens the rolling terrain. Water, deck and banks are receiving surfaces. The camera follows the visitor across the survey area with no collisions, tracking or audio. The original saved light fades at 2.6–3.2 m. Live controls are temporary.

The C4 2048 × 2048 shadow map follows the cone where it meets the floor, bounded by the selected lamp’s sampling range with padding for diffusion. The pale flashlight inspection view keeps a fixed 7.6 m square so geometry outside the beam remains visible. The sun uses a camera-sized patch. The C4 panel reports world-space sampling before diffusion and how many caster groups passed culling. Large meshes are partitioned once in memory. Their source assets stay intact.


PCSS uses the contact-hardening visibility calculation from test/binaural-sound-light at e487b463, Assets/Scripts/Test/HintedLight/FloorSpotLight.shader. The single-lamp depth pass in WalkLayers uses nearest forward depth and draws the existing flat-ground caster meshes. Both lamps use a 2048² map. The lamp starts at a 0.15 m radius and full shadow strength, from Light Flow C Visitor Lamp. A larger radius broadens soft edges. Sampling introduces grain. The sun uses a separate orthographic adaptation with adjustable angular radius. F always shows the original C4 wildflower comparison.

## Ground details and C4 Atmospheric

Path edge and River stones remain in the landscape source. Both shadow modes omit those two meshes from the projection. Bridge posts, reeds and wildflowers still cast shadows.

With the flashlight, C4 projects up to 14 height bands into a 2048 × 2048 floor patch. Each band records how much material the light crosses. Open flower petals use a small fixed contribution. The shader blurs each band horizontally and vertically with a radius that increases with height, then adds the results. The floor shader adjusts that sum for the light angle, compresses dense areas and applies the resulting shade to the beam. Diffusion changes blur size. Shadow density changes darkening.

## Native URP spotlight

Press U to enter or leave the native comparison. Choose URP hard or URP soft in the panel. Use 2 for the bridge and 8 for the poles. H hides the panel. The initial comparison uses the active lamp position, tilt and cone angle. L switches between Long Reach and the saved lamp. B returns to custom rendering and changes the selected shadow style.

This mode uses a realtime Unity spotlight with 10 m range and adjustable intensity, a matte URP Lit receiver and shadow-only copies of the flattened meshes. Ambient light is set to black during the comparison. Unity supplies the spotlight attenuation and shadow filtering, so brightness differs from the custom pool. The custom grid and heading overlays are absent in this mode.

# Bridge post study
Open PostStudy.unity and press Play. Click the Game view for keyboard input.

V switches cameras without changing the visitor or the light. Both views use the same controls.

- W/S move forward and back relative to the visitor. A/D strafe. Q/E turn the visitor and flashlight together. The overhead camera stays aligned with the floor axes.
- Up/down arrows adjust visitor gaze, visible in first person at 1.60 m eye height. Lamp tilt is independent. The hidden post casts a shadow and allows you to walk through it.
- 1 / 2 / 3 set lamp height to 1.60 / 1.10 / 0.90 m. Left and right slide the lamp sideways. M toggles the metre grid. H hides controls and guides. R restores the starting pose and lamp defaults.

The shader tests the segment from each floor point to the lamp against one hidden upright, axis-aligned box on a horizontal plane. Keep the post at ground level with no parent scaling or rotation and below the lamp height. This isolates projection geometry without atmospheric blur or Unity shadow maps.

Full shadow measures from the base centre to the projection of the top centre. Box corners can extend past this measurement.

## Flashlight

Press 4 to try the low-angle visitor view. The lamp is 90 cm high and tilted 64 degrees from vertical with a 58 degree beam. The visitor stands 1.24 m from the post. Press R to restore the lamp defaults while keeping the current view.

Brightness, hotspot width and peripheral spill control a simulated angular light profile. The beam angle sets the scale of this profile. The light fades with distance squared and grazing incidence, with no fixed floor radius. The displayed length is geometric. Visibility depends on local contrast and the projector.

## Perspective comparison

In Visitor view, try 4 and then M for a low-angle view with a metre grid. At Eye level, the 68°, 45° and 25° buttons set vertical field of view. Narrower framing zooms in from the same position.

Keep framing at 68° and move Flatten perspective from 0 to 1 to compare convergence. This artistic preview moves the virtual camera back and narrows the lens to hold scale at the centre of the floor, reaching an angled orthographic view. Near the horizon the reference depth is capped at 8 m and flattening fades out as you look up. Eye level restores the 1.60 m camera. V retains the lens settings. R and 4 restore the original 68° eye-level lens.

## Long reach

Press 5 for the preferred low lamp and longer throw in overhead view. The 90 cm lamp points 15° below horizontal with a 45° beam and no peripheral spill. The starting position faces the post at heading 28°, estimated from the captured 16.44 m geometric shadow length. Light fades before the geometric tip.

V uses the captured gaze of 7° above horizontal. Hold the down arrow to bring the near floor into view. Preset 4 remains available for comparison.

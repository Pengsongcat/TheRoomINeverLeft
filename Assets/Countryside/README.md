# Countryside · Scene 1.1

Open Countryside.unity in Unity 6000.3.6f1. The scene uses URP and the Input System already in this project. Select the Game tab and press Play to explore.

| Key | View |
| --- | --- |
| 1 | Stone crossing |
| 2 | Wire fence and lone tree |
| 3 | Village doors |
| 4 | Flower fields and utility lines |
| 5 | Overhead layout |

Hold the right mouse button to look. WASD moves horizontally, Q and E lower and raise the camera, and Shift speeds up travel. This free camera passes through objects. Press a number to return to a saved view. Exit Play Mode before moving objects or viewpoints permanently. The starting pose is the Main Camera transform.

The landscape is a visual study based on the script and the supplied high-key references. The pale surface suggests distance and haze. Season, layout, dimensions and architecture are artistic proposals. Objects are grouped by landmark. Flowers are batched into field strips. Geometry and vertex colours are saved in Meshes. The scene works without regenerating it.

The Overcast shader uses surface orientation, vertex colour and distance haze. There are no active lights or cast-shadow effects. The scene has no audio, projection tracking or player collision. The camera is for desktop inspection.

PlainBuilder.Build is an editor-only batch utility for recreating the initial scene. It overwrites the generated scene, meshes and materials. Preserve manual edits in a separate copy before rebuilding. PlainBuilder.Preview only opens the saved scene and writes camera renders to /private/tmp on macOS.

# Shadow kit walk

Open ShadowKitWalk.unity and press Play in the Game tab. It is CountrysideWalk's lamp, sun and controls, with the Blender shadow kit casting the shadows. Models are visible while editing and only cast shadows in Play Mode.

1 Railing, 2 Bridge, 3 Tall tree, 4 Bushy tree, 5 Bush, 6 Reeds, 7 Pole, 8 Wires, 9 Grove.

WASD walks, Q/E turns, V switches visitor and overhead, B switches PCSS and C4 Atmospheric, G switches lamp and sun, H hides the panel. The lamp is 0.9 m high, so leaves above it and the wires only show with the sun (G).

To add or move models: place them on the floor (y = 0), turn on Read/Write in the model's import settings, and add them to Objects on "Shadow kit walk". Any object name works. The ground is flat, and the wildflower study (F) was removed.

ShadowKitWalk.cs is an adapted copy of CountrysideWalk.cs, so later changes there do not carry over. ShadowKitPool.shader is a copy of WalkPool.shader with a tighter blocker search, which removes white dots inside thin PCSS shadows. WalkLayers.shader still comes from Assets/CountrysideWalk. Models are built by BridgeScene/ShadowKit/build_shadow_kit.py, outside this project.

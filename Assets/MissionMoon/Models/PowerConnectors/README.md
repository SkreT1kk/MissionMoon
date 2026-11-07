# Power connectors

Prefabs: `Assets/MissionMoon/Prefabs/Power/PowerPlug.prefab`, `PowerSocket.prefab`, `CableStrainRelief.prefab`.
Source: `ArtSource/Blender/PowerConnectors.blend`. Self-contained generator: `BuildPowerConnectors.py` in the same folder. Import/material setup: `ImportPowerConnectors.cs` (run through Unity CLI eval_file).

Cartoon parts match the station palette. Cable insulation uses `Cable_Slate.mat` (RGB 100,113,126); its nominal diameter is 0.03 m. The socket has three recessed contacts, locking rim and a small indicator. The plug has three protected pins, locking collar, grip and hollow ribbed strain relief. No physical text/logos are present.

Unity axes: Y up; the plug pins and socket face point toward local -Z. `PlugMatingPoint` identifies the contact region; `CableExit` / `CableDirection` identify the wire route. `SocketConnect` / `SocketOutward` define the receiver. Reverse the plug facing when mating it to the socket. The standalone strain relief is also exported separately.

A short grey cable appears only in the Blender preview collection; it is not exported as a fixed FBX. Variable cable routing and the electrical network are a later gameplay task.

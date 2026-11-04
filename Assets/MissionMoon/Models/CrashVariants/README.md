# Ship variants

These Unity model prefabs use the existing LunarHabitat FBX and retain its cabin,
markers and baked stair-door animation. The original FBX, its GUID and Blender
source are unchanged. New fins and damaged meshes are Unity mesh assets here.

- `LunarHabitat_Flight.prefab`: no exposed landing gear, two small swept fins with manoeuvring nozzles.
- `LunarHabitat_Landing.prefab`: intact ship with deployed landing gear.
- `LunarHabitat_Crashed.prefab`: buckled front and rear port struts, deformed engine bell and tank panels,
  bent antenna and port fin, scratched hull, exposed service hardware and detached panel.

`ShipCrashStates.Apply(deployment, damage, debrisTravel)` selects a static pose.
Call it AFTER sampling the FBX hatch clip, because that clip also keys static parts.
The intro director does this in LateUpdate. Flight gear is hidden at deployment=0,
then unfolds from internal pivots during 7–9.5 seconds. Impact begins at 10 seconds;
damage completes at 10.65 seconds and the panel settles by 12.1 seconds.
Restarting or skipping the intro selects the appropriate complete state.

The landed scene rig lists 14 degrees to port (left when facing forward from the cockpit).
Both port landing struts buckle; starboard struts stay intact. Its height is fitted to the
lowest deployed gear bounds so the added list does not push a foot underground.
This fit is an editor authoring operation. At runtime the director captures the
ship root pose and all landing-gear local transforms from the saved scene before
starting the intro. Direct Scene view edits therefore define the final crashed
pose, including gear scale, and survive hatch sampling and the player handover.
Edit and save the pose outside Play Mode. Restarting the intro reuses the captured
pose rather than recapturing the in-flight transforms.
Mouse look is available during the intro: cabin look in internal shots and orbit
in external shots. Escape releases the cursor; click resumes. The final viewing
direction carries into first-person control. The model prefabs remain in local
model coordinates; the scene flight root supplies the landed angle.

The damage is authored and deterministic, not a fracture simulation. Repair gameplay
is not implemented. Intact/damaged mesh pairs and RepairPoint markers provide the
visuals and locations for future repair objectives. RestoreShip currently restores
the complete appearance; an active intro director will reapply its timeline state.

`Mission Moon/Update ship crash variants` installs the rig into an unmodified intro
scene, saving the scene first; it refuses to duplicate an existing rig. The full
MoonCrashBuilder also installs it when generating a new intro scene.
Do not regenerate the whole scene over manual scene edits.

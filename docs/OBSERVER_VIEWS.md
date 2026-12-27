# Observer views and bookmarks

The workspace can display two views side by side or stacked. **Settings** contains the layout, free-flight and body-rotation commands. An object camera and the surface observer each have a vertical field-of-view control. Existing scenes use the previous lens settings when they omit the field.

Use the wheel to travel towards or away from the target. Rapid scrolling accelerates across scales. Hold **Shift** for smaller steps or **Ctrl** to adjust the field of view. Drag with the left button to orbit the target or the right button to look around.

**WASD** detaches the camera for free movement. **Q/E** changes height and **Shift** boosts travel. Double-click a visible object or select it and press **G** to fly there. **F** toggles tracking and **Home** flies back to Earth. **Track** follows the selected target in inertial axes. **Follow body rotation** preserves the local pose on targets with an available body orientation.

**Scenarios** can save a named bookmark or create a portable `spacetangent://scene/` link. Both preserve the view count and layout, camera placement and field, exact TDB epochs, the active view, time synchronization and ΔT. Bookmarks are stored in the user's profile. Set `SPACETANGENT_BOOKMARKS_PATH` to use a different profile file.

Shared links and bookmarks include the active observing cameras but omit remembered places on other bodies and persistent view identities. The live workspace remains unchanged. Saved `.stscene` files, frame recordings and automatic place preferences retain their full place history. Links exceeding 44,000 characters are refused when created; a large workspace can still be saved as a scene file within its format's size limit.

Native scenes, shared scene-link payloads and the scenario payloads inside frame recordings use the same JSON format, identified by `"format": "spacetangent.scenario"` and `"version": 1`. Other versions and experimental scenes without that identifier are rejected. External import formats keep their own independent version numbers.

The link box imports `cel://` versions 3 and 4 in the `Freeflight` and `Follow` frames. Position, attitude, selection, TDB epoch, field of view and pause are restored. Unapplied parameters such as rendering flags are reported. A link whose frame or object is unavailable leaves the current scene in place.

Open a JSON array of archived observer bookmarks through **Open scenario**. The simulator adds the valid entries to the existing bookmark list, preserving names, pose, epoch, playback rate and field of view. Repeated names and unavailable frames are counted as skipped. A single archived observer JSON still opens directly. The mean-equator frame follows the body's pole without daily rotation and is stored in scenarios.

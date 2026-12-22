# Gridiron film room for Windows

Open `Gridiron.exe` on 64-bit Windows 10 or 11 with .NET Framework 4.8 and Windows Media Foundation. The app uses the system video decoder. H.264 MP4 with a constant frame rate works best. On an N edition of Windows you may need the Media Feature Pack. No web server, Python or model is required to review film, mark players, follow patches or estimate coverage.

The first screen is a practice rep. Try selecting DL2 and DL3 separately. Click **Open film** or drag in a clip to replace the practice play. The app plays video without audio. Keep each review to a single camera angle and one play.

## Read coverage

1. Find the snap. Press **S** to pin the read to this frame. A green line marks it on the timeline. Click **Snap** to return. Right-click **Set snap** to unpin.
2. At that frame, choose **S** in the toolbar to mark deep safeties only. Use **CB** to mark the two outside corners at their feet. No safety marks means that the shell is unknown. Use **Deep field cut off** when the camera misses part of the secondary.
3. Select **Set LOS**. Click both ends of the line of scrimmage, then a point 10 yards downfield on the defensive side. The line can slope in either direction. This estimates local depth using signed perpendicular distance. Perspective and camera movement affect the estimate. Calibrate again when the view changes.
4. Override the shell or corner depth in the right panel if the angle makes marks unreliable. Add the motion response if you see a defender follow a receiver or defenders pass him off. These controls also work without any player marks.
5. Read the alternative and check the listed post-snap cue. A defense can disguise or rotate its shell. **LOW** and **LEAN** describe support from simple rules. They have no measured accuracy or probability attached.

| Observations | Candidate |
| --- | --- |
| Confirmed no high help with tight matches or a trailing defender | Cover 0 |
| One high, tight match or defender follows motion | Cover 1 |
| One high, off corners or a pass-off | Cover 3 |
| Two high, corners sit low | Cover 2 |
| Two high, defender follows motion | 2-Man |
| Two high, both corners off | Cover 4 |
| Two high, one corner low and one off | Cover 6 |

The estimate uses a few editable cues and excludes held or hidden marks. Calibrated corner estimates use 2 yards or less for tight, 6 or more for off, and a gap of at least 4 yards with one off corner for a possible split. Treat those cutoffs as working assumptions. The read can return two possibilities or no read.

## Separate linemen

- Press **D** and click each player once. Click twice in exactly the same place if two players are stacked. Every click in DL mode creates a new track. Labels fan out with lines to the original anchor.
- Press **Esc** to select. Choose the player's label on film or in **Player tracks**. Drag a label or press **R** and click to put that ID in a new position. **Shift + arrows** moves it by one source pixel. Zoom up to 8× with the mouse wheel and right-drag to pan.
- For a blocked view, start on a frame where a helmet or jersey is clear. Use the half-second arrows to follow forward or backward. **Follow one** toggles to **Follow all DL**. The assist matches small patches in both directions. It stops on weak texture, competing patches, close collisions or protected keys. It can drift on similar uniforms or camera movement. Review each pass and use **Ctrl+Z** if needed.
- Set two manual marks on the same track to interpolate the path between them. **~** means interpolated. **?** means the position is held outside the marked interval. A held mark needs a new anchor before automatic follow. For complete occlusion, click **Occluded**, step to the next clear frame and **Re-mark**. The hidden interval has no displayed position.
- Use **Prev mark** and **Next mark** to check a track. Click the selected ID in the lower toolbar to change its role. **Remove** removes that entire track.

## Keep a review

**Space** plays or pauses, **Left / Right** steps one nominal frame, **H** toggles overlays and the speed control cycles through normal, half and quarter speed. Variable-rate sources may step approximately. **Ctrl+S** saves the review in a JSON file with the original filename, snap, normalized marks, calibration, observations, notes and current estimate. Keep it beside the original video. **Open review** will ask for the original if the video has moved. The JSON contains no film. **Export PNG** saves the current view including zoom and visible annotations.

## Optional detector

Start the matching backend from this branch with a trusted checkpoint at `backend/models/yolo_presnap.pt`. Pin the snap before clicking **Detector**. Only after confirmation does the app send the clip to the local service at `127.0.0.1:8000`. The service stores the clip and report under its artifacts directory. It returns normalized player foot positions for the sampled pre-snap window. Without the model there are no automatic detections.

The app imports anonymous **P** tracks. On a full-field angle, set the line between sidelines and check the 10-yard calibration. **Suggest roles from detector** uses position at the pinned snap to suggest interior linemen, deep safeties and outside corners. It assumes the front is near the middle of the line segment. It skips uncalibrated views and roles already assigned. Check each starred suggestion in the role menu. The original web dashboard remains available for the full formation, motion, receiver and possible-flag report.

## Build and test

Run in PowerShell 7 with local scripts permitted, from the repository root on 64-bit Windows with the .NET Framework 4.8 compiler.

```powershell
.\desktop\build.ps1 -Test
.\desktop\bin\Gridiron.exe
```

The build embeds the XAML and icon in one executable. It uses no external packages or downloads. The separate test executable renders the window offscreen, exercises overlap handling and coverage rules, and generates a temporary moving-target AVI for bidirectional tracking and review round trips. Supply an additional MP4 to exercise your local decoder.

```powershell
.\desktop\build.ps1 -Test -Clip C:\Film\rep.mp4
```

From `backend`, run `python -m unittest discover -s tests -v` with NumPy and Pydantic 2 installed. Those tests simulate the detector and tracker interfaces. They do not measure YOLO accuracy on football film.

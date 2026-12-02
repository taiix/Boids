#!/bin/bash
# snap.sh <Name> : 4K ScreenshotKey shot of the current view, moved to Pictures/Reef Run/4K/<Name>.png
d=/d/Unity/Projects/Boids/Boids/kickstarter/tools/takes; R="/c/Users/Stanislav/Pictures/Reef Run"
for i in 1 2 3; do echo 'UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); return "f";' > $d/shots/_f.cs; $d/shots/run.sh $d/shots/_f.cs >/dev/null; sleep 0.7; done
# The first 4K render after the camera moved is smeared (HDRP history from the screen-size frame): throw one away.
w0=$(ls -t "$R"/ReefRun_*.png 2>/dev/null | head -1)
echo 'FishGame.ScreenshotKey.Take(); return "warm";' > $d/shots/_warm.cs; $d/shots/run.sh $d/shots/_warm.cs >/dev/null
for i in $(seq 1 20); do sleep 1; w=$(ls -t "$R"/ReefRun_*.png 2>/dev/null | head -1); if [ "$w" != "$w0" ]; then sleep 1; rm -f "$w"; break; fi; done
before=$(ls -t "$R"/ReefRun_*.png 2>/dev/null | head -1)
echo 'Extend(); FishGame.ScreenshotKey.Take(); return "take";' > $d/shots/_snap.cs
$d/shots/run.sh $d/shots/_snap.cs >/dev/null
for i in $(seq 1 30); do sleep 1; now=$(ls -t "$R"/ReefRun_*.png 2>/dev/null | head -1); if [ "$now" != "$before" ]; then sleep 2; mkdir -p "$R/4K"; mv "$now" "$R/4K/$1.png"; echo "saved 4K/$1.png $(ffprobe -v error -show_entries stream=width,height -of csv=p=0 "$R/4K/$1.png")"; exit 0; fi; done
echo "no file"

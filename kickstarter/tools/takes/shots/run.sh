#!/bin/bash
# run.sh <shot.cs> : prelude + lib + shot, evaluated in the Editor
d=/d/Unity/Projects/Boids/Boids/kickstarter/tools/takes
cat $d/prelude.cs $d/shots/lib.cs "$1" > $d/shots/_run.cs
powershell -NoProfile -ExecutionPolicy Bypass -File $d/ev.ps1 "$(cygpath -w $d/shots/_run.cs)"

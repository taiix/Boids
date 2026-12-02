#!/bin/bash
# sandgrab.sh <tag> : the three sand views, saved as <tag>_v0..2.png (1920x1080) and a stacked sheet <tag>.png
d=/d/Unity/Projects/Boids/Boids/kickstarter/tools/takes; P="C:/Users/STANIS~1/AppData/Local/Temp/claude/ca81d60a304e2024/ac0c62f4-921b-4913-8120-822f5401899c/scratchpad"
echo 'Calm(); Extend(); return "c";' > $d/shots/_c0.cs; $d/shots/run.sh $d/shots/_c0.cs >/dev/null
for v in 0 1 2; do sed "s/__V__/$v/" $d/shots/sandviews.cs > $d/shots/_sv.cs; $d/shots/run.sh $d/shots/_sv.cs >/dev/null; sleep 3; $d/shots/run.sh $d/shots/_p.cs >/dev/null; sleep 2; $d/shots/run.sh $d/shots/_p.cs >/dev/null; sleep 3; cp "$P/preview.png" "$P/${1}_v$v.png"; done

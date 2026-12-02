#!/bin/bash
# multi.sh name file.cs "sed-subst1" "sed-subst2" ... : stage each variant, preview, grid
d=/d/Unity/Projects/Boids/Boids/kickstarter/tools/takes; P="C:/Users/STANIS~1/AppData/Local/Temp/claude/ca81d60a304e2024/ac0c62f4-921b-4913-8120-822f5401899c/scratchpad"
name=$1; f=$2; shift 2; ins=(); lay=""; i=0
for sub in "$@"; do sed -e "$sub" $f > $d/shots/_m.cs; echo "[$i] $($d/shots/run.sh $d/shots/_m.cs)"; sleep 3; $d/shots/run.sh $d/shots/_p.cs >/dev/null; sleep 3
  ffmpeg -hide_banner -loglevel error -y -i "$P/preview.png" -vf scale=640:360 "$P/${name}_$i.png"; ins+=(-i "$P/${name}_$i.png"); lay="$lay|$(( (i%3)*640 ))_$(( (i/3)*360 ))"; i=$((i+1)); done
if [ $i -gt 1 ]; then ffmpeg -hide_banner -loglevel error -y "${ins[@]}" -filter_complex "xstack=inputs=$i:layout=${lay:1}:fill=black" "$P/${name}.png"; else cp "$P/${name}_0.png" "$P/${name}.png"; fi

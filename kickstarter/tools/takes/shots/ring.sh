#!/bin/bash
# ring.sh name cx cy cz d h up fishDist yaw0 step n
d=/d/Unity/Projects/Boids/Boids/kickstarter/tools/takes; P="C:/Users/STANIS~1/AppData/Local/Temp/claude/ca81d60a304e2024/ac0c62f4-921b-4913-8120-822f5401899c/scratchpad"
name=$1; shift; cx=$1 cy=$2 cz=$3 D=$4 H=$5 UP=$6 FD=$7 y0=$8 st=$9 n=${10}
ins=(); lay=""
for ((i=0;i<n;i++)); do yaw=$((y0+i*st))
  sed -e "s/__CX__/${cx}f/" -e "s/__CY__/${cy}f/" -e "s/__CZ__/${cz}f/" -e "s/__YAW__/${yaw}f/" -e "s/__D__/${D}f/" -e "s/__H__/${H}f/" -e "s/__UP__/${UP}f/" -e "s/__FD__/${FD}f/" $d/shots/ring.cs > $d/shots/_ring.cs
  $d/shots/run.sh $d/shots/_ring.cs >/dev/null; sleep 3; $d/shots/run.sh $d/shots/_p.cs >/dev/null; sleep 3
  ffmpeg -hide_banner -loglevel error -y -i "$P/preview.png" -vf scale=640:360 "$P/${name}_$yaw.png"
  ins+=(-i "$P/${name}_$yaw.png"); lay="$lay|$(( (i%3)*640 ))_$(( (i/3)*360 ))"
done
ffmpeg -hide_banner -loglevel error -y "${ins[@]}" -filter_complex "xstack=inputs=$n:layout=${lay:1}:fill=black" "$P/${name}.png"
echo "yaws: $(for ((i=0;i<n;i++)); do printf "%d " $((y0+i*st)); done)"

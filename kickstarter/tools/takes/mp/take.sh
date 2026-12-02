#!/bin/bash
# Staged two-player take (marketing). Usage: take.sh NAME DIST SECS HEAR1 LOCK CHASE LUNGEDIST BLEND CAPHOST CAPCLIENT
D="D:/Unity/Projects/Boids/Boids/kickstarter/tools/takes"; cd "$D"
N=$1; DIST=$2; SECS=$3; HEAR1=$4; LOCK=$5; CHASE=$6; LD=$7; BLEND=$8; CAPH=$9; CAPC=${10}
mk(){ out="$D/mp/_$2"; cat prelude.cs "$1" > "$out"; shift 2; for kv in "$@"; do k="${kv%%=*}"; v="${kv#*=}"; sed -i "s|$k|$v|g" "$out"; done; echo "$out"; }
ev1(){ powershell -NoProfile -ExecutionPolicy Bypass -File ev.ps1 "$1"; }
ev2(){ powershell -NoProfile -ExecutionPolicy Bypass -File ev2.ps1 "$1"; }
printf 'UnityEngine.Application.targetFrameRate = %s; return "cap %s";' $CAPH $CAPH > mp/_caph.cs; ev1 "$D/mp/_caph.cs"
printf 'UnityEngine.Application.targetFrameRate = %s; return "cap %s";' $CAPC $CAPC > mp/_capc.cs; ev2 "$D/mp/_capc.cs"
r=$(ev1 "$(mk mp/h_place.cs hp_$N.cs __DIST__=$DIST)"); echo "place: $r"; set -- $r
ev2 "$(mk mp/c_place.cs cp_$N.cs __SX__=$1 __SY__=$2 __SZ__=$3 __HX__=$4 __HY__=$5 __HZ__=$6)"
sleep 1
ev2 "$(mk mp/c_rec.cs cr_$N.cs __NAME__=mp_${N}_fish __SECS__=$SECS __BLEND__=$BLEND)" &
ev1 "$(mk mp/h_rec.cs hr_$N.cs __NAME__=mp_${N}_shark __SECS__=$SECS __HEAR1__=$HEAR1 __LOCK__=$LOCK __CHASE__=$CHASE __LUNGEDIST__=$LD)"; wait
sleep $(( ${SECS%.*} + 6 ))
ev1 "$D/mp/status.cs"; ev1 "$D/state.cs"; ev2 "$D/state.cs"
printf 'UnityEngine.Application.targetFrameRate = -1; return "uncapped";' > mp/_unc.cs; ev1 "$D/mp/_unc.cs" >/dev/null; ev2 "$D/mp/_unc.cs" >/dev/null

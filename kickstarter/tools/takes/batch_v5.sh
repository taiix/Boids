#!/bin/bash
# Re-records the page's GIFs from the current build (one fish session, then a shark stretch, then the escape).
cd "$(dirname "$0")"
S="powershell -NoProfile -ExecutionPolicy Bypass -File session.ps1"
echo START; $S start | tail -2
$S take v3/t55_fish_in_school.cs; $S wait-clip
$S take t37_turtle.cs; $S wait-clip
$S event "Nightfall|e26_nightfall.cs|4|x"
$S event "RedTide|e40_red_tide.cs|4|x"
$S event "Trawler|v3/e45_trawler.cs|1|x"
$S take t_calm.cs
$S take v3/t_swap.cs; sleep 6
$S take v3/s31_hunt.cs; $S wait-clip
$S event "Orcas|s30_orcas.cs|12|x"
$S take v3/t_swap.cs; sleep 6
$S take v3/t29_open_exit.cs; sleep 3
$S take v3/t29_escape.cs; $S wait-clip
$S stop
echo DONE

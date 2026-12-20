#!/bin/bash
cd "$(dirname "$0")"
S="powershell -NoProfile -ExecutionPolicy Bypass -File session.ps1"
echo START; $S start | tail -2
$S take v4/k04_turtle_close.cs; $S wait-clip
$S event "Trawler|v4/k05_trawler_close.cs|1|x"
$S stop
echo DONE

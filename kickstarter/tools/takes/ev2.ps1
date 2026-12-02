# Same as ev.ps1, but runs in MPPM virtual Player 2's Editor (marketing staging only).
param([string]$File, [int]$Timeout = 120)
$out = & unity command eval_file --file $File --project-path "D:\Unity\Projects\Boids\Boids\Library\VP\mppm17eb9d49" --timeout $Timeout --format json 2>$null | Out-String
try { $j = $out | ConvertFrom-Json; if (-not $j.success) { "FAILED: " + ($j.errors | ConvertTo-Json -Compress -Depth 5); exit 1 }; $r = $j.data.result; if ($r.PSObject.Properties.Name -contains "result") { $r.result } else { $r | ConvertTo-Json -Depth 6 } } catch { $out }

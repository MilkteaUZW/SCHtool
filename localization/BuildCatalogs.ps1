# Builds localization/ui.en.json and localization/ui.th.json (Japanese UI text -> English / Thai).
# Inputs: ui-strings-old.tsv / ui-strings-new.tsv (index -> Japanese) and tr-*.tsv (index -> English -> Thai).
# Thai also receives the BrawlCrate English -> Thai entries of th-TH.json (native editor UI).
# Fails when a Japanese string in the current sources has no translation.
param([switch]$NoCheck)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
function Decode([string]$s) { return $s.Replace('\n', "`n").Replace('\t', "`t") }
function Read-Index([string]$file) { $map = @{}; foreach ($line in [IO.File]::ReadAllLines((Join-Path $here $file), [Text.Encoding]::UTF8)) { if ($line.Length -eq 0) { continue }; $p = $line.Split("`t", 2); $map[[int]$p[0]] = Decode $p[1] }; return $map }
$old = Read-Index 'ui-strings-old.tsv'
& (Join-Path $here 'ExtractUiStrings.ps1') -Out (Join-Path $here 'ui-strings-new.tsv') | Out-Null
$new = Read-Index 'ui-strings-new.tsv'
$snapshot = Read-Index 'ui-strings-snapshot.tsv'
$en = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
$th = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
function Add-Translations([string]$file, $index) {
  foreach ($line in [IO.File]::ReadAllLines((Join-Path $here $file), [Text.Encoding]::UTF8)) {
    if ($line.Length -eq 0) { continue }
    $p = $line.Split("`t")
    $key = $index[[int]$p[0]]; if ($null -eq $key) { continue }
    if ($p.Count -lt 2 -or ($p[1].Trim().Length -eq 0 -and ($p.Count -lt 3 -or $p[2].Trim().Length -eq 0))) { if ($key.Trim().Length -eq 0) { $en[$key] = $key; $th[$key] = $key; continue }; $en[$key] = $p[1]; $th[$key] = ""; continue }
    $e = Decode $p[1]; $t2 = if ($p.Count -ge 3) { Decode $p[2] } else { $e }
    # The editor trims trailing spaces of the last column; restore the spacing of the English column.
    if ($e.EndsWith(" ") -and -not $t2.EndsWith(" ") -and $t2.Length -gt 0) { $t2 += " " }
    $en[$key] = $e; $th[$key] = $t2
  }
}
foreach ($f in Get-ChildItem $here -Filter 'tr-old-*.tsv' | Sort-Object Name) { Add-Translations $f.Name $old }
Add-Translations 'tr-new.tsv' $snapshot
# Later additions are keyed by the Japanese text itself: ja <TAB> en <TAB> th.
foreach ($line in [IO.File]::ReadAllLines((Join-Path $here 'tr-extra.tsv'), [Text.Encoding]::UTF8)) { if ($line.Length -eq 0) { continue }; $p = $line.Split("`t"); $k = Decode $p[0]; $en[$k] = Decode $p[1]; $th[$k] = Decode $p[2] }
# Native BrawlCrate UI (English) and older SCHtool strings for Thai.
$legacy = Get-Content -LiteralPath (Join-Path $here 'th-TH.json') -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($p in $legacy.PSObject.Properties) { if (-not $th.ContainsKey($p.Name)) { $th[$p.Name] = [string]$p.Value } }
$missing = @($new.Values | Where-Object { -not $en.ContainsKey($_) })
if ($missing.Count -and -not $NoCheck) { throw ("Missing translations (" + $missing.Count + "):`n" + ($missing -join "`n")) }
$serializer = New-Object -TypeName System.Web.Script.Serialization.JavaScriptSerializer -ErrorAction SilentlyContinue
foreach ($pair in @(@('ui.en.json', $en), @('ui.th.json', $th))) {
  Add-Type -AssemblyName System.Web.Extensions
  $json = (New-Object System.Web.Script.Serialization.JavaScriptSerializer -Property @{MaxJsonLength = 67108864 }).Serialize($pair[1])
  [IO.File]::WriteAllText((Join-Path $here $pair[0]), $json, (New-Object Text.UTF8Encoding($false)))
}
"en=$($en.Count) th=$($th.Count) missing=$($missing.Count)"

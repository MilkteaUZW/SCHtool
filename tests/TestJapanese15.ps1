$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$dist=Join-Path $root 'dist'
function Invoke-GuiCase([string]$Name,[string[]]$Arguments,[string]$Result){
    $process=Start-Process -FilePath (Join-Path $dist 'SCHtool.exe') -ArgumentList $Arguments -WorkingDirectory $dist -WindowStyle Hidden -PassThru
    if(!$process.WaitForExit(45000)){Stop-Process -Id $process.Id -Force;throw ('GUI timed out: '+$Name)}
    if($process.ExitCode -ne 0){Get-Content -LiteralPath (Join-Path $dist $Result) -Encoding UTF8 -ErrorAction SilentlyContinue;Get-Content -LiteralPath (Join-Path $dist 'SCHtool-mot-smoke.txt') -Encoding UTF8 -ErrorAction SilentlyContinue;throw ('GUI failed: '+$Name)}
    Get-Content -LiteralPath (Join-Path $dist $Result) -Encoding UTF8
    Copy-Item -LiteralPath (Join-Path $dist $Result) -Destination (Join-Path $PSScriptRoot ('v1.5-'+$Name+'-gui-results.txt'))
    Write-Output ('PASS GUI '+$Name+' exit=0')
}
Invoke-GuiCase 'wbin' @('--wbin-smoke',('"'+(Join-Path $root 'analysis\climax-w\disc\DATA\files\chr\ch01.bin')+'"'),('"'+(Join-Path $root 'analysis\climax-w\disc\DATA\files\act\ch00n.bin')+'"')) 'SCHtool-wbin-smoke.txt'
foreach($pair in @(@('main.png','v1.5-bin-main.png'),@('model.png','v1.5-bin-model.png'),@('binary-editor.png','v1.5-bin-editor.png'))){Copy-Item -LiteralPath (Join-Path $dist ('SCHtool-wbin-output\'+$pair[0])) -Destination (Join-Path $PSScriptRoot $pair[1])}
Invoke-GuiCase 'fpk' @('--smoke',('"'+(Join-Path (Split-Path $root -Parent) 'chrsel-expansion-staging\iso-source-fst\files\fpack\2d\chrsel\0000.fpk')+'"')) 'SCHtool-smoke.txt'
Invoke-GuiCase 'mot' @('--motion-edit-smoke',('"'+(Join-Path $PSScriptRoot 'black-motion-sample\0000.brres')+'"'),('"'+(Join-Path $PSScriptRoot 'black-motion-sample\0000.mot')+'"')) 'SCHtool-motion-edit-smoke.txt'

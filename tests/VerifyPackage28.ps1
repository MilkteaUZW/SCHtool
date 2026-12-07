$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$project=Split-Path $PSScriptRoot -Parent
$zipPath=Join-Path $project 'SCHtool-2.8.zip'
$exePath=Join-Path $project 'dist-2.8\SCHtool.exe'
$zip=[IO.Compression.ZipFile]::OpenRead($zipPath)
try {
    $required=@('SCHtool/dist/SCHtool.exe','SCHtool/src/UiLocalization.cs','SCHtool/src/MenuOverflow.cs','SCHtool/localization/ui.en.json','SCHtool/localization/ui.th.json','SCHtool/tests/LanguageGuiTests.cs','SCHtool/tests/v2.8-language-en-results.txt','SCHtool/tests/v2.8-language-th-results.txt','SCHtool/src/SuperMove.cs','SCHtool/src/SuperMoveWorkbench.cs','SCHtool/src/CommandSimpleView.cs','SCHtool/src/CommandSoundSync.cs','SCHtool/src/CommandMotionCatalog.cs','SCHtool/src/MotionSound.cs','SCHtool/src/ChrselWorkbench.cs','SCHtool/src/ModelParts.cs','SCHtool/docs/SUPER-MOVE-VIEWER.md','SCHtool/docs/CHRSEL-EDITOR.md','SCHtool/docs/MODEL-VIEWER-PARTS.md','SCHtool/tests/v2.7-command-gui-results.txt','SCHtool/dist/docs/SUPER-MOVE-VIEWER.md','SCHtool/src/CommandMotionTabs.cs','SCHtool/tests/CommandCloseTests.cs','SCHtool/src/SoundDocument.cs','SCHtool/docs/SOUND-EDITOR.md','SCHtool/tests/v2.6-sound-results.txt','SCHtool/docs/COMMAND-LIST.md','SCHtool/SCHtool.cmd')
    foreach($name in $required){if(!$zip.GetEntry($name)){throw "Missing: $name"}}
    $forbidden=@($zip.Entries | Where-Object {$_.FullName -match '\.(fpk|mot|schm|seq|brres|brsar|brstm|iso|rvz|dol)$|combat-labels\.xml$|sound-settings\.xml$|SCHtool-error\.log$'})
    if($forbidden.Count){throw ('Unexpected data: '+($forbidden.FullName -join ', '))}
    $buffer=New-Object byte[] 65536
    foreach($entry in $zip.Entries){$stream=$entry.Open();try{while($stream.Read($buffer,0,$buffer.Length) -gt 0){}}finally{$stream.Dispose()}}
    $stream=$zip.GetEntry('SCHtool/dist/SCHtool.exe').Open()
    $sha=[Security.Cryptography.SHA256]::Create()
    try{$packedHash=([BitConverter]::ToString($sha.ComputeHash($stream))).Replace('-','')}finally{$stream.Dispose();$sha.Dispose()}
    $exeHash=(Get-FileHash -LiteralPath $exePath).Hash
    if($packedHash -ne $exeHash){throw 'Packaged executable differs'}
    if((Get-Item -LiteralPath $exePath).VersionInfo.FileVersion -ne '2.8.0.0'){throw 'Wrong version'}
    $thaiExe=(Get-FileHash (Join-Path $project 'dist-thai\SCHtool.exe')).Hash
    if($thaiExe -ne 'D04B2346BA504B9707B3CC99C91536E6225FB4BBB0087A494900B8471CD32EAA'){throw 'Thai executable changed'}
    [ordered]@{status='PASS';version='2.8.0.0';entries=$zip.Entries.Count;bytes=(Get-Item $zipPath).Length;exeSHA256=$exeHash;zipSHA256=(Get-FileHash $zipPath).Hash;allEntriesReadable=$true;gameAssetsAbsent=$true;thaiExecutableUnchanged=$true}|ConvertTo-Json|Set-Content -Encoding UTF8 (Join-Path $PSScriptRoot 'v2.8-package-results.json')
} finally {$zip.Dispose()}
Get-Content -Encoding UTF8 (Join-Path $PSScriptRoot 'v2.8-package-results.json')

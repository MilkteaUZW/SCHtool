param([string]$ArchiveName = 'SCHtool-2.8.zip',[string]$RuntimeDirectory = 'dist-2.8')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = $PSScriptRoot
$archivePath = Join-Path $root $ArchiveName
$archive = [IO.Compression.ZipFile]::Open($archivePath,[IO.Compression.ZipArchiveMode]::Create)
try {
    $files = Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object {
        $relative = $_.FullName.Substring($root.Length + 1)
        if ($RuntimeDirectory -ne 'dist') {if ($relative.StartsWith($RuntimeDirectory + '\')) {$relative = 'dist\' + $relative.Substring($RuntimeDirectory.Length + 1)} elseif ($relative.StartsWith('dist\')) {return $false}} 
        ($relative -match '^(dist|src|assets)\\' -and $relative -notmatch '^dist\\SCHtool-' -and $_.Name -notmatch '^SCHtool-(smoke|mot|error)' -and $_.Name -notmatch '^SCHtool\.(?!exe$).+\.exe$' -and $_.Name -notmatch '^(MotionProbe|PoseProbe|ChrProbe)\.exe$') -or
        ($relative -match '^tests\\v2\.[78]-' -or $relative -match '^localization\\(ui\.(en|th)\.json|tr-.*\.tsv|ui-strings-(old|new|snapshot)\.tsv|BuildCatalogs\.ps1|ExtractUiStrings\.ps1|th-TH\.json)$' -or $relative -in @('docs\CHRSEL-EDITOR.md','docs\MODEL-VIEWER-PARTS.md','docs\SUPER-MOVE-VIEWER.md','tests\ChrselTests.cs','tests\ChrselGuiTests.cs','tests\ModelPartsGuiTests.cs','tests\VerifyPackage27.ps1','tests\VerifyPackage28.ps1','tests\LanguageGuiTests.cs','tests\v2.7-package-results.json')) -or
        $relative -in @('README.md','LICENSE.txt','build.ps1','package.ps1','SCHtool.cmd','sd_1gou00.png',
            'docs\BrawlCrate-LICENSE.txt','docs\VERIFICATION.md','tests\Tests.cs','tests\Corpus.cs',
            'tests\v1.1-results.txt','tests\v1.1-ui-smoke.txt','tests\v1.1-ui-smoke.png',
            'tests\ApiSmoke.cs','tests\v1.1.1-api-results.txt','tests\v1.1.1-ui-smoke.txt',
            'tests\MotionTests.cs','tests\MotCorpus.cs','tests\mot-results.txt','tests\mot-black-results.txt',
            'tests\mot-corpus-results.txt','tests\mot-gui-results.txt','tests\mot-render.png','tests\v1.2-fpk-results.txt',
            'tests\MotRegressionTests.cs','tests\MotReferenceProbe.cs','tests\CompareBlenderReference.py','tests\v1.2.1-motion-results.txt',
            'docs\SCHM-FORMAT.md','tests\MotArchiveTests.cs','tests\MotArchiveCorpus.cs','tests\MotNodeTests.cs','tests\MotionPoseTests.cs',
            'tests\v1.3-results.txt','tests\v1.3-edit-smoke.txt','tests\v1.3-workbench.png','tests\v1.3-model.png',
            'docs\DRAGON-KNIGHT.md','tests\DragonKnightTests.cs','tests\DragonKnightCorpus.cs','tests\ProfileCatalogTests.cs',
            'tests\v1.4-results.txt','tests\v1.4-dk-edit-smoke.txt','tests\v1.4-sch-edit-smoke.txt','tests\v1.4-dk-workbench.png','tests\v1.4-dk-model.png',
            'tests\v2.6-sound-results.txt','tests\v2.6-sound-gui-results.txt','tests\v2.6-sound-mute.png','tests\VerifyPackage26.ps1','tests\v2.6-package-results.json','analysis\combat\sound-mute.txt','tests\v2.5-common.png','tests\v2.5-nonattack.png','tests\VerifyPackage25.ps1','tests\CommandCloseTests.cs','tests\v2.5-kab00-close-results.txt','tests\v2.5-kab01-close-results.txt','tests\v2.5-command-results.txt','tests\v2.5-combo-results.txt','tests\v2.5-command-gui-results.txt','tests\v2.5-close-results.txt','tests\ComboTests.cs','tests\v2.4-command-results.txt','tests\v2.4-combo-results.txt','tests\v2.4-command-gui-results.txt','tests\v2.4-commands.png','docs\COMMAND-LIST.md','tests\CommandTests.cs','tests\CommandGuiTests.cs','tests\v2.3-command-results.txt','tests\v2.3-command-gui-results.txt','tests\v2.3-commands.png','tests\v2.3-sound-gui-results.txt','tests\v2.3-combat-regression.txt','docs\SOUND-EDITOR.md','tests\SoundTests.cs','tests\SoundGuiTests.cs','tests\v2.2-sound-results.txt','tests\v2.2-sound-gui-results.txt','tests\v2.2-sound-editor.png','tests\v2.2-combat-regression.txt','tests\FpkCloseTests.cs','tests\v2.1.1-close-results.txt','tests\v2.1.1-close-save-results.txt','tests\v2.1.1-combat-data-results.txt','tests\v2.1.1-combat-gui-results.txt','tests\CombatPreviewTests.cs','tests\v2.1-combat-preview-results.txt','tests\v2.1-combat-data-results.txt','tests\v2.1-combat-gui-results.txt','tests\v2.1-combat-editor.png','tests\v2.1-attack-model.png','docs\COMBAT-PARAMETERS.md','tests\CombatDataTests.cs','tests\CombatGuiTests.cs','tests\v2.0-combat-results.txt','tests\v2.0-combat-gui-results.txt','tests\v2.0-combat-editor.png','tests\v2.0-fpk-results.txt','docs\SCN0-CAMERA.md','tests\ModelDisplayTests.cs','tests\v1.9.1-sch-model.png','tests\v1.9.1-w-model.png','tests\v1.9.1-sch-display-results.txt','tests\v1.9.1-w-display-results.txt','tests\v1.9.1-scn-results.txt','tests\ScnCameraTests.cs','tests\ScnCameraDocumentTests.cs','tests\v1.9-scn-document-results.txt','tests\v1.9-scn-gui-results.txt','tests\v1.9-scn-camera-editor.png','tests\v1.9-regression-results.txt','tests\v1.9-thai-unchanged.json','docs\CLIMAX-W-BIN.md','tests\v1.8-woriginal-gui.txt','tests\v1.8-woriginal-gui.png','tests\DkTransferTests.cs','tests\v1.7-dktransfer-results.txt','tests\v1.7-dktransfer-gui.txt','tests\v1.7-dktransfer-gui.png','tests\WChr0Tests.cs','tests\WChr0GuiTest.cs','tests\v1.7-chr0-results.txt','tests\v1.7-chr0-gui.txt','tests\v1.7-chr0-gui.png','tests\WBinTests.cs','tests\WBinGuiSmoke.cs','tests\TestJapanese15.ps1','tests\v1.5-wbin-results.txt','tests\v1.5-wbin-gui-results.txt','tests\v1.5-fpk-gui-results.txt','tests\v1.5-mot-gui-results.txt','tests\v1.5-regression-results.txt','tests\v1.5-thai-unchanged.json','tests\v1.5-bin-main.png','tests\v1.5-bin-model.png','tests\v1.5-bin-editor.png')
    }
    foreach ($file in $files) {
        $relativeEntry = $file.FullName.Substring($root.Length + 1).Replace('\','/')
        if ($relativeEntry.StartsWith($RuntimeDirectory + '/')) {$relativeEntry = 'dist/' + $relativeEntry.Substring($RuntimeDirectory.Length + 1)}
        $entry = 'SCHtool/' + $relativeEntry
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$entry,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally { $archive.Dispose() }
Write-Output $archivePath











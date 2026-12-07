param([string]$OutputDirectory,[ValidateSet('ja','th-TH')][string]$Language='ja')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$base = Join-Path (Split-Path $root -Parent) 'BrawlCrate.v0.40a.x86'
if (!(Test-Path -LiteralPath (Join-Path $base 'BrawlCrate.exe'))) {
    $base = Join-Path $root 'dist'
}
if (!(Test-Path -LiteralPath (Join-Path $base 'BrawlCrate.exe'))) {
    $base = Join-Path $root 'dist-thai'
}
$dist = Join-Path $root 'dist'
if ($OutputDirectory) { $dist = [IO.Path]::GetFullPath($OutputDirectory) }
New-Item -ItemType Directory -Path $dist -Force | Out-Null
if ([IO.Path]::GetFullPath($base) -ne [IO.Path]::GetFullPath($dist)) {
foreach ($dependency in @(Get-Item -LiteralPath (Join-Path $base 'BrawlCrate.exe')) + @(Get-ChildItem -LiteralPath $base -Filter '*.dll' -File)) {
    $destination = Join-Path $dist $dependency.Name
    if (!(Test-Path -LiteralPath $destination) -or (Get-FileHash -LiteralPath $dependency.FullName).Hash -ne (Get-FileHash -LiteralPath $destination).Hash) {
        Copy-Item -LiteralPath $dependency.FullName -Destination $destination
    }
}
foreach ($folder in @('CustomLists','InternalDocumentation','BrawlAPI')) {
    Copy-Item -LiteralPath (Join-Path $base $folder) -Destination $dist -Recurse -Force
}
foreach ($exe in @('color_smash.exe')) { Copy-Item -LiteralPath (Join-Path $base $exe) -Destination $dist }
}
$pythonLibrary = Join-Path $dist 'BrawlAPI\Lib\Python'
foreach ($required in @('os.py','encodings\__init__.py','json\__init__.py')) {
    if (!(Test-Path -LiteralPath (Join-Path $pythonLibrary $required))) {
        throw ('Missing BrawlAPI Python standard library: ' + $required)
    }
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$references = @('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll',('/r:' + (Join-Path $dist 'BrawlLib.dll')),('/r:' + (Join-Path $dist 'BrawlCrate.exe')),('/r:' + (Join-Path $dist 'OpenTK.dll')))
$sources = @('FpkArchive.cs','FpkNode.cs','TextureEditing.cs','MotProfiles.cs','DragonKnightBones.cs','MotMotion.cs','MotArchive.cs','MotionTimeline.cs','MotNode.cs','MotionWorkbench.cs','MotConverter.cs','MotEditorIntegration.cs','Host.cs','DesktopPin.cs') | ForEach-Object {Join-Path $root ('src\' + $_)}
if ($Language -eq 'ja') {
    $sources += @('WBinArchive.cs','WBinNode.cs','WBinEditor.cs','WBinUi.cs','WChr0Retarget.cs','WChr0Integration.cs','ScnCameraDocument.cs','ScnCameraIntegration.cs','ModelDisplayIntegration.cs','CombatData.cs','CombatWorkbench.cs','CombatLabels.cs','CombatMotionResolver.cs','CombatPreview.cs','SoundDocument.cs','SoundCatalog.cs','SoundWorkbench.cs','CommandDocument.cs','CommandCombos.cs','ControllerGuide.cs','CommandWorkbench.cs','CommandGuideUi.cs','CommandMotionTabs.cs','CommandSimpleView.cs','CommandSoundSync.cs','CommandMotionCatalog.cs','SuperMove.cs','SuperMoveWorkbench.cs','UiLocalization.cs','MenuOverflow.cs','MotionSound.cs','ChrselDocument.cs','ChrselWorkbench.cs','ModelParts.cs') | ForEach-Object {Join-Path $root ('src\' + $_)}
    $sources += Join-Path $root 'tests\WBinGuiSmoke.cs'
    $sources += Join-Path $root 'tests\WChr0GuiTest.cs'
    $sources += Join-Path $root 'tests\ScnCameraTests.cs'
    $sources += Join-Path $root 'tests\ModelDisplayTests.cs'
    $sources += Join-Path $root 'tests\CombatGuiTests.cs'
    $sources += Join-Path $root 'tests\FpkCloseTests.cs'
    $sources += Join-Path $root 'tests\SoundGuiTests.cs'
    $sources += Join-Path $root 'tests\CommandGuiTests.cs'
    $sources += Join-Path $root 'tests\CommandCloseTests.cs'
    $sources += Join-Path $root 'tests\ChrselGuiTests.cs'
    $sources += Join-Path $root 'tests\ModelPartsGuiTests.cs'
    $sources += Join-Path $root 'tests\LanguageGuiTests.cs'
}
$languageArguments = @()
if ($Language -eq 'th-TH') {
    $catalogPath = Join-Path $root 'localization\th-TH.json'
    $catalogObject = Get-Content -LiteralPath $catalogPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $catalog = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
    foreach ($property in $catalogObject.PSObject.Properties) { $catalog.Add($property.Name,[string]$property.Value) }
    $generated = Join-Path $root 'build\thai-src'
    New-Item -ItemType Directory -Path $generated -Force | Out-Null
    $sources = foreach ($source in $sources) {
        $text = Get-Content -LiteralPath $source -Raw -Encoding UTF8
        $translated = [regex]::Replace($text,'"(?:\\.|[^"\\])*"',[Text.RegularExpressions.MatchEvaluator]{param($match)
            if ($match.Value -notmatch '[\u3040-\u30ff\u3400-\u9fff]') { return $match.Value }
            $original = $match.Value | ConvertFrom-Json
            if (!$catalog.ContainsKey($original)) { throw ('Missing Thai translation: ' + $original) }
            return (ConvertTo-Json -InputObject $catalog[$original] -Compress)
        })
        $destination = Join-Path $generated ([IO.Path]::GetFileName($source))
        [IO.File]::WriteAllText($destination,$translated,[Text.UTF8Encoding]::new($false))
        $destination
    }
    $sources += Join-Path $root 'src\ThaiLocalization.cs'
    $sources += Join-Path $root 'tests\ThaiLocalizationSmoke.cs'
    $languageArguments = @('/define:THAI','/r:System.Web.Extensions.dll',('/resource:' + $catalogPath + ',SCHtool.th-TH.json'))
}
$icon = Join-Path $root 'assets\SCHtool.ico'
$iconArguments = @()
$profileResource = @('/resource:' + (Join-Path $root 'assets\MotProfiles.txt') + ',SCHtool.MotProfiles.txt')
if ($Language -eq 'ja') {
    $profileResource += '/resource:' + (Join-Path $root 'assets\CombatNames.tsv') + ',SCHtool.CombatNames.tsv'
    # Display languages: rebuild the English / Thai catalogues; fails when a Japanese UI string has no translation.
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'localization\BuildCatalogs.ps1')
    if ($LASTEXITCODE -ne 0) {throw 'Translation catalogue build failed'}
    foreach ($lang in @('en','th')) {$profileResource += '/resource:' + (Join-Path $root ('localization\ui.' + $lang + '.json')) + ',SCHtool.ui.' + $lang + '.json'}
    $profileResource += '/r:System.Web.Extensions.dll'
}
if (Test-Path -LiteralPath $icon) {
    $iconArguments = @(('/win32icon:' + $icon))
    Copy-Item -LiteralPath $icon -Destination $dist
}
& $compiler /nologo /unsafe /platform:x86 /target:winexe /main:SCHtool.Host ('/out:' + (Join-Path $dist 'SCHtool.exe')) @iconArguments @references @profileResource @languageArguments @sources
if ($LASTEXITCODE -ne 0) {throw 'SCHtool build failed'}
$testSources = @('FpkArchive.cs','FpkNode.cs','TextureEditing.cs','MotProfiles.cs','DragonKnightBones.cs','MotMotion.cs','MotArchive.cs','MotionTimeline.cs','MotConverter.cs','MotNode.cs') | ForEach-Object {Join-Path $root ('src\' + $_)}
if ($Language -eq 'ja') {$testSources += @('WBinArchive.cs','WBinNode.cs') | ForEach-Object {Join-Path $root ('src\' + $_)}}
& $compiler /nologo /unsafe /platform:x86 /target:exe /main:SCHtool.Tests ('/out:' + (Join-Path $dist 'SCHtool.Tests.exe')) @references @profileResource @testSources (Join-Path $root 'tests\Tests.cs')
if ($LASTEXITCODE -ne 0) {throw 'Test build failed'}
foreach ($test in @('MotArchiveTests','MotNodeTests','MotArchiveCorpus','MotRegressionTests','MotionPoseTests','DragonKnightTests','DragonKnightCorpus','ProfileCatalogTests')) {
    & $compiler /nologo /unsafe /platform:x86 /target:exe ('/main:SCHtool.' + $test) ('/out:' + (Join-Path $dist ('SCHtool.' + $test + '.exe'))) @references @profileResource @testSources (Join-Path $root ('tests\' + $test + '.cs'))
    if ($LASTEXITCODE -ne 0) {throw ($test + ' build failed')}
}
if ($Language -eq 'ja') {
    & $compiler /nologo /unsafe /platform:x86 /target:exe /main:SCHtool.WBinTests ('/out:' + (Join-Path $dist 'SCHtool.WBinTests.exe')) @references @profileResource @testSources (Join-Path $root 'tests\WBinTests.cs')
    if ($LASTEXITCODE -ne 0) {throw 'W BIN test build failed'}
}
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $dist
if ($Language -eq 'ja') {
    $manualDirectory = Join-Path $dist 'docs'
    New-Item -ItemType Directory -Path $manualDirectory -Force | Out-Null
    foreach ($manual in @('CHRSEL-EDITOR.md','MODEL-VIEWER-PARTS.md','SUPER-MOVE-VIEWER.md','COMMAND-LIST.md','SOUND-EDITOR.md','COMBAT-PARAMETERS.md','CLIMAX-W-BIN.md','DRAGON-KNIGHT.md','SCHM-FORMAT.md','SCN0-CAMERA.md','VERIFICATION.md')) {
        Copy-Item -LiteralPath (Join-Path $root ('docs\' + $manual)) -Destination $manualDirectory -Force
    }
}
if ($Language -eq 'th-TH') {
    Copy-Item -LiteralPath (Join-Path $root 'localization\README.th.md') -Destination (Join-Path $dist 'README.md')
    Copy-Item -LiteralPath (Join-Path $root 'localization\th-TH.json') -Destination $dist
}
Copy-Item -LiteralPath (Join-Path $root 'LICENSE.txt') -Destination $dist
Copy-Item -LiteralPath (Join-Path $root 'docs\BrawlCrate-LICENSE.txt') -Destination $dist
if ($Language -eq 'ja') {
    & $compiler /nologo /unsafe /platform:x86 /target:exe ('/out:' + (Join-Path $dist 'SCHtool.WChr0Tests.exe')) @references ('/r:' + (Join-Path $dist 'SCHtool.exe')) (Join-Path $root 'tests\WChr0Tests.cs')
    if ($LASTEXITCODE -ne 0) {throw 'CHR0 test build failed'}
    & $compiler /nologo /unsafe /platform:x86 /target:exe ('/out:' + (Join-Path $dist 'SCHtool.DkTransferTests.exe')) @references ('/r:' + (Join-Path $dist 'SCHtool.exe')) (Join-Path $root 'tests\DkTransferTests.cs')
    if ($LASTEXITCODE -ne 0) {throw 'DK transfer test build failed'}
    & $compiler /nologo /unsafe /platform:x86 /target:exe ('/out:' + (Join-Path $dist 'SCHtool.ScnCameraDocumentTests.exe')) @references ('/r:' + (Join-Path $dist 'SCHtool.exe')) (Join-Path $root 'tests\ScnCameraDocumentTests.cs')
    if ($LASTEXITCODE -ne 0) {throw 'SCN0 document test build failed'}
}
if ($Language -eq 'ja') {
    & $compiler /nologo /platform:x86 /target:exe ('/out:' + (Join-Path $dist 'SCHtool.CombatDataTests.exe')) /r:System.Core.dll ('/r:' + (Join-Path $dist 'SCHtool.exe')) (Join-Path $root 'tests\CombatDataTests.cs')
    if ($LASTEXITCODE -ne 0) {throw 'Combat test build failed'}
}
if ($Language -eq 'ja') {
    & $compiler /nologo /platform:x86 /target:exe ('/out:' + (Join-Path $dist 'SCHtool.CombatPreviewTests.exe')) /r:System.Core.dll ('/r:' + (Join-Path $dist 'SCHtool.exe')) (Join-Path $root 'tests\CombatPreviewTests.cs')
    if ($LASTEXITCODE -ne 0) {throw 'Combat preview test build failed'}
}
if ($Language -eq 'ja') {
    & $compiler /nologo /unsafe /platform:x86 /target:exe ('/out:' + (Join-Path $dist 'SCHtool.SoundTests.exe')) @references ('/r:' + (Join-Path $dist 'SCHtool.exe')) (Join-Path $root 'tests\SoundTests.cs')
    if ($LASTEXITCODE -ne 0) {throw 'Sound test build failed'}
}
if ($Language -eq 'ja') {
    & $compiler /nologo /platform:x86 /target:exe ('/out:' + (Join-Path $dist 'SCHtool.CommandTests.exe')) @references ('/r:' + (Join-Path $dist 'SCHtool.exe')) (Join-Path $root 'tests\CommandTests.cs')
    if ($LASTEXITCODE -ne 0) {throw 'Command test build failed'}
    & $compiler /nologo /platform:x86 /target:exe ('/out:' + (Join-Path $dist 'SCHtool.ComboTests.exe')) @references ('/r:' + (Join-Path $dist 'SCHtool.exe')) (Join-Path $root 'tests\ComboTests.cs')
    if ($LASTEXITCODE -ne 0) {throw 'Combo test build failed'}
    & $compiler /nologo /platform:x86 /target:exe ('/out:' + (Join-Path $dist 'SCHtool.ChrselTests.exe')) @references ('/r:' + (Join-Path $dist 'SCHtool.exe')) (Join-Path $root 'tests\ChrselTests.cs')
    if ($LASTEXITCODE -ne 0) {throw 'Chrsel test build failed'}
}
Write-Output ('Built: ' + (Join-Path $dist 'SCHtool.exe'))

























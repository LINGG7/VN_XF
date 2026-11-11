$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$projectRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$artifactDirectory=Join-Path $PSScriptRoot 'wide2400'
$imagePath=Join-Path $projectRoot 'Assets/ArtResources/UI/SummerNightTransition/ReferenceLake20261109.png'
$prefabPath=Join-Path $projectRoot 'Assets/Resources/VNovelizerRes/VNPrefabs/Transitions/SummerNightTransition.prefab'
$generatedPath='C:/Users/Administrator.DESKTOP-DSV4CTL/.codex/generated_images/01a1bf55-2c4b-7953-90f2-b435966043ce/exec-823736ac-ff44-4342-8910-ca40d8a93b50.png'
$utf8=[Text.UTF8Encoding]::new($false)
foreach($targetPath in @($artifactDirectory,$imagePath,($imagePath+'.meta'),$prefabPath)) {
    $resolvedPath=[IO.Path]::GetFullPath($targetPath)
    if(-not $resolvedPath.StartsWith($projectRoot+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw "Outside project: $resolvedPath"}
    $cursor=$resolvedPath
    while($cursor){
        if(Test-Path -LiteralPath $cursor){
            if((Get-Item -Force -LiteralPath $cursor).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Linked path: $cursor"}
        }
        $cursor=[IO.Path]::GetDirectoryName($cursor)
    }
}
if(Test-Path -LiteralPath $artifactDirectory){throw 'Wide revision already exists; inspect its backup before making more changes.'}
$prefabBefore=[IO.File]::ReadAllText($prefabPath)
$metaBefore=[IO.File]::ReadAllText($imagePath+'.meta')
$rectPattern='(?ms)(^--- !u!224 &5820554110677199198\r?\n(?:(?!^---).)*?^  m_SizeDelta: )\{x: 1920, y: 1080\}'
if([regex]::Matches($prefabBefore,$rectPattern).Count -ne 1){throw 'Expected original 1920x1080 Horizon rect not found.'}
$prefabAfter=[regex]::Replace($prefabBefore,$rectPattern,'${1}{x: 2400, y: 1080}')
$metaAfter=[regex]::Replace($metaBefore,'maxTextureSize: 2048','maxTextureSize: 4096')
[IO.Directory]::CreateDirectory($artifactDirectory)|Out-Null
Copy-Item -LiteralPath $imagePath -Destination (Join-Path $artifactDirectory 'ReferenceLake-before.png')
Copy-Item -LiteralPath ($imagePath+'.meta') -Destination (Join-Path $artifactDirectory 'ReferenceLake-before.png.meta.txt')
Copy-Item -LiteralPath $prefabPath -Destination (Join-Path $artifactDirectory 'before.prefab.txt')
Copy-Item -LiteralPath $generatedPath -Destination (Join-Path $artifactDirectory 'outpaint-original.png')
$sourceImage=[Drawing.Image]::FromFile($generatedPath)
if([Math]::Abs(($sourceImage.Width/$sourceImage.Height)/(2400.0/1080)-1) -gt 0.005){throw 'Generated canvas aspect ratio is not 20:9.'}
$sourceSize=@($sourceImage.Width,$sourceImage.Height)
# Export the generated 20:9 art at the exact requested delivery resolution; no content edits or added bars.
$exportImage=[Drawing.Bitmap]::new(2400,1080)
$graphics=[Drawing.Graphics]::FromImage($exportImage)
try {
    $graphics.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy
    $graphics.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $graphics.DrawImage($sourceImage,[Drawing.Rectangle]::new(0,0,2400,1080),0,0,$sourceImage.Width,$sourceImage.Height,[Drawing.GraphicsUnit]::Pixel)
    $exportImage.Save((Join-Path $artifactDirectory 'ReferenceLake2400x1080.png'),[Drawing.Imaging.ImageFormat]::Png)
} finally {$graphics.Dispose();$exportImage.Dispose();$sourceImage.Dispose()}
if([IO.File]::ReadAllText($prefabPath) -ne $prefabBefore -or [IO.File]::ReadAllText($imagePath+'.meta') -ne $metaBefore){throw 'Concurrent change detected; asset writes stopped.'}
[IO.File]::WriteAllBytes($imagePath,[IO.File]::ReadAllBytes((Join-Path $artifactDirectory 'ReferenceLake2400x1080.png')))
[IO.File]::WriteAllText($imagePath+'.meta',$metaAfter,$utf8)
[IO.File]::WriteAllText($prefabPath,$prefabAfter,$utf8)
$record=[ordered]@{
    route='built-in image_gen horizontal outpaint; exact-resolution PNG export'
    sourceDimensions=$sourceSize
    finalDimensions=@(2400,1080)
    image='Assets/ArtResources/UI/SummerNightTransition/ReferenceLake20261109.png'
    imageSha256=(Get-FileHash -Algorithm SHA256 -LiteralPath $imagePath).Hash.ToLowerInvariant()
    prefab='Assets/Resources/VNovelizerRes/VNPrefabs/Transitions/SummerNightTransition.prefab'
    backgroundRect=@(2400,1080)
    foregroundDesign=@(1920,1080)
    importerMaxTextureSize=4096
    verification='Exact 2400x1080 PNG, same sprite GUID, foreground layout and settings unchanged; Unity preview pending.'
}
[IO.File]::WriteAllText((Join-Path $artifactDirectory 'provenance.json'),($record|ConvertTo-Json -Depth 5),$utf8)
$record|ConvertTo-Json -Depth 5

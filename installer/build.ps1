param([string] $OutFile)

. (Join-Path (Split-Path $PSScriptRoot -Parent) 'src\build-common.ps1')
$project = Split-Path $PSScriptRoot -Parent
$source = Join-Path $project 'src'

$payload = Join-Path $source 'bin\ImageClothesline.exe'
$icon = Join-Path $source 'obj\app.ico'
foreach ($file in @($payload, ($payload + '.config'), $icon)) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
        throw '请先构建主程序，再生成安装包。'
    }
}
$versionInfo = [Diagnostics.FileVersionInfo]::GetVersionInfo($payload)
$version = '{0}.{1}.{2}' -f $versionInfo.FileMajorPart, $versionInfo.FileMinorPart, $versionInfo.FileBuildPart
if (-not $OutFile) {
    $OutFile = Join-Path $project "dist\ImageClothesline-v$version-win-x64-Setup.exe"
}
$OutFile = [IO.Path]::GetFullPath($OutFile)
$intermediate = Join-Path $PSScriptRoot 'obj'
New-Item -ItemType Directory -Path $intermediate, (Split-Path $OutFile -Parent) -Force | Out-Null

$setupVersion = Join-Path $intermediate 'SetupVersion.cs'
@"
using System.Reflection;
[assembly: AssemblyVersion("$($versionInfo.FileVersion)")]
[assembly: AssemblyFileVersion("$($versionInfo.FileVersion)")]
"@ | Set-Content -LiteralPath $setupVersion -Encoding ASCII

$compilerArguments = @(
    '/nologo', '/utf8output', '/platform:anycpu', '/target:winexe', '/optimize+',
    ('/reference:' + (Join-Path $ClotheslineFramework 'System.dll')),
    ('/reference:' + (Join-Path $ClotheslineFramework 'System.Core.dll')),
    ('/reference:' + (Join-Path $ClotheslineFramework 'System.Windows.Forms.dll')),
    ('/reference:' + (Join-Path $ClotheslineFramework 'Microsoft.CSharp.dll')),
    ('/win32manifest:' + (Join-Path $source 'app.manifest')),
    ('/win32icon:' + $icon),
    ('/resource:' + $payload + ',ImageClothesline.exe'),
    ('/resource:' + $payload + '.config,ImageClothesline.exe.config'),
    ('/out:' + $OutFile),
    (Join-Path $PSScriptRoot 'Program.cs'),
    $setupVersion
)

$startInfo = New-Object Diagnostics.ProcessStartInfo
$startInfo.FileName = $ClotheslineCompiler
$startInfo.Arguments = ($compilerArguments | ForEach-Object { '"' + $_ + '"' }) -join ' '
$startInfo.UseShellExecute = $false
$startInfo.CreateNoWindow = $true
$startInfo.RedirectStandardOutput = $true
$startInfo.StandardOutputEncoding = [Text.Encoding]::UTF8
$compiler = [Diagnostics.Process]::Start($startInfo)
try {
    $compilerOutput = $compiler.StandardOutput.ReadToEnd()
    $compiler.WaitForExit()
    if ($compilerOutput) { Write-Output $compilerOutput.TrimEnd() }
    if ($compiler.ExitCode -ne 0) { throw '安装包编译未通过。' }
}
finally { $compiler.Dispose() }

Write-Output ('本地安装包已生成：' + $OutFile)

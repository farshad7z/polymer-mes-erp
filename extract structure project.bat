@echo off
setlocal
chcp 65001 >nul

set "ROOT=%~dp0"
set "SELF=%~f0"
set "OUT=%~dp0Project_Dump.txt"
set "PS1=%TEMP%\ProjectDump_%RANDOM%.ps1"

echo Preparing scanner...
powershell -NoProfile -Command "$c = Get-Content -Raw -LiteralPath $env:SELF; $p = ($c -split '(?m)^#POWERSHELL_START#')[1]; Set-Content -LiteralPath $env:PS1 -Value $p -Encoding UTF8"

if not exist "%PS1%" (
    echo Failed to create temporary PowerShell script.
    pause
    exit /b 1
)

echo Scanning project...
powershell -NoProfile -ExecutionPolicy Bypass -File "%PS1%"
set "EXIT_CODE=%ERRORLEVEL%"

if exist "%PS1%" del "%PS1%"

echo.
if "%EXIT_CODE%"=="0" (
    echo Done. Output file: %OUT%
) else (
    echo Failed with exit code %EXIT_CODE%.
)
pause
exit /b %EXIT_CODE%

#POWERSHELL_START#
$ErrorActionPreference = 'Continue'

$root = $env:ROOT
$out = $env:OUT

if ([string]::IsNullOrWhiteSpace($root)) {
    Write-Host 'ROOT is empty.'
    exit 1
}

if (-not $root.EndsWith('\')) {
    $root = $root + '\'
}

$excludeDirs = @(
    'bin',
    'obj',
    '.vs',
    '.git',
    '.idea',
    '.vscode',
    'node_modules',
    'TestResults',
    'publish',
    'logs',
    'artifacts',
    'dist',
    '.claude'
)

$includeExt = @(
    '.sln',
    '.slnf',
    '.csproj',
    '.props',
    '.targets',
    '.cs',
    '.razor',
    '.json',
    '.md',
    '.txt',
    '.editorconfig',
    '.gitignore',
    '.gitattributes',
    '.yml',
    '.yaml',
    '.sql',
    '.py',
    '.ps1',
    '.bat',
    '.sh',
    '.html',
    '.css',
    '.scss',
    '.js',
    '.ts',
    '.config',
    '.xml',
    '.example',
    '.dockerignore',
    '.resx'
)

$importantNames = @(
    '.editorconfig',
    '.gitignore',
    '.gitattributes',
    '.dockerignore',
    'dockerfile',
    'license',
    'makefile'
)

$maxSize = 2MB

if (Test-Path -LiteralPath $out) {
    Remove-Item -LiteralPath $out -Force -ErrorAction SilentlyContinue
}

try {
    $sw = [System.IO.StreamWriter]::new($out, $false, [System.Text.Encoding]::UTF8)
} catch {
    Write-Host ('Cannot create output file. Please close it if it is open: ' + $out)
    exit 1
}

$sw.WriteLine('PROJECT DUMP')
$sw.WriteLine('ROOT: ' + $root)
$sw.WriteLine('GENERATED: ' + (Get-Date))
$sw.WriteLine('EXCLUDED DIRS: ' + ($excludeDirs -join ', '))
$sw.WriteLine('INCLUDED EXTENSIONS: ' + ($includeExt -join ', '))
$sw.WriteLine('IMPORTANT NAMES: ' + ($importantNames -join ', '))
$sw.WriteLine('MAX FILE SIZE: ' + $maxSize + ' bytes')
$sw.WriteLine('')

function Write-FileEntry {
    param([System.IO.FileInfo]$file)

    if ($file.FullName -eq $out) {
        return
    }

    if ($env:SELF -and $file.FullName -eq $env:SELF) {
        return
    }

    $ext = $file.Extension.ToLower()
    $name = $file.Name.ToLower()

    $isImportant = ($includeExt -contains $ext) -or ($importantNames -contains $name)

    if (-not $isImportant) {
        return
    }

    if ($file.Length -gt $maxSize) {
        return
    }

    $rel = $file.FullName.Substring($root.Length)

    $sw.WriteLine('')
    $sw.WriteLine('================================================================================')
    $sw.WriteLine('FILE: ' + $rel)
    $sw.WriteLine('SIZE: ' + $file.Length + ' bytes')
    $sw.WriteLine('================================================================================')

    try {
        $text = [System.IO.File]::ReadAllText($file.FullName, [System.Text.Encoding]::UTF8)
        $sw.WriteLine($text)
    } catch {
        $sw.WriteLine('[UNREADABLE OR BINARY]')
    }
}

function Invoke-Directory {
    param([string]$path)

    $files = Get-ChildItem -LiteralPath $path -Force -File -ErrorAction SilentlyContinue |
        Sort-Object Name

    foreach ($file in $files) {
        Write-FileEntry -file $file
    }

    $subDirs = Get-ChildItem -LiteralPath $path -Force -Directory -ErrorAction SilentlyContinue |
        Where-Object { $excludeDirs -notcontains $_.Name } |
        Sort-Object Name

    foreach ($dir in $subDirs) {
        $rel = $dir.FullName.Substring($root.Length)
        $sw.WriteLine('')
        $sw.WriteLine('DIR: ' + $rel)
        Invoke-Directory -path $dir.FullName
    }
}

$sw.WriteLine('DIR: .')
Invoke-Directory -path $root
$sw.Close()

Write-Host ('Done. Output file: ' + $out)
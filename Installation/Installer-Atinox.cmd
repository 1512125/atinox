@echo off
setlocal
cd /d "%~dp0"
echo.
echo     ATINOX - Installation
echo.
echo     [1] PC de la secretaire ^(poste hote^)
echo     [2] PC de l'administrateur
echo.
choice /c 12 /n /m "Choisis le poste a installer : "
if errorlevel 2 (
    set "ATINOX_ROLE=Administrateur"
) else (
    set "ATINOX_ROLE=Hote"
)
powershell.exe -NoLogo -NoProfile -Command "$f = Join-Path (Get-Location).Path 'Installation.ps1'; $argsInstall = '-NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File ' + [char]34 + $f + [char]34 + ' -Poste ' + $env:ATINOX_ROLE; Start-Process -FilePath powershell.exe -Verb RunAs -ArgumentList $argsInstall"
if errorlevel 1 pause

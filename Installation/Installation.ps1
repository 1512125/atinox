param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Hote', 'Administrateur')]
    [string]$Poste
)

$ErrorActionPreference = 'Stop'
$service = 'AtinoxPointage'
$nomPareFeu = 'AtinoxPointage-LAN'
$destination = Join-Path $env:ProgramFiles 'Atinox'
$racine = Join-Path $env:ProgramData 'Atinox'
$donnees = Join-Path $racine 'Donnees'
$interface = Join-Path $destination 'Atinox.exe'
$serveur = Join-Path $destination 'Atinox.Serveur.exe'

function Dossier-Reel([string]$Chemin) {
    $element = New-Item -ItemType Directory -Force -Path $Chemin
    if ($element.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "Le dossier $Chemin pointe vers un autre emplacement."
    }
}

function Droits-Dossier([string]$Chemin, [string[]]$Acces) {
    & icacls.exe $Chemin '/inheritance:r' '/grant:r' @Acces
    if ($LASTEXITCODE -ne 0) { throw "Impossible de proteger $Chemin." }
}

try {
    if (-not ([Environment]::Is64BitOperatingSystem)) {
        throw 'Cette version demande Windows 64 bits.'
    }
    if (Get-Process Atinox -ErrorAction SilentlyContinue) {
        throw 'Ferme Atinox avant de lancer son installation.'
    }
    if ($Poste -eq 'Administrateur' -and (Get-Service $service -ErrorAction SilentlyContinue)) {
        throw 'Ce poste est deja configure comme hote. Choisis le mode hote pour sa mise a jour.'
    }
    Dossier-Reel $destination
    Copy-Item (Join-Path $PSScriptRoot 'Atinox.exe') $interface -Force

    if ($Poste -eq 'Hote') {
        Dossier-Reel $racine
        Droits-Dossier $racine @('*S-1-5-18:(OI)(CI)F', '*S-1-5-32-544:(OI)(CI)F',
            '*S-1-5-19:(OI)(CI)M', '*S-1-5-32-545:(OI)(CI)RX')
        Dossier-Reel $donnees
        Droits-Dossier $donnees @('*S-1-5-18:(OI)(CI)F', '*S-1-5-32-544:(OI)(CI)F',
            '*S-1-5-19:(OI)(CI)M')
        if (Get-Service $service -ErrorAction SilentlyContinue) {
            Stop-Service $service
        }
        Copy-Item (Join-Path $PSScriptRoot 'Atinox.Serveur.exe') $serveur -Force
        if (-not (Get-Service $service -ErrorAction SilentlyContinue)) {
            $options = @{
                Name = $service
                BinaryPathName = ('"{0}"' -f $serveur)
                DisplayName = 'Atinox Pointage'
                Description = 'Base de pointage partagee sur le reseau local Atinox.'
                StartupType = 'Automatic'
            }
            New-Service @options | Out-Null
            & sc.exe config $service 'obj=' 'NT AUTHORITY\LocalService'
            if ($LASTEXITCODE -ne 0) { throw 'Le compte de service Atinox ne peut pas etre configure.' }
        }
        if (-not (Get-NetFirewallRule -Name $nomPareFeu -ErrorAction SilentlyContinue)) {
            New-NetFirewallRule -Name $nomPareFeu -DisplayName 'Atinox Pointage - Wi-Fi du bureau' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 47931 -RemoteAddress LocalSubnet -Profile Domain,Private -Program $serveur | Out-Null
        }
        Start-Service $service
        $certificat = Join-Path $racine 'hote.cer'
        $pret = $false
        for ($i = 0; $i -lt 40 -and -not $pret; $i++) {
            $processus = Get-CimInstance Win32_Service -Filter "Name='$service'"
            $ecoute = Get-NetTCPConnection -LocalPort 47931 -State Listen -ErrorAction SilentlyContinue |
                Where-Object { $_.OwningProcess -eq $processus.ProcessId }
            $pret = (Test-Path $certificat) -and [bool]$ecoute
            if (-not $pret) { Start-Sleep -Milliseconds 250 }
        }
        if (-not $pret) { throw 'Le service Atinox ne repond pas. Verifie son demarrage.' }
    }

    $shell = New-Object -ComObject WScript.Shell
    $raccourcis = @(
        (Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) 'Atinox.lnk'),
        (Join-Path ([Environment]::GetFolderPath('CommonPrograms')) 'Atinox.lnk')
    )
    foreach ($lien in $raccourcis) {
        $raccourci = $shell.CreateShortcut($lien)
        $raccourci.TargetPath = $interface
        $raccourci.WorkingDirectory = $destination
        $raccourci.Description = 'Atinox - Pointage et paie'
        $raccourci.Save()
    }
    Write-Host ''
    Write-Host 'Atinox est installe. Ouvre le raccourci Atinox sur le bureau.' -ForegroundColor Green
} catch {
    Write-Host ''
    Write-Host $_.Exception.Message -ForegroundColor Red
    Write-Host 'Installation interrompue.'
    Read-Host 'Appuie sur Entree pour fermer'
    exit 1
}
Read-Host 'Appuie sur Entree pour fermer'

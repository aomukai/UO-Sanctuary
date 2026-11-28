param([switch]$InstallGit)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
$Root = Split-Path -Parent $PSScriptRoot
$UserTools = Join-Path $env:LOCALAPPDATA "Sanctuary\Tools"

function Get-VerifiedDownload($Url, $File, $Hash) {
    if ((Test-Path $File) -and (Get-FileHash $File -Algorithm SHA256).Hash -eq $Hash) {
        return
    }
    $Partial = "$File.partial"
    Invoke-WebRequest -Uri $Url -OutFile $Partial -UseBasicParsing
    if ((Get-FileHash $Partial -Algorithm SHA256).Hash -ne $Hash) {
        throw "A downloaded file could not be verified."
    }
    Move-Item -LiteralPath $Partial -Destination $File -Force
}

New-Item -ItemType Directory -Force -Path $UserTools | Out-Null
if ($InstallGit) {
    $Git = Join-Path $Root ".tools\mingit"
    $Ready = Join-Path $Git ".ready"
    if (!(Test-Path $Ready)) {
        $Zip = Join-Path $UserTools "mingit-2.56.0.4.zip"
        Get-VerifiedDownload "https://github.com/git-for-windows/git/releases/download/v2.56.0.windows.4/MinGit-2.56.0.4-64-bit.zip" $Zip "E3BF78351FE777FBA47DDEE5950082F8A98BB0F02604FDC7BA3EE2CB68FFA877"
        Expand-Archive -LiteralPath $Zip -DestinationPath $Git -Force
        if (!(Test-Path (Join-Path $Git "cmd\git.exe"))) {
            throw "A game component could not be installed."
        }
        New-Item -ItemType File -Force -Path $Ready | Out-Null
    }
    exit 0
}

$Python = Join-Path $UserTools "Python-3.14.6"
$Launcher = Join-Path $Python "pythonw.exe"
while ($true) {
    try {
        if (!(Test-Path (Join-Path $Python ".ready"))) {
            Write-Host "Preparing Sanctuary..."
            $Installer = Join-Path $UserTools "python-3.14.6-amd64.exe"
            Get-VerifiedDownload "https://www.python.org/ftp/python/3.14.6/python-3.14.6-amd64.exe" $Installer "14B3E9A710A3FCF0BD9B55AB6B60412BD91227563F813FC49040CABC0209E0BD"
            $Result = Start-Process -FilePath $Installer -Wait -PassThru -ArgumentList (
                '/quiet InstallAllUsers=0 Include_launcher=0 Include_pip=0 Include_test=0 ' +
                'Include_tcltk=1 Shortcuts=0 PrependPath=0 TargetDir="' + $Python + '"')
            if ($Result.ExitCode -ne 0 -or !(Test-Path $Launcher)) {
                throw "Sanctuary could not finish preparing the launcher."
            }
            New-Item -ItemType File -Force -Path (Join-Path $Python ".ready") | Out-Null
        }
        $env:PYTHONUTF8 = "1"
        Start-Process -FilePath $Launcher -WorkingDirectory $Root -ArgumentList (
            '"' + (Join-Path $Root "dev") + '" launcher')
        break
    }
    catch {
        Add-Type -AssemblyName System.Windows.Forms
        $Choice = [System.Windows.Forms.MessageBox]::Show(
            "Sanctuary could not open. Check your connection and choose Retry.",
            "Sanctuary", "RetryCancel", "Error")
        if ($Choice -ne "Retry") {
            exit 1
        }
    }
}

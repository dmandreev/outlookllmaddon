param(
    [Parameter()]
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug"
)

$addinName    = 'AdvDec.MailSage'
$searchPattern = 'MailSage'

# Resolve path to the .vsto deployment manifest
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$vstoPath  = Join-Path $scriptDir "AdvDec.MailSage\bin\$Configuration\AdvDec.MailSage.vsto"

if (-not (Test-Path $vstoPath)) {
    Write-Host "ERROR: VSTO manifest not found: $vstoPath" -ForegroundColor Red
    Write-Host "       Build the solution first (e.g. .\build-all.cmd $Configuration)" -ForegroundColor Yellow
    exit 1
}

$vstoFullPath = (Resolve-Path $vstoPath).Path
# Build file:/// URI with forward slashes and append |vstolocal
$manifestUri = "file:///" + ($vstoFullPath.Replace('\', '/')) + "|vstolocal"

Write-Host "Registering add-in for $Configuration ..." -ForegroundColor Cyan
Write-Host "  VSTO : $vstoFullPath" -ForegroundColor Gray
Write-Host "  Manifest registry value: $manifestUri" -ForegroundColor Gray

# ---------------------------------------------------------------------------
# 1. Add-in registration
# ---------------------------------------------------------------------------
$addinKey = "HKCU:\Software\Microsoft\Office\Outlook\Addins\$addinName"
if (-not (Test-Path $addinKey)) {
    New-Item -Path $addinKey -Force | Out-Null
}
Set-ItemProperty -Path $addinKey -Name "Description"  -Value "AdvDec.MailSage Outlook Add-in"
Set-ItemProperty -Path $addinKey -Name "FriendlyName" -Value "MailSage"
Set-ItemProperty -Path $addinKey -Name "LoadBehavior" -Value 3 -Type DWord
Set-ItemProperty -Path $addinKey -Name "Manifest"     -Value $manifestUri
Write-Host "Created registry key: $addinKey" -ForegroundColor Green

# ---------------------------------------------------------------------------
# 2. Prevent Outlook from disabling the add-in after a crash (resiliency)
# ---------------------------------------------------------------------------
$officeVersions = @('16.0', '15.0', '14.0')
foreach ($ver in $officeVersions) {
    $resiliencyKey = "HKCU:\Software\Microsoft\Office\$ver\Outlook\Resiliency\DoNotDisableAddinList"
    if (-not (Test-Path $resiliencyKey)) {
        New-Item -Path $resiliencyKey -Force | Out-Null
    }
    Set-ItemProperty -Path $resiliencyKey -Name $addinName -Value 1 -Type DWord
    Write-Host "Added to DoNotDisableAddinList (Office $ver)" -ForegroundColor Green
}

# ---------------------------------------------------------------------------
# 3. Clean up any leftover disabled-item entries
# ---------------------------------------------------------------------------
function Remove-ResiliencyBinaryValues($path, $searchString) {
    $key = Get-Item $path -ErrorAction SilentlyContinue
    if (-not $key) { return }
    foreach ($valueName in $key.Property) {
        try {
            $data = Get-ItemPropertyValue $path $valueName -ErrorAction SilentlyContinue
            if ($data -is [byte[]]) {
                $text = [System.Text.Encoding]::Unicode.GetString($data)
                if ($text -match $searchString) {
                    Remove-ItemProperty $path $valueName -Force -ErrorAction SilentlyContinue
                    Write-Host "Cleared old resiliency value: $path\$valueName" -ForegroundColor Yellow
                }
            }
        } catch { }
    }
}

$resiliencyPaths = @(
    'HKCU:\Software\Microsoft\Office\16.0\Outlook\Resiliency\DisabledItems'
    'HKCU:\Software\Microsoft\Office\15.0\Outlook\Resiliency\DisabledItems'
    'HKCU:\Software\Microsoft\Office\14.0\Outlook\Resiliency\DisabledItems'
)
foreach ($rp in $resiliencyPaths) {
    Remove-ResiliencyBinaryValues $rp $searchPattern
}

Write-Host "`nAdvDec.MailSage has been registered for $Configuration." -ForegroundColor Green
Write-Host "Please restart Outlook for the ribbon to appear." -ForegroundColor Green

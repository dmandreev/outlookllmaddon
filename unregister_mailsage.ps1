$addinName    = 'AdvDec.MailSage'
$searchPattern = 'MailSage'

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
                    Write-Host "Deleted resiliency value: $path\$valueName" -ForegroundColor Red
                }
            }
        } catch { }
    }
}

$paths = @(
    'HKCU:\Software\Microsoft\Office\Outlook\Addins'
    'HKCU:\Software\Microsoft\Office\16.0\Outlook\Resiliency'
    'HKCU:\Software\Microsoft\Office\15.0\Outlook\Resiliency'
    'HKCU:\Software\Microsoft\Office\14.0\Outlook\Resiliency'
    'HKCU:\Software\Microsoft\VSTO\Security\Inclusion'
    'HKCU:\Software\Microsoft\VSTO AddIns'
    'HKLM:\Software\Microsoft\Office\Outlook\Addins'
    'HKLM:\Software\Microsoft\Office\16.0\Outlook\Resiliency'
    'HKLM:\Software\Microsoft\Office\15.0\Outlook\Resiliency'
    'HKLM:\Software\Microsoft\Office\14.0\Outlook\Resiliency'
    'HKLM:\Software\Microsoft\VSTO\Security\Inclusion'
    'HKLM:\Software\Microsoft\VSTO AddIns'
    'HKLM:\Software\WOW6432Node\Microsoft\Office\Outlook\Addins'
    'HKLM:\Software\WOW6432Node\Microsoft\Office\16.0\Outlook\Resiliency'
    'HKLM:\Software\WOW6432Node\Microsoft\Office\15.0\Outlook\Resiliency'
    'HKLM:\Software\WOW6432Node\Microsoft\Office\14.0\Outlook\Resiliency'
    'HKLM:\Software\WOW6432Node\Microsoft\VSTO\Security\Inclusion'
    'HKLM:\Software\WOW6432Node\Microsoft\VSTO AddIns'
)

foreach ($basePath in $paths) {
    if (-not (Test-Path $basePath)) { continue }

    # Delete subkeys whose name matches the add-in
    Get-ChildItem $basePath -ErrorAction SilentlyContinue | Where-Object {
        $_.PSChildName -match [regex]::Escape($addinName) -or $_.PSChildName -match $searchPattern
    } | ForEach-Object {
        $target = $_.PSPath
        Remove-Item $target -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host "Deleted registry key: $target" -ForegroundColor Green
    }

    # Delete flat values whose name matches (e.g. DoNotDisableAddinList, CrashingAddinList)
    $item = Get-Item $basePath -ErrorAction SilentlyContinue
    if ($item) {
        $item.Property | Where-Object {
            $_ -match [regex]::Escape($addinName) -or $_ -match $searchPattern
        } | ForEach-Object {
            Remove-ItemProperty $basePath $_ -Force -ErrorAction SilentlyContinue
            Write-Host "Deleted registry value: $basePath\$_" -ForegroundColor Yellow
        }
    }
}

# Clean binary resiliency values (DisabledItems, StartupItems store add-in names inside binary data)
$resiliencyPaths = @(
    'HKCU:\Software\Microsoft\Office\16.0\Outlook\Resiliency\DisabledItems'
    'HKCU:\Software\Microsoft\Office\16.0\Outlook\Resiliency\StartupItems'
    'HKCU:\Software\Microsoft\Office\15.0\Outlook\Resiliency\DisabledItems'
    'HKCU:\Software\Microsoft\Office\15.0\Outlook\Resiliency\StartupItems'
    'HKCU:\Software\Microsoft\Office\14.0\Outlook\Resiliency\DisabledItems'
    'HKCU:\Software\Microsoft\Office\14.0\Outlook\Resiliency\StartupItems'
)
foreach ($rp in $resiliencyPaths) {
    Remove-ResiliencyBinaryValues $rp $searchPattern
}

# Delete VSTO deployment cache
$vstoCache = "$env:LOCALAPPDATA\Microsoft\VSTO\AddIns"
if (Test-Path $vstoCache) {
    Get-ChildItem $vstoCache -Directory -ErrorAction SilentlyContinue | Where-Object {
        $_.Name -match $searchPattern
    } | ForEach-Object {
        Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host "Deleted VSTO cache: $($_.FullName)" -ForegroundColor Cyan
    }
}

# Delete ClickOnce cache (if published via ClickOnce)
$clickOnceApps = "$env:LOCALAPPDATA\Apps\2.0"
if (Test-Path $clickOnceApps) {
    Get-ChildItem $clickOnceApps -Directory -ErrorAction SilentlyContinue | ForEach-Object {
        Get-ChildItem $_.FullName -Directory -ErrorAction SilentlyContinue | Where-Object {
            $_.Name -match $searchPattern
        } | ForEach-Object {
            Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue
            Write-Host "Deleted ClickOnce cache: $($_.FullName)" -ForegroundColor Cyan
        }
    }
}

Write-Host "`nAdvDec.MailSage has been unregistered." -ForegroundColor Green
Write-Host "Please restart Outlook for changes to take effect." -ForegroundColor Green

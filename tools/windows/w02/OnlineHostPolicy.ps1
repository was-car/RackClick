# Spliced into the pinned launcher for the isolated W-02 Windows host trial.
function Assert-OnlineHost {
    if (-not [Environment]::Is64BitOperatingSystem -or -not [Environment]::Is64BitProcess) {
        Stop-Online 'host_not_supported'
    }

    $integerTypes = @([byte],[sbyte],[uint16],[int16],[uint32],[int32],[uint64],[int64])
    try { $osRows = @(Get-CimInstance -ClassName Win32_OperatingSystem -ErrorAction Stop) }
    catch { Stop-Online 'host_not_supported' }
    if ($osRows.Count -ne 1) { Stop-Online 'host_not_supported' }
    $os = $osRows[0]
    if ($os.ProductType -eq 2) { Stop-Online 'setup_domain_controller_not_supported' }

    try { $computerRows = @(Get-CimInstance -ClassName Win32_ComputerSystem -ErrorAction Stop) }
    catch { Stop-Online 'host_not_supported' }
    if ($computerRows.Count -ne 1) { Stop-Online 'host_not_supported' }
    $computer = $computerRows[0]
    if ($computer.DomainRole -in @(4,5)) { Stop-Online 'setup_domain_controller_not_supported' }
    if ($null -eq $os.ProductType -or $os.ProductType.GetType() -notin $integerTypes -or
        $null -eq $computer.DomainRole -or $computer.DomainRole.GetType() -notin $integerTypes -or
        $computer.PartOfDomain -isnot [bool] -or $computer.PartOfDomain -ne ($computer.DomainRole -in @(1,3))) {
        Stop-Online 'host_not_supported'
    }

    $version = $null
    if (-not [version]::TryParse([string]$os.Version, [ref]$version) -or
        $version.Major -ne 10 -or $version.Minor -ne 0 -or
        [string]$version.Build -cne [string]$os.BuildNumber) { Stop-Online 'host_not_supported' }
    # Published Windows 11 release families through December 2026. A new build needs review.
    $win11 = $os.ProductType -eq 1 -and $computer.DomainRole -in @(0,1) -and
        $version.Build -in @(22000,22621,22631,26100,26200,26300,28000)
    $server2025 = $os.ProductType -eq 3 -and $computer.DomainRole -in @(2,3) -and $version.Build -eq 26100
    if (-not ($win11 -or $server2025)) { Stop-Online 'host_not_supported' }

    try { $processors = @(Get-CimInstance -ClassName Win32_Processor -ErrorAction Stop) }
    catch { Stop-Online 'host_not_supported' }
    if ($processors.Count -eq 0) { Stop-Online 'host_not_supported' }
    foreach ($processor in $processors) {
        if ($null -eq $processor.Architecture -or $processor.Architecture.GetType() -notin $integerTypes -or
            $processor.Architecture -ne 9) { Stop-Online 'host_not_supported' }
    }
}

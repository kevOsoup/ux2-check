# Synthetic tests only. No local Windows events or devices are read.
$ErrorActionPreference = 'Stop'
$source = Join-Path (Split-Path -Parent $PSScriptRoot) 'UX2-Quick-Check.txt'
$raw = Get-Content -LiteralPath $source -Raw
$mockDesktop = $PSScriptRoot
$raw = $raw.Replace("[Environment]::GetFolderPath('DesktopDirectory')", '$mockDesktop')
$check = [scriptblock]::Create($raw)
function Out-File {
    param([Parameter(ValueFromPipeline)]$InputObject, $LiteralPath, $Encoding, [switch]$NoClobber)
    process { $script:saved += $InputObject }
}
function Get-ItemProperty { param($LiteralPath) throw 'PRIVATE' }
function Get-PnpDevice {
    param([switch]$PresentOnly)
    if (!$PresentOnly -or $case -eq 'denied') { throw 'PRIVATE' }
    [pscustomobject]@{InstanceId='USB\VID_0E41&PID_4151\PRIVATE'; Status='Error'; Class='MEDIA'}
}
function Get-PnpDeviceProperty {
    param($InstanceId)
    [pscustomobject]@{KeyName='DEVPKEY_Device_ProblemCode';Data=52}
    [pscustomobject]@{KeyName='DEVPKEY_Device_DriverVersion';Data='4.2.7.7'}
}
$pair = '{01234567-1111-4444-8888-AABBCCDDEEFF}'
$other = '{01234567-1111-4444-8888-0123456789AB}'
$enforced = '{8F9CB695-5D48-48D6-A329-7202B44607E3}'
$audit = '{784C4414-79F4-4C32-A6A5-F0FB42A51D0D}'
function New-TestEvent($number, $data, $group = '') {
    $body = '<Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event"><System><Computer>PRIVATE</Computer><Correlation ActivityID="' +
        $group + '"/></System><EventData>' + $data + '</EventData></Event>'
    if ($number -eq 99) { $body = 'PRIVATE' }
    $record = [pscustomobject]@{Id=$number; TimeCreated=[datetime]'2026-06-01 20:19:18'; Body=$body; ProviderName='PRIVATE'}
    $record | Add-Member -MemberType ScriptMethod -Name ToXml -Value { $this.Body }
    $record
}
function Get-WinEvent {
    [CmdletBinding()]
    param($FilterHashtable,$MaxEvents)
    $script:calls += $FilterHashtable.LogName
    if ($MaxEvents -ne 600 -or [math]::Abs(((Get-Date)-$FilterHashtable.StartTime).TotalHours-72) -gt 0.05) {
        $script:badFilter = $true
    }
    if ($case -eq 'denied') {
        if ($FilterHashtable.LogName -eq 'System') { throw 'PRIVATE' }
        throw [System.UnauthorizedAccessException]::new('PRIVATE')
    }
    if ($case -eq 'empty') { Write-Error -Message 'PRIVATE' -ErrorId 'NoMatchingEventsFound' }
    if ($case -eq 'busy') {
        $rec = New-TestEvent 3004 '<Data>L6UX264.sys</Data>'
        for ($i=0; $i -lt 600; $i++) { $rec }
        return
    }
    switch ($FilterHashtable.LogName) {
        'Microsoft-Windows-CodeIntegrity/Operational' {
            New-TestEvent 3089 '<Data Name="VerificationError">98765</Data>' $other
            New-TestEvent 3089 '<Data Name="VerificationError">18</Data><Data Name="TotalSignatureCount">1</Data><Data Name="PublisherName">PRIVATE</Data>' $pair
            New-TestEvent 3077 ('<Data Name="File Name">C:\Users\PRIVATE\L6UX264.sys</Data><Data Name="Status">0xC0000428</Data><Data Name="PolicyGUID">'+$enforced+'</Data>') $pair
            New-TestEvent 3077 '<Data Name="File Name">C:\PRIVATE\L6UX164.sys</Data><Data Name="Status">0xBAD</Data>' $other
            New-TestEvent 3076 ('<Data>L6TPUX264.sys</Data><Data Name="PolicyGUID">'+$audit+'</Data>')
            New-TestEvent 3033 '<Data>Name</Data><Data>L6UX2.sys</Data><Data Name="Status">PRIVATE</Data>'
            New-TestEvent 99 'broken'
        }
        'Microsoft-Windows-Kernel-PnP/Configuration' {
            New-TestEvent 411 '<Data Name="DeviceInstanceId">USB\VID_0E41&amp;PID_4151\PRIVATE</Data><Data Name="Problem">0x34</Data><Data Name="ProblemStatus">0xc0000428</Data>'
            New-TestEvent 401 '<Data>USB\VID_0E41&amp;PID_41510\PRIVATE</Data>'
            New-TestEvent 400 '<Data>USB\VID_0E41&amp;PID_4142\PRIVATE</Data><Data Name="DriverVersion">4.2.7.7</Data>'
        }
        'System' {
            if (($FilterHashtable.Level -join ',') -ne '1,2,3') { $script:badFilter = $true }
            New-TestEvent 219 '<Data>\Driver\L6UX2</Data><Data>PRIVATE</Data>'
            New-TestEvent 220 '<Data>Line 6 UX1</Data>'
        }
    }
}
foreach ($case in @('normal','denied','empty','busy')) {
    $script:calls = @()
    $script:saved = @()
    $script:badFilter = $false
    $output = @(& $check)
    $report = $output -join "`n"
    if ($case -eq 'normal') { $report }
    if ($script:badFilter -or $script:calls.Count -ne 3) { throw 'Unexpected log queries' }
    if ($report -ne ($script:saved -join "`n") -or !$report.EndsWith('End of report.')) { throw 'Save mismatch' }
    if ($report -match 'PRIVATE|98765|0xBAD|Event (401|220)|AABBCCDDEEFF|C:\\Users') { throw 'Unrelated data exposed' }
    switch ($case) {
        'normal' {
            foreach ($part in @('PnP problem code   52','Event 3077   Policy block - Windows Driver Policy',
                'Event 3076   Audit only (this policy allowed loading) - Windows Driver Policy',
                'Event 3089','VerificationError=18','TotalSignatureCount=1','Event 3033',
                'Event 219','Problem=0x34','ProblemStatus=0xc0000428','DriverVersion=4.2.7.7',
                'L6UX264.sys Status=0xC0000428','Unreadable entries 1.')) {
                if (!$report.Contains($part)) { throw "Missing $part" }
            }
        }
        'denied' {
            if ($report -notmatch 'Access denied' -or $report -notmatch 'Log unavailable' -or $report -notmatch 'details unavailable') { throw 'Permission handling' }
        }
        'empty' { if ($report -notmatch 'No events in this window') { throw 'Empty log handling' } }
        'busy' {
            if ($report -notmatch 'Scan limit reached' -or [regex]::Matches($report,'Event 3004').Count -ne 24) { throw 'Limit handling' }
        }
    }
    "Passed $case"
}

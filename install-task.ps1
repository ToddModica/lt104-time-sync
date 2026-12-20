$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$exePath = Join-Path $projectRoot 'publish\Lt104TimeSync.exe'
$taskName = 'LT104 TimeSync'

if (-not (Test-Path -LiteralPath $exePath)) {
    throw "找不到程序文件：$exePath"
}

$action = New-ScheduledTaskAction -Execute $exePath -Argument 'sync' -WorkingDirectory $projectRoot
$trigger = New-ScheduledTaskTrigger -AtLogOn -RandomDelay (New-TimeSpan -Seconds 30)
$settings = New-ScheduledTaskSettingsSet -Hidden -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Minutes 2)

Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Settings $settings -Description '登录后同步狼途 LT104 彩屏时间' -User $env:USERNAME -RunLevel Limited -Force -ErrorAction Stop | Out-Null
Write-Output "已安装计划任务：$taskName"

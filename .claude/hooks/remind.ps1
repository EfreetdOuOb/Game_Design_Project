param([ValidateSet('notify','context')][string]$Mode = 'notify')
# Reads Docs/進度.md and either shows a Windows toast (notify) or prints
# SessionStart additionalContext JSON (context). Never fails the hook.
$ErrorActionPreference = 'Stop'
try {
    $root = $env:CLAUDE_PROJECT_DIR
    if (-not $root) { $root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent }
    $file = Join-Path $root 'Docs\進度.md'
    if (-not (Test-Path -LiteralPath $file)) { exit 0 }
    $text = [IO.File]::ReadAllText($file, [Text.Encoding]::UTF8)

    if ($Mode -eq 'context') {
        $msg = "專題進度檔 Docs/進度.md 的內容如下。開場先用一兩句提醒使用者目前的「下一步」，再回應他的訊息：`n`n" + $text
        $sb = New-Object Text.StringBuilder
        foreach ($ch in $msg.ToCharArray()) {
            $c = [int]$ch
            if ($ch -eq '"') { [void]$sb.Append('\"') }
            elseif ($ch -eq '\') { [void]$sb.Append('\\') }
            elseif ($c -eq 10) { [void]$sb.Append('\n') }
            elseif ($c -eq 13) { }
            elseif ($c -eq 9) { [void]$sb.Append('\t') }
            elseif ($c -lt 32 -or $c -gt 126) { [void]$sb.Append(('\u{0:x4}' -f $c)) }
            else { [void]$sb.Append($ch) }
        }
        [Console]::Out.Write('{"hookSpecificOutput":{"hookEventName":"SessionStart","additionalContext":"' + $sb.ToString() + '"}}')
        exit 0
    }

    # notify: at most once every 30 minutes
    $stamp = Join-Path $PSScriptRoot '.last_remind'
    if (Test-Path -LiteralPath $stamp) {
        $last = (Get-Item -LiteralPath $stamp).LastWriteTime
        if ((Get-Date) - $last -lt [TimeSpan]::FromMinutes(30)) { exit 0 }
    }

    # take the bullet lines under the "## 下一步" heading
    $lines = $text -split "`r?`n"
    $in = $false; $items = @()
    foreach ($l in $lines) {
        if ($l -match '^##\s') { $in = ($l -match '下一步'); continue }
        if ($in -and $l -match '^\s*(?:[-*]|\d+\.)\s+(?:\[ \]\s*)?(.+)$') { $items += $Matches[1].Trim() }
    }
    if ($items.Count -eq 0) { exit 0 }
    $body = ($items | Select-Object -First 3) -join "`n"

    [Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] > $null
    $xml = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02)
    $nodes = $xml.GetElementsByTagName('text')
    [void]$nodes.Item(0).AppendChild($xml.CreateTextNode('專題提醒：下一步'))
    [void]$nodes.Item(1).AppendChild($xml.CreateTextNode($body))
    $toast = [Windows.UI.Notifications.ToastNotification]::new($xml)
    $appId = '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe'
    [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier($appId).Show($toast)
    Set-Content -LiteralPath $stamp -Value (Get-Date -Format o)
} catch {
    exit 0
}
